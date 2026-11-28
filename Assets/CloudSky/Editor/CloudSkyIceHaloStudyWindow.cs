using System;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    internal sealed class CloudSkyIceHaloStudyWindow : EditorWindow
    {
        private static readonly float[] Elevations = CloudSkyIceHalos.Elevations;
        private static readonly string[] Angles = { "21.8\u00b0", "37\u00b0" };
        private static readonly string[] Views = { "朝日", "天顶", "背日", "朝日俯视", "背日俯视" };
        private static readonly string[] ArcNames = CloudSkyIceHalos.Names;
        internal static readonly float[] Gains = CloudSkyIceHalos.Gains;
        private static readonly Vector3 Observer = new Vector3(0, 2, 0);
        [SerializeField] private int heightIndex;
        [SerializeField] private int viewIndex;
        [SerializeField] private bool showClouds;
        [SerializeField] private int enabledArcs = CloudSkyIceHalos.All;
        [SerializeField] private float[] arcStrengths;
        private CloudSkyPreviewRenderer renderer;
        private CloudSkyPreviewCompilation compilation;
        private CloudSkyProfile profile;
        private Camera previewCamera;
        private Skybox skybox;
        private RenderTexture preview;
        private bool dirty = true;
        private string failure;
        private Vector2 cameraOffset;

        [MenuItem("Tools/CloudSky/Ice Halo Study")]
        public static void Open()
        {
            var window = GetWindow<CloudSkyIceHaloStudyWindow>();
            window.titleContent = new GUIContent(CloudSkyLoc.Tr("日晕与日弧", "ハロと太陽アーク", "Ice Halo Study"));
            window.minSize = new Vector2(640, 475);
            window.Show();
        }

        private void OnEnable()
        {
            failure = null;
            if (arcStrengths == null || arcStrengths.Length != ArcNames.Length)
                arcStrengths = CloudSkyIceHalos.DefaultStrengths();
            renderer = new CloudSkyPreviewRenderer();
            compilation = new CloudSkyPreviewCompilation();
            CloudSkyProfile source = null;
            try { source = CloudSkyContinuousBanks.EnsureSky(); } catch { }
            if (source == null)
                source = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(CloudSkyContinuousBanks.SkyPath)
                    ?? AssetDatabase.LoadAssetAtPath<CloudSkyProfile>("Assets/CloudSky/Profiles/Studio.asset");
            if (source == null)
            {
                failure = CloudSkyLoc.Tr(
                    "找不到默认天空配置资产，请先打开 CloudSky Studio 初始化。",
                    "デフォルトのスカイ設定が見つかりません。先に CloudSky Studio を開いてください。",
                    "Default Sky Profile not found. Open CloudSky Studio first.");
                return;
            }
            profile = Instantiate(source);
            profile.hideFlags = HideFlags.HideAndDontSave;
            profile.IceHaloMask = 0;
            profile.HighCloudShapeMask = 0;
            profile.ReferenceCloudsEnabled = profile.ReferenceBackgroundClouds = false;
            profile.CloudBodyEnabled = profile.AnvilEnabled = false;
            profile.MoonEnabled = profile.StarsEnabled = profile.GalaxyEnabled = profile.AuroraEnabled = false;
            profile.AtmosphereModel = CloudSkyAtmosphereModel.SpectralMultipleScattering;
            profile.SunMode = CloudSkySunMode.Manual;
            profile.ManualSunAzimuthDegrees = 64;
            profile.AnimationTimeSeconds = 0;
            profile.ViewSamples = 96;
            profile.SunSamples = 16;
            profile.Coverage = 0.9f;

            var cameraObject = new GameObject("Ice Halo Study Camera") { hideFlags = HideFlags.HideAndDontSave };
            previewCamera = cameraObject.AddComponent<Camera>();
            skybox = cameraObject.AddComponent<Skybox>();
            previewCamera.enabled = false;
            previewCamera.cullingMask = 0;
            previewCamera.clearFlags = CameraClearFlags.Skybox;
            previewCamera.fieldOfView = 70;
            previewCamera.transform.position = Observer;
            previewCamera.allowHDR = true;
            dirty = true;
        }

        private void OnDisable()
        {
            if (previewCamera != null) DestroyImmediate(previewCamera.gameObject);
            if (preview != null) DestroyImmediate(preview);
            if (profile != null) DestroyImmediate(profile);
            compilation?.Dispose();
            renderer?.Dispose();
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(CloudSkyLoc.Tr("太阳高度", "太陽高度", "Sun Elev"), GUILayout.Width(76));
                int selectedHeight = GUILayout.Toolbar(heightIndex, Angles);
                if (selectedHeight != heightIndex) cameraOffset = Vector2.zero;
                heightIndex = selectedHeight;
                showClouds = GUILayout.Toggle(showClouds,
                    CloudSkyLoc.Tr("叠加立体云群", "3D雲を表示", "Show 3D Clouds"), GUILayout.Width(105));
            }
            int view = GUILayout.Toolbar(viewIndex, Views);
            if (view != viewIndex) cameraOffset = Vector2.zero;
            viewIndex = view;
            for (int arc = 0; arc < ArcNames.Length; arc += 2)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawArc(arc);
                    if (arc + 1 < ArcNames.Length)
                        DrawArc(arc + 1);
                    else
                    {
                        if (GUILayout.Button("全开"))
                        {
                            enabledArcs = (1 << ArcNames.Length) - 1;
                            dirty = true;
                        }
                        if (GUILayout.Button("全关"))
                        {
                            enabledArcs = 0;
                            dirty = true;
                        }
                    }
                }
            }
            dirty |= EditorGUI.EndChangeCheck();
            Rect rect = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            HandlePreviewDrag(rect);
            if (!string.IsNullOrEmpty(failure))
            {
                EditorGUILayout.HelpBox(failure, MessageType.Error);
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            int width = Mathf.Clamp((int)rect.width, 100, 960);
            int height = Mathf.Clamp((int)rect.height, 100, 640);
            try
            {
                if (dirty || preview == null || preview.width != width || preview.height != height)
                    dirty = !RenderPreview(width, height);
                if (preview != null) GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit, false);
                if (dirty)
                {
                    GUI.Label(new Rect(rect.x + 8, rect.y + 6, 160, 22), "\u6b63\u5728\u51c6\u5907\u7740\u8272\u5668");
                    Repaint();
                }
            }
            catch (Exception exception)
            {
                failure = exception.Message;
                Debug.LogException(exception);
            }
        }

        private void HandlePreviewDrag(Rect rect)
        {
            int control = GUIUtility.GetControlID(FocusType.Passive, rect);
            Event input = Event.current;
            switch (input.GetTypeForControl(control))
            {
                case EventType.MouseDown when input.button == 0 && rect.Contains(input.mousePosition):
                    GUIUtility.hotControl = control;
                    input.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == control:
                    cameraOffset += input.delta * 0.22f;
                    dirty = true;
                    input.Use();
                    Repaint();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == control:
                    GUIUtility.hotControl = 0;
                    input.Use();
                    break;
            }
        }

        private void DrawArc(int arc)
        {
            bool available = CloudSkyIceHalos.Available(arc, heightIndex);
            using (new EditorGUILayout.HorizontalScope(GUILayout.Width(position.width * 0.5f - 9)))
            using (new EditorGUI.DisabledScope(!available))
            {
                int flag = 1 << arc;
                string tooltip = available ? null : "这个太阳高度没有此光路";
                bool active = GUILayout.Toggle((enabledArcs & flag) != 0,
                    new GUIContent(ArcNames[arc], tooltip), GUILayout.Width(154));
                enabledArcs = active ? enabledArcs | flag : enabledArcs & ~flag;
                using (new EditorGUI.DisabledScope(!active))
                    arcStrengths[arc] = EditorGUILayout.Slider(arcStrengths[arc], 0, 2);
            }
        }

        internal bool RenderPreview(int width, int height)
        {
            profile.ManualSunElevationDegrees = Elevations[heightIndex];
            profile.CloudShapeMask = showClouds ? CloudSkyProfile.UdsCloudMask : 0;
            if (!compilation.Prepare(profile)) return false;
            Material material = renderer.Update(profile, false, Observer, profile.EffectiveAtmosphereSamples);
            CloudSkyIceHalos.Apply(material, heightIndex, heightIndex, Elevations[heightIndex], enabledArcs, arcStrengths);
            skybox.material = material;
            float azimuth = profile.ManualSunAzimuthDegrees + (viewIndex == 2 || viewIndex == 4 ? 180 : 0);
            float pitch = viewIndex >= 3 ? -Elevations[heightIndex] : viewIndex == 2 ? 46 :
                viewIndex == 1 ? 73 : Elevations[heightIndex] + 8;
            previewCamera.transform.rotation = Quaternion.Euler(
                -Mathf.Clamp(pitch + cameraOffset.y, -89, 89), azimuth - cameraOffset.x, 0);
            if (preview == null || preview.width != width || preview.height != height)
            {
                if (preview != null) DestroyImmediate(preview);
                preview = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                    { hideFlags = HideFlags.HideAndDontSave };
            }
            previewCamera.targetTexture = preview;
            previewCamera.Render();
            return true;
        }

        public static void CheckMenuPreview()
        {
            if (!EditorApplication.ExecuteMenuItem("Tools/CloudSky/Ice Halo Study"))
                throw new InvalidOperationException("The ice halo study is missing from the Tools menu.");
            var window = GetWindow<CloudSkyIceHaloStudyWindow>();
            double timeout = EditorApplication.timeSinceStartup + 60;
            int stage = 0;
            int shaderRequests = 0;
            void Check()
            {
                try
                {
                    if (EditorApplication.timeSinceStartup > timeout)
                        throw new TimeoutException("Study panel preview did not become ready.");
                    if (!window.RenderPreview(480, 320)) return;
                    Vector4 gains = window.skybox.material.GetVector("_ResearchHaloGain");
                    var atlas = window.skybox.material.GetTexture("_ResearchHaloAtlas") as Texture2DArray;
                    if (stage == 0)
                    {
                        if (gains.x <= 0 || gains.y <= 0 || gains.z <= 0 || gains.w <= 0
                            || atlas == null || atlas.depth != 18)
                            throw new InvalidOperationException("The initial preview did not load the eleven-effect atlas.");
                        shaderRequests = window.compilation.Requests;
                        window.enabledArcs = (1 << 1) | (1 << 3) | (1 << 5) | (1 << 10);
                        window.arcStrengths[1] = 0.25f;
                        window.arcStrengths[10] = 1.25f;
                    }
                    else if (stage == 1)
                    {
                        Vector4 rare = window.skybox.material.GetVector("_ResearchHaloRareGain");
                        Vector4 diffuse = window.skybox.material.GetVector("_ResearchHaloDiffuseGain");
                        if (gains.x != 0 || gains.z != 0 || gains.y != Gains[1] * 0.25f || gains.w <= 0
                            || rare != new Vector4(0, Gains[5] * 0.55f, 0, 0)
                            || diffuse != new Vector4(0, 0, Gains[10] * 1.25f, 0)
                            || window.compilation.Requests != shaderRequests)
                            throw new InvalidOperationException("The toggles or slider changed another arc or recompiled.");
                        window.heightIndex = 1;
                        window.viewIndex = 4;
                        window.showClouds = true;
                    }
                    else
                    {
                        if (atlas == null || window.profile.CloudShapeMask != CloudSkyProfile.UdsCloudMask
                            || Quaternion.Angle(window.previewCamera.transform.rotation, Quaternion.Euler(37, 244, 0)) > 0.01f)
                            throw new InvalidOperationException("The second preview angle, clouds, or below-horizon view did not load.");
                        EditorApplication.update -= Check;
                        window.Close();
                        Debug.Log("Ice halo Tools menu, eleven-layer controls, both elevations, UDS and below-horizon preview passed.");
                        if (Application.isBatchMode) EditorApplication.Exit(0);
                    }
                    stage++;
                }
                catch (Exception exception)
                {
                    EditorApplication.update -= Check;
                    window.Close();
                    Debug.LogException(exception);
                    if (Application.isBatchMode) EditorApplication.Exit(1);
                }
            }
            EditorApplication.update += Check;
        }
    }
}
