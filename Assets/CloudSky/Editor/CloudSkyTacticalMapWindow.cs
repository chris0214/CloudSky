using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    /// <summary>
    /// 游戏级全屏「天穹战术气象大地图」(Sky Tactical Map)：
    /// - 快捷键 M（在 Studio 或本窗口内）或全局 Alt+M 一键开关，体验如同开放世界游戏按 M 打开大地图；
    /// - 底层实时合成：真实场景俯视地形/建筑蓝图轮廓 + 与 3D 天空 1:1 同步流动的真实体积云海 + 太阳向云影与等压线；
    /// - 支持滚轮无级缩放 (800m 建筑近景 ~ 180km 卫星全天穹)、中键/右键拖拽平移、连续丝滑胶囊笔触、柔化羽化笔；
    /// - 显示玩家/Scene镜头战术视野锥、出生点主相机、太阳 ☀ / 月亮 ☽ 光照方位角轨道标、可拖拽远景超级单体风暴眼；
    /// - 双击（或 Alt+左键）地图任意坐标，Scene 镜头瞬间自动抬头对准该坐标上空的云层！
    /// </summary>
    public sealed class CloudSkyTacticalMapWindow : EditorWindow
    {
        internal const string TacticalShaderName = "Hidden/CloudSky/EditorTacticalMap";

        // 0: 漫游查图, 1: ☀ 晴空破云(R), 2: ☁ 积云塑形(G), 3: ⛈ 浓云风暴(B), 4: ◌ 柔化羽化, 5: ⌫ 自然还原
        [SerializeField] private int toolMode = 2;
        [SerializeField] private float brushRadiusNorm = 0.085f;
        [SerializeField] private float brushStrength = 0.78f;
        [SerializeField] private int displayMode = 0; // 0: 卫星云海视图, 2: 战术分区高亮
        [SerializeField] private Vector2 viewCenterXZ = Vector2.zero;
        [SerializeField] private float viewSpanMeters = 36000f;
        [SerializeField] private bool followCamera = false;
        [SerializeField] private CloudSkyProfile boundProfile;

        private RenderTexture mapRT;
        private RenderTexture sceneTopoRT;
        private Vector4 sceneTopoBounds = new Vector4(0f, 0f, 4000f, 0f); // (cx, cz, span, valid)
        private Material mapBlitMat;
        private bool isPaintingStroke;
        private bool isDraggingSupercell;
        private Vector2 prevPaintUV;
        private bool viewInitialized;

        // 供内嵌小地图复用的静态渲染材质与地形缓存
        private static Material s_sharedMiniMapMat;
        private static RenderTexture s_sharedMiniMapRT;
        private static RenderTexture s_sharedSceneTopoRT;
        private static Vector4 s_sharedSceneTopoBounds = new Vector4(0f, 0f, 4000f, 0f);
        private static int s_sharedTopoSceneHandle = -1;
        private static CloudSkyTacticalMapWindow s_openInstance;

        static CloudSkyTacticalMapWindow()
        {
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseSharedResources;
            EditorApplication.quitting += ReleaseSharedResources;
        }

        private static void ReleaseSharedResources()
        {
            if (s_sharedMiniMapRT != null) { s_sharedMiniMapRT.Release(); DestroyImmediate(s_sharedMiniMapRT); s_sharedMiniMapRT = null; }
            if (s_sharedSceneTopoRT != null) { s_sharedSceneTopoRT.Release(); DestroyImmediate(s_sharedSceneTopoRT); s_sharedSceneTopoRT = null; }
            if (s_sharedMiniMapMat != null) { DestroyImmediate(s_sharedMiniMapMat); s_sharedMiniMapMat = null; }
            s_sharedTopoSceneHandle = -1;
        }

        internal static void RepaintIfOpen()
        {
            if (s_openInstance != null)
                s_openInstance.Repaint();
        }

        [MenuItem("Tools/CloudSky/Sky Tactical Map &m", priority = -18)]
        public static void ToggleFromMenu()
        {
            if (HasOpenInstances<CloudSkyTacticalMapWindow>())
            {
                var existing = GetWindow<CloudSkyTacticalMapWindow>();
                if (focusedWindow == existing)
                {
                    existing.Close();
                    return;
                }
                existing.Focus();
                return;
            }
            OpenForProfile(null);
        }

        public static void OpenForProfile(CloudSkyProfile profile)
        {
            var win = GetWindow<CloudSkyTacticalMapWindow>(false,
                CloudSkyLoc.Tr("天穹气象大地图 (M)", "スカイ戦術マップ (M)", "Sky Tactical Map (M)"), true);
            win.minSize = new Vector2(900f, 600f);
            if (win.position.width < 940f || win.position.height < 660f)
                win.position = new Rect(win.position.x, win.position.y, 1080f, 740f);
            if (profile != null)
                win.boundProfile = profile;
            win.EnsureActiveProfile();
            win.CenterViewOnActiveCamera(resetZoom: !win.viewInitialized);
            win.CaptureSceneTopography();
            win.Show();
            win.Focus();
        }

        private void OnEnable()
        {
            s_openInstance = this;
            wantsMouseMove = true;
            titleContent = new GUIContent(CloudSkyLoc.Tr("天穹气象大地图", "スカイ戦術マップ", "Sky Tactical Map"));
            SceneView.duringSceneGui += OnSceneViewRepaint;
            Undo.undoRedoPerformed += Repaint;
        }

        private void OnDisable()
        {
            if (s_openInstance == this)
                s_openInstance = null;
            SceneView.duringSceneGui -= OnSceneViewRepaint;
            Undo.undoRedoPerformed -= Repaint;
            if (mapRT != null) { mapRT.Release(); DestroyImmediate(mapRT); mapRT = null; }
            if (sceneTopoRT != null) { sceneTopoRT.Release(); DestroyImmediate(sceneTopoRT); sceneTopoRT = null; }
            if (mapBlitMat != null) { DestroyImmediate(mapBlitMat); mapBlitMat = null; }
        }

        private void OnSceneViewRepaint(SceneView sv)
        {
            if (Event.current != null && Event.current.type == EventType.Repaint)
                Repaint();
        }

        private void EnsureActiveProfile()
        {
            if (boundProfile != null)
                return;
            if (HasOpenInstances<CloudSkyAuthoringWindow>())
            {
                var studio = GetWindow<CloudSkyAuthoringWindow>(null, false);
                if (studio != null && studio.ActiveProfile != null)
                    boundProfile = studio.ActiveProfile;
            }
            if (boundProfile == null)
            {
                try { boundProfile = CloudSkyContinuousBanks.EnsureUserEditableDefaultSky(); } catch { }
            }
        }

        private void CenterViewOnActiveCamera(bool resetZoom)
        {
            Camera cam = GetActiveObserverCamera();
            Vector2 camXZ = cam != null ? new Vector2(cam.transform.position.x, cam.transform.position.z) : Vector2.zero;
            viewCenterXZ = camXZ;
            if (resetZoom && boundProfile != null && boundProfile.UdsSettings != null)
            {
                viewSpanMeters = 36000f;
            }
            viewInitialized = true;
        }

        internal static Camera GetActiveObserverCamera()
        {
            if (SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.camera != null)
                return SceneView.lastActiveSceneView.camera;
            return Camera.main;
        }

        internal static void ExtractCameraHorizontalPose(Camera cam, out Vector2 camXZ, out Vector2 lookXZ, out float horizHalfFovDeg)
        {
            camXZ = Vector2.zero;
            lookXZ = Vector2.up;
            horizHalfFovDeg = 45f;
            if (cam == null)
                return;
            Vector3 p = cam.transform.position;
            camXZ = new Vector2(p.x, p.z);
            Vector3 fwd = cam.transform.forward;
            Vector2 f2 = new Vector2(fwd.x, fwd.z);
            if (f2.sqrMagnitude < 1e-4f)
            {
                Vector3 u3 = cam.transform.up;
                f2 = new Vector2(u3.x, u3.z);
            }
            if (f2.sqrMagnitude > 1e-6f)
                lookXZ = f2.normalized;
            float vRad = cam.fieldOfView * Mathf.Deg2Rad;
            float hRad = 2f * Mathf.Atan(Mathf.Tan(vRad * 0.5f) * Mathf.Max(cam.aspect, 0.5f));
            horizHalfFovDeg = Mathf.Clamp(hRad * Mathf.Rad2Deg * 0.5f, 18f, 75f);
        }

        /// <summary>
        /// 捕获真实场景几何体的俯视正交轮廓底图（自动跳过体积云/雾大包围盒，空背景 Alpha=0 以提取海岸线/建筑轮廓）。
        /// </summary>
        public void CaptureSceneTopography()
        {
            CaptureSceneTopographyInto(ref sceneTopoRT, ref sceneTopoBounds);
            s_sharedTopoSceneHandle = -1; // 同步标记小地图下次一并更新
        }

        internal static void CaptureSceneTopographyInto(ref RenderTexture targetRT, ref Vector4 outBounds)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
                return;

            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool hasAny = false;
            var hiddenSkyVolumes = new List<Renderer>();

            try
            {
                Renderer[] allRenderers = FindObjectsOfType<Renderer>();
                foreach (Renderer r in allRenderers)
                {
                    if (r == null || !r.enabled || r.gameObject == null)
                        continue;
                    string goName = r.gameObject.name;
                    bool isGiantFlatPlane = !(r is ParticleSystemRenderer)
                        && r.bounds.size.y < 1.0f
                        && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 2500f;
                    if (goName == CloudSkyDepthVolumeSync.VolumeObjectName
                        || goName == CloudSkyWeatherVolumeSync.VolumeObjectName
                        || r.bounds.size.x > 80000f
                        || isGiantFlatPlane)
                    {
                        r.enabled = false;
                        hiddenSkyVolumes.Add(r);
                        continue;
                    }
                    if (!hasAny)
                    {
                        combined = r.bounds;
                        hasAny = true;
                    }
                    else
                    {
                        combined.Encapsulate(r.bounds);
                    }
                }

                Terrain[] terrains = Terrain.activeTerrains;
                foreach (Terrain t in terrains)
                {
                    if (t == null || !t.enabled || t.terrainData == null) continue;
                    Bounds tb = new Bounds(t.transform.position + t.terrainData.size * 0.5f, t.terrainData.size);
                    if (!hasAny) { combined = tb; hasAny = true; }
                    else combined.Encapsulate(tb);
                }

                if (!hasAny)
                {
                    outBounds = new Vector4(0f, 0f, 2000f, 0f);
                    return;
                }

                float spanXZ = Mathf.Clamp(Mathf.Max(combined.size.x, combined.size.z) * 1.18f, 120f, 60000f);
                Vector2 centerXZ = new Vector2(combined.center.x, combined.center.z);
                float topY = combined.max.y + 500f;
                float depthRange = Mathf.Max(combined.size.y + 1000f, 2000f);

                if (targetRT == null || targetRT.width != 512)
                {
                    if (targetRT != null) { targetRT.Release(); DestroyImmediate(targetRT); }
                    targetRT = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        name = "CloudSky_TacticalSceneTopoRT",
                        hideFlags = HideFlags.HideAndDontSave,
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear
                    };
                    targetRT.Create();
                }

                GameObject camGO = new GameObject("CloudSky_TacticalOrthoCam") { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    Camera orthoCam = camGO.AddComponent<Camera>();
                    orthoCam.enabled = false;
                    orthoCam.orthographic = true;
                    orthoCam.orthographicSize = spanXZ * 0.5f;
                    orthoCam.nearClipPlane = 1f;
                    orthoCam.farClipPlane = depthRange;
                    orthoCam.clearFlags = CameraClearFlags.SolidColor;
                    orthoCam.backgroundColor = new Color(0.012f, 0.018f, 0.028f, 0f);
                    orthoCam.allowMSAA = false;
                    orthoCam.allowHDR = false;
                    orthoCam.transform.SetPositionAndRotation(
                        new Vector3(centerXZ.x, topY, centerXZ.y),
                        Quaternion.Euler(90f, 0f, 0f));

                    Material prevSky = RenderSettings.skybox;
                    bool prevFog = RenderSettings.fog;
                    try
                    {
                        RenderSettings.fog = false;
                        orthoCam.targetTexture = targetRT;
                        orthoCam.Render();
                    }
                    finally
                    {
                        orthoCam.targetTexture = null;
                        RenderSettings.fog = prevFog;
                        RenderSettings.skybox = prevSky;
                    }

                    outBounds = new Vector4(centerXZ.x, centerXZ.y, spanXZ, 1f);
                }
                finally
                {
                    DestroyImmediate(camGO);
                }
            }
            finally
            {
                foreach (Renderer r in hiddenSkyVolumes)
                    if (r != null) r.enabled = true;
            }
        }

        private void OnGUI()
        {
            EnsureActiveProfile();

            // 窗口内热键响应（像游戏一样按 M 或 Esc 关闭地图，按 [ / ] 调画笔，按 1~5 切笔刷，按 Space 回镜头）
            HandleKeyboardShortcuts();

            EditorGUI.DrawRect(new Rect(0f, 0f, position.width, position.height), new Color(0.055f, 0.075f, 0.105f, 1f));

            if (boundProfile == null || boundProfile.UdsSettings == null)
            {
                GUILayout.Space(24f);
                EditorGUILayout.HelpBox(CloudSkyLoc.Tr(
                    "尚未绑定有效的 CloudSky 天空配置，请先打开 CloudSky Studio。",
                    "有効な CloudSky プロファイルがありません。先に CloudSky Studio を開いてください。",
                    "No active CloudSky Profile found. Please open CloudSky Studio first."), MessageType.Info);
                if (GUILayout.Button(CloudSkyLoc.Tr("打开 CloudSky Studio", "CloudSky Studio を開く", "Open CloudSky Studio"), GUILayout.Height(30f)))
                    CloudSkyAuthoringWindow.Open();
                return;
            }

            if (boundProfile.UdsCloudAssets == null || !boundProfile.UdsCloudAssets.IsComplete)
                boundProfile.UdsCloudAssets = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
            if (boundProfile.UdsCloudAssets != null && boundProfile.UdsCloudAssets.CloudPaint == null)
            {
                boundProfile.UdsCloudAssets.CloudPaint = NNKCloudTextureBakerWindow.EnsureCloudPaintTexture(new NNKCloudTextureBakerConfig());
                EditorUtility.SetDirty(boundProfile.UdsCloudAssets);
            }

            Texture2D paintTex = boundProfile.UdsCloudAssets != null ? boundProfile.UdsCloudAssets.CloudPaint : null;
            CloudSkyUdsSettings settings = boundProfile.UdsSettings;

            Camera activeCam = GetActiveObserverCamera();
            ExtractCameraHorizontalPose(activeCam, out Vector2 camXZ, out Vector2 lookXZ, out float horizHalfFovDeg);
            if (followCamera)
                viewCenterXZ = camXZ;

            // 1. 顶部战术导航栏 (42px)
            DrawTopTacticalBar(settings, paintTex, camXZ);

            // 2. 中央全画幅可交互气象大地图视口
            float bottomDockH = 114f;
            Rect mapRect = new Rect(10f, 48f, Mathf.Max(200f, position.width - 20f), Mathf.Max(200f, position.height - 48f - bottomDockH - 8f));
            bool modified = DrawInteractiveMapViewport(mapRect, boundProfile, settings, paintTex, activeCam, camXZ, lookXZ, horizHalfFovDeg);

            // 3. 底部悬浮毛玻璃画笔坞与遥测栏
            Rect dockRect = new Rect(10f, mapRect.yMax + 6f, mapRect.width, bottomDockH - 4f);
            if (DrawBottomBrushDock(dockRect, settings, paintTex, camXZ, lookXZ))
                modified = true;

            if (modified)
            {
                NotifyStudioAndSceneChanged();
            }
        }

        private void HandleKeyboardShortcuts()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown || EditorGUIUtility.editingTextField)
                return;

            if ((e.keyCode == KeyCode.M && e.modifiers == EventModifiers.None) || e.keyCode == KeyCode.Escape)
            {
                e.Use();
                Close();
                return;
            }
            if (e.keyCode == KeyCode.Space || e.keyCode == KeyCode.H)
            {
                CenterViewOnActiveCamera(resetZoom: false);
                e.Use();
                Repaint();
            }
            else if (e.keyCode == KeyCode.LeftBracket)
            {
                brushRadiusNorm = Mathf.Clamp(brushRadiusNorm * 0.84f, 0.010f, 0.32f);
                e.Use();
                Repaint();
            }
            else if (e.keyCode == KeyCode.RightBracket)
            {
                brushRadiusNorm = Mathf.Clamp(brushRadiusNorm * 1.18f, 0.010f, 0.32f);
                e.Use();
                Repaint();
            }
            else if (e.keyCode >= KeyCode.Alpha0 && e.keyCode <= KeyCode.Alpha5)
            {
                toolMode = e.keyCode - KeyCode.Alpha0;
                e.Use();
                Repaint();
            }
        }

        private void DrawTopTacticalBar(CloudSkyUdsSettings settings, Texture2D paintTex, Vector2 camXZ)
        {
            Rect topBar = new Rect(0f, 0f, position.width, 42f);
            EditorGUI.DrawRect(topBar, new Color(0.082f, 0.112f, 0.158f, 1f));
            EditorGUI.DrawRect(new Rect(0f, 41f, position.width, 1f), new Color(0.20f, 0.32f, 0.46f, 0.75f));

            GUILayout.BeginArea(new Rect(12f, 7f, position.width - 24f, 28f));
            using (new EditorGUILayout.HorizontalScope())
            {
                GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 13,
                    normal = { textColor = new Color(0.92f, 0.96f, 1f) }
                };
                GUILayout.Label(CloudSkyLoc.Tr("🗺 天穹战术气象大地图", "🗺 スカイ戦術気象マップ", "🗺 SKY TACTICAL MAP"),
                    titleStyle, GUILayout.Width(160f), GUILayout.Height(24f));

                // 视图图层切换
                int curView = displayMode > 0 ? 1 : 0;
                int nextView = NNKCloudGuiStyle.DrawSegmentedPills(curView, new[]
                {
                    CloudSkyLoc.Tr("卫星云海视图", "衛星雲海表示", "Satellite Cloud"),
                    CloudSkyLoc.Tr("手绘分区高亮", "ペイント領域", "Tactical Zones")
                }, 24f, 168f);
                if (nextView != curView)
                    displayMode = nextView == 1 ? 2 : 0;

                GUILayout.Space(6f);
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "🎯 视野回镜头", "🎯 カメラ位置", "🎯 Focus Cam",
                    "将大地图视野拉回当前镜头位置（快捷键 Space）", "カメラ位置へ地図中心を戻します (Space)", "Center map view on active camera (Space)"), 24f))
                {
                    CenterViewOnActiveCamera(resetZoom: false);
                }

                bool nextFollow = GUILayout.Toggle(followCamera,
                    CloudSkyLoc.Content("跟随镜头", "追従", "Follow"),
                    EditorStyles.miniButton, GUILayout.Height(24f), GUILayout.Width(68f));
                followCamera = nextFollow;

                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "🏞 刷新地形", "🏞 地形更新", "🏞 Topo",
                    "重新扫描当前场景地形与建筑，生成俯视蓝图底图",
                    "現在のシーン形状を上からスキャンし地図背景を更新します",
                    "Re-capture top-down orthographic blueprint of scene geometry"), 24f))
                {
                    CaptureSceneTopography();
                }

                GUILayout.FlexibleSpace();

                // 画板世界总覆盖尺幅一键切换
                float fullDome = Mathf.Clamp(Mathf.Round((boundProfile != null ? boundProfile.MaxCloudDistance : 70000f) * 2f / 1000f) * 1000f, 80000f, 160000f);
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("画布 30km", "範囲30km", "30km"), 24f, 68f))
                {
                    Undo.RecordObject(boundProfile, "Set Paint Span 30km");
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    settings.CloudPaintWorldSize = 30000f;
                    viewSpanMeters = 34000f;
                    viewCenterXZ = camXZ;
                    NotifyStudioAndSceneChanged();
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content("画布 80km", "範囲80km", "80km"), 24f, 68f))
                {
                    Undo.RecordObject(boundProfile, "Set Paint Span 80km");
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    settings.CloudPaintWorldSize = 80000f;
                    viewSpanMeters = 90000f;
                    viewCenterXZ = camXZ;
                    NotifyStudioAndSceneChanged();
                }
                if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    $"全天穹 {(fullDome * 0.001f):0}km", $"全天球 {(fullDome * 0.001f):0}km", $"Full {(fullDome * 0.001f):0}km"), 24f, 88f))
                {
                    Undo.RecordObject(boundProfile, "Set Paint Span Full Dome");
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    settings.CloudPaintWorldSize = fullDome;
                    viewSpanMeters = fullDome * 1.08f;
                    viewCenterXZ = camXZ;
                    NotifyStudioAndSceneChanged();
                }

                GUILayout.Space(6f);
                int curLang = (int)CloudSkyLoc.Language;
                int nextLang = NNKCloudGuiStyle.DrawSegmentedPills(curLang, CloudSkyLoc.LanguageShortLabels, 24f, 90f);
                if (nextLang != curLang)
                    CloudSkyLoc.Language = (CloudSkyLanguage)nextLang;
            }
            GUILayout.EndArea();
        }

        private bool DrawInteractiveMapViewport(
            Rect mapRect,
            CloudSkyProfile profile,
            CloudSkyUdsSettings settings,
            Texture2D paintTex,
            Camera activeCam,
            Vector2 camXZ,
            Vector2 lookXZ,
            float horizHalfFovDeg)
        {
            bool modified = false;
            EditorGUI.DrawRect(new Rect(mapRect.x - 1f, mapRect.y - 1f, mapRect.width + 2f, mapRect.height + 2f),
                new Color(0.24f, 0.42f, 0.62f, 0.85f));

            // 保持世界坐标在非正方形窗口中 1:1 等比例不变形：以高度为 viewSpanMeters 基准，按宽高比计算 X 跨度
            float aspect = Mathf.Max(mapRect.width / Mathf.Max(mapRect.height, 1f), 0.25f);
            float spanZ = Mathf.Clamp(viewSpanMeters, 800f, 180000f);
            float spanX = spanZ * aspect;

            // GPU 渲染实时天穹战术地图底图
            if (Event.current.type == EventType.Repaint)
            {
                RenderTacticalMapTexture(ref mapRT, ref mapBlitMat,
                    Mathf.Clamp(Mathf.RoundToInt(mapRect.width), 256, 1280),
                    Mathf.Clamp(Mathf.RoundToInt(mapRect.height), 256, 960),
                    profile, settings, paintTex,
                    viewCenterXZ, spanX, spanZ,
                    sceneTopoRT, sceneTopoBounds, camXZ, displayMode);

                if (mapRT != null)
                    GUI.DrawTexture(mapRect, mapRT, ScaleMode.StretchToFill, false);

                DrawTacticalHudOverlays(mapRect, profile, settings, activeCam, camXZ, lookXZ, horizHalfFovDeg,
                    viewCenterXZ, spanX, spanZ, toolMode, brushRadiusNorm, isCompactMiniMap: false);
            }

            // 处理游戏级交互（左键连笔绘制、Alt+左键/双击转向看云、右键/中键平移、滚轮朝光标无级缩放、Shift+滚轮调笔刷、拖拽超级单体）
            Event e = Event.current;
            if (e != null && mapRect.Contains(e.mousePosition))
            {
                Vector2 localMouse = e.mousePosition - mapRect.position;
                Vector2 mouseWorldXZ = LocalPixelToWorldXZ(localMouse, mapRect.size, viewCenterXZ, spanX, spanZ);

                if (e.type == EventType.MouseMove)
                {
                    Repaint();
                }
                else if (e.type == EventType.ScrollWheel)
                {
                    if ((e.modifiers & EventModifiers.Shift) != 0)
                    {
                        float factor = e.delta.y > 0f ? 0.88f : 1.14f;
                        brushRadiusNorm = Mathf.Clamp(brushRadiusNorm * factor, 0.010f, 0.32f);
                    }
                    else
                    {
                        // 以鼠标指向的世界坐标为锚点平滑无级缩放（就像真实游戏地图！）
                        float zoomMul = Mathf.Pow(1.13f, e.delta.y * 0.45f);
                        float nextSpanZ = Mathf.Clamp(spanZ * zoomMul, 800f, 180000f);
                        float nextSpanX = nextSpanZ * aspect;
                        Vector2 normOffset = new Vector2(localMouse.x / mapRect.width - 0.5f, 0.5f - localMouse.y / mapRect.height);
                        followCamera = false;
                        viewCenterXZ = mouseWorldXZ - new Vector2(normOffset.x * nextSpanX, normOffset.y * nextSpanZ);
                        viewSpanMeters = nextSpanZ;
                    }
                    e.Use();
                    Repaint();
                }
                else if ((e.type == EventType.MouseDrag && (e.button == 1 || e.button == 2))
                      || (e.type == EventType.MouseDrag && e.button == 0 && toolMode == 0 && !isDraggingSupercell))
                {
                    followCamera = false;
                    viewCenterXZ.x -= (e.delta.x / mapRect.width) * spanX;
                    viewCenterXZ.y += (e.delta.y / mapRect.height) * spanZ;
                    e.Use();
                    Repaint();
                }
                else if (e.type == EventType.MouseDown && e.button == 0)
                {
                    // Alt + 左键 或 双击：让 SceneView 镜头瞬间抬头转向点击处的云层！
                    if ((e.modifiers & EventModifiers.Alt) != 0 || e.clickCount == 2)
                    {
                        AimSceneCameraAtCloudPoint(mouseWorldXZ, profile);
                        e.Use();
                        Repaint();
                        return false;
                    }

                    // 检查是否点中了超级单体风暴中心图标（Ctrl+左键 或 漫游模式下直接拖拽风暴位置）
                    if (settings.CbCoverage > 0.01f && (toolMode == 0 || (e.modifiers & EventModifiers.Control) != 0))
                    {
                        Vector2 cbPx = WorldXZToLocalPixel(settings.CbOffsetXZ, mapRect.size, viewCenterXZ, spanX, spanZ);
                        if (Vector2.Distance(localMouse, cbPx) <= 18f)
                        {
                            Undo.RecordObject(profile, "Move Supercell Storm on Map");
                            isDraggingSupercell = true;
                            e.Use();
                            return false;
                        }
                    }

                    if (toolMode >= 1 && paintTex != null)
                    {
                        Vector2 paintUV = WorldXZToPaintUV(mouseWorldXZ, settings.CloudPaintCenterXZ, settings.CloudPaintWorldSize);
                        if (paintUV.x >= 0f && paintUV.x <= 1f && paintUV.y >= 0f && paintUV.y <= 1f)
                        {
                            Undo.RegisterCompleteObjectUndo(paintTex, "Paint Sky Tactical Map");
                            if (!settings.UseCloudPaint)
                            {
                                Undo.RecordObject(profile, "Enable Cloud Paint");
                                settings.UseCloudPaint = true;
                            }
                            isPaintingStroke = true;
                            prevPaintUV = paintUV;
                            ApplyToolAtUV(paintTex, paintUV, paintUV, brushRadiusNorm, brushStrength, toolMode, isDrag: false);
                            modified = true;
                            e.Use();
                            Repaint();
                        }
                        else
                        {
                            ShowNotification(new GUIContent(CloudSkyLoc.Tr(
                                "此处位于当前手绘画布虚线框外 — 点击右上角「画布 80km / 全天穹」即可扩展覆盖",
                                "現在のキャンバス点線枠外です — 右上の「範囲80km / 全天球」で拡張できます",
                                "Outside dashed paint canvas — click '80km / Full' at top-right to expand span")), 1.8d);
                            e.Use();
                        }
                    }
                }
                else if (e.type == EventType.MouseDrag && e.button == 0)
                {
                    if (isDraggingSupercell)
                    {
                        settings.CbOffsetXZ = new Vector2(Mathf.Round(mouseWorldXZ.x), Mathf.Round(mouseWorldXZ.y));
                        modified = true;
                        e.Use();
                        Repaint();
                    }
                    else if (isPaintingStroke && toolMode >= 1 && paintTex != null)
                    {
                        Vector2 paintUV = WorldXZToPaintUV(mouseWorldXZ, settings.CloudPaintCenterXZ, settings.CloudPaintWorldSize);
                        ApplyToolAtUV(paintTex, prevPaintUV, paintUV, brushRadiusNorm, brushStrength, toolMode, isDrag: true);
                        prevPaintUV = paintUV;
                        settings.UseCloudPaint = true;
                        modified = true;
                        e.Use();
                        Repaint();
                    }
                }
            }

            if (e != null && e.rawType == EventType.MouseUp)
            {
                isPaintingStroke = false;
                isDraggingSupercell = false;
            }

            return modified;
        }

        private bool DrawBottomBrushDock(Rect dockRect, CloudSkyUdsSettings settings, Texture2D paintTex, Vector2 camXZ, Vector2 lookXZ)
        {
            bool modified = false;
            NNKCloudGuiStyle.DrawRoundedBox(dockRect, new Color(0.088f, 0.122f, 0.172f, 0.98f),
                new Color(0.22f, 0.34f, 0.48f, 0.9f), 8f, 1f);

            GUILayout.BeginArea(new Rect(dockRect.x + 12f, dockRect.y + 8f, dockRect.width - 24f, dockRect.height - 14f));

            // 第一行：6 枚游戏技能栏风格战术画笔胶囊 + 高清画板/预设快捷按钮
            using (new EditorGUILayout.HorizontalScope())
            {
                string[] brushLabels =
                {
                    CloudSkyLoc.Tr("✋ 漫游 (0)", "✋ 移動 (0)", "✋ Pan (0)"),
                    CloudSkyLoc.Tr("☀ 晴空破云 (1)", "☀ 晴天穴 (1)", "☀ Clear Sky (1)"),
                    CloudSkyLoc.Tr("☁ 积云塑形 (2)", "☁ 積雲帯 (2)", "☁ Cumulus (2)"),
                    CloudSkyLoc.Tr("⛈ 浓云风暴 (3)", "⛈ 嵐雲 (3)", "⛈ Storm (3)"),
                    CloudSkyLoc.Tr("◌ 柔化边缘 (4)", "◌ ぼかし (4)", "◌ Feather (4)"),
                    CloudSkyLoc.Tr("⌫ 自然还原 (5)", "⌫ 復元 (5)", "⌫ Restore (5)")
                };
                int nextTool = NNKCloudGuiStyle.DrawSegmentedPills(Mathf.Clamp(toolMode, 0, 5), brushLabels, 26f);
                if (nextTool != toolMode)
                    toolMode = nextTool;

                GUILayout.Space(10f);
                if (paintTex != null && paintTex.width < 512)
                {
                    if (NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                        "升级 512² 高精画布", "512²高精細化", "Upgrade 512²"), 26f, 118f))
                    {
                        UpgradePaintTextureResolution(paintTex, 512);
                        modified = true;
                    }
                }
                if (paintTex != null && NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "清空重画", "全消去", "Clear All"), 26f, 74f))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Clear Sky Tactical Map");
                    NNKCloudTextureBakerWindow.ClearPaintTexture(paintTex);
                    modified = true;
                }
            }

            GUILayout.Space(6f);

            // 第二行：启用开关 + 画笔物理半径 + 力度 + 权重 + 一键前方开光/造云
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                bool nextUse = GUILayout.Toggle(settings.UseCloudPaint,
                    CloudSkyLoc.Tr("启用手绘生效", "手描き反映ON", "Active"), GUILayout.Width(102f));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(boundProfile, "Toggle Cloud Paint");
                    settings.UseCloudPaint = nextUse;
                    modified = true;
                }

                float radiusKm = brushRadiusNorm * settings.CloudPaintWorldSize * 0.001f;
                GUILayout.Label(CloudSkyLoc.Tr($"笔刷半径 ({radiusKm:0.1}km)", $"半径 ({radiusKm:0.1}km)", $"Size ({radiusKm:0.1}km)"),
                    EditorStyles.miniLabel, GUILayout.Width(106f));
                brushRadiusNorm = GUILayout.HorizontalSlider(brushRadiusNorm, 0.010f, 0.30f, GUILayout.MinWidth(90f));

                GUILayout.Space(8f);
                GUILayout.Label(CloudSkyLoc.Tr($"笔触浓度 ({(brushStrength * 100f):0}%)", $"濃度 ({(brushStrength * 100f):0}%)", $"Flow ({(brushStrength * 100f):0}%)"),
                    EditorStyles.miniLabel, GUILayout.Width(96f));
                brushStrength = GUILayout.HorizontalSlider(brushStrength, 0.08f, 1.0f, GUILayout.MinWidth(80f));

                GUILayout.Space(8f);
                EditorGUI.BeginChangeCheck();
                GUILayout.Label(CloudSkyLoc.Tr("全局混合", "全体強度", "Opacity"), EditorStyles.miniLabel, GUILayout.Width(52f));
                float nextOp = GUILayout.HorizontalSlider(settings.CloudPaintOpacity, 0f, 1f, GUILayout.Width(84f));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(boundProfile, "Edit Cloud Paint Opacity");
                    settings.CloudPaintOpacity = nextOp;
                    modified = true;
                }

                GUILayout.Space(10f);
                if (paintTex != null && NNKCloudGuiStyle.DrawSecondaryButton(CloudSkyLoc.Content(
                    "✨ 视线正前破云开光", "✨ 前方に晴天穴", "✨ Sunlit Gap Ahead"), 21f, 128f))
                {
                    Undo.RegisterCompleteObjectUndo(paintTex, "Stamp Sunlit Gap Ahead");
                    Undo.RecordObject(boundProfile, "Stamp Sunlit Gap Ahead");
                    settings.CloudPaintCenterXZ = new Vector2(Mathf.Round(camXZ.x), Mathf.Round(camXZ.y));
                    if (settings.CloudPaintWorldSize < 60000f) settings.CloudPaintWorldSize = 80000f;
                    Vector2 targetW = camXZ + lookXZ * Mathf.Min(9500f, settings.CloudPaintWorldSize * 0.18f);
                    Vector2 uv = WorldXZToPaintUV(targetW, settings.CloudPaintCenterXZ, settings.CloudPaintWorldSize);
                    NNKCloudTextureBakerWindow.StampRadialBrush(paintTex, uv, 0.16f, 1.0f, new Color(1f, 0f, 0f, 1f));
                    settings.UseCloudPaint = true;
                    modified = true;
                }
            }

            GUILayout.Space(4f);
            // 第三行：操作快捷键遥测说明条
            GUIStyle hintStyle = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.58f, 0.70f, 0.84f) } };
            GUILayout.Label(CloudSkyLoc.Tr(
                "操作指南：[左键拖拽] 连续绘云   [右键/中键拖拽] 平移大地图   [滚轮] 无级缩放(800m~180km)   [Shift+滚轮 或 [/]] 调画笔大小   [双击地图 / Alt+左键] Scene镜头瞬间抬头看向该处云层   [M/Esc] 关闭",
                "操作：[左ドラッグ] 描画  [右/中ドラッグ] 地図移動  [ホイール] ズーム  [Shift+ホイール] ブラシサイズ  [ダブルクリック/Alt+左] その地点の空へカメラを向ける  [M/Esc] 閉じる",
                "Controls: [LMB Drag] Paint  [RMB/MMB Drag] Pan  [Scroll] Zoom (800m..180km)  [Shift+Scroll or [/]] Brush Size  [Double-Click / Alt+LMB] Aim Scene Camera at Sky  [M/Esc] Close"),
                hintStyle);

            GUILayout.EndArea();
            return modified;
        }

        // =====================================================================
        // 共享 GPU 渲染与战术 HUD 叠加层（同时供全屏大地图与 Studio 小地图调用）
        // =====================================================================
        internal static void RenderMiniMapPreview(
            Rect miniRect,
            CloudSkyProfile profile,
            CloudSkyUdsSettings settings,
            Texture2D paintTex,
            Camera activeCam,
            Vector2 camXZ,
            Vector2 lookXZ,
            float horizHalfFovDeg,
            int brushMode,
            float brushRadiusNorm)
        {
            if (Event.current.type != EventType.Repaint || profile == null || settings == null || paintTex == null)
                return;

            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (activeScene.IsValid() && s_sharedTopoSceneHandle != activeScene.handle)
            {
                s_sharedTopoSceneHandle = activeScene.handle;
                CaptureSceneTopographyInto(ref s_sharedSceneTopoRT, ref s_sharedSceneTopoBounds);
            }

            float span = Mathf.Max(settings.CloudPaintWorldSize, 6000f);
            RenderTacticalMapTexture(ref s_sharedMiniMapRT, ref s_sharedMiniMapMat,
                384, 384,
                profile, settings, paintTex,
                settings.CloudPaintCenterXZ, span, span,
                s_sharedSceneTopoRT, s_sharedSceneTopoBounds, camXZ, 0);

            if (s_sharedMiniMapRT != null)
                GUI.DrawTexture(miniRect, s_sharedMiniMapRT, ScaleMode.StretchToFill, false);

            DrawTacticalHudOverlays(miniRect, profile, settings, activeCam, camXZ, lookXZ, horizHalfFovDeg,
                settings.CloudPaintCenterXZ, span, span, brushMode, brushRadiusNorm, isCompactMiniMap: true);
        }

        internal static void RenderTacticalMapTexture(
            ref RenderTexture rt,
            ref Material mat,
            int width,
            int height,
            CloudSkyProfile profile,
            CloudSkyUdsSettings settings,
            Texture2D paintTex,
            Vector2 viewCenter,
            float spanX,
            float spanZ,
            RenderTexture topoRT,
            Vector4 topoBounds,
            Vector2 camXZ,
            int mode)
        {
            Shader sh = Shader.Find(TacticalShaderName);
            if (sh == null)
                return;
            if (mat == null || mat.shader != sh)
            {
                if (mat != null) DestroyImmediate(mat);
                mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (rt == null || rt.width != width || rt.height != height)
            {
                if (rt != null) { rt.Release(); DestroyImmediate(rt); }
                rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    name = "CloudSky_TacticalMapRT",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                rt.Create();
            }

            CloudSkyUdsClouds assets = profile.UdsCloudAssets;
            if (assets != null)
            {
                if (assets.Formation != null) mat.SetTexture("_UdsFormationTex", assets.Formation);
                if (assets.Cells != null) mat.SetTexture("_UdsCellsTex", assets.Cells);
                if (assets.SupercellCurl != null) mat.SetTexture("_NnkSupercellCurlTex", assets.SupercellCurl);
            }
            mat.SetTexture("_NnkCloudPaintTex", paintTex != null ? paintTex : Texture2D.blackTexture);
            mat.SetTexture("_TacticalSceneTex", topoRT != null ? (Texture)topoRT : Texture2D.blackTexture);

            // 与 CloudSkyUdsDensity.cginc 严格一致的世界云海参数
            float internalDens = settings.GetEffectiveInternalDensity();
            float simplified = settings.UseV11CoverageSlider ? Mathf.Clamp01((settings.CloudCoverage - 6.6f) / 2.2f) : settings.Simplified;
            float macroVar = settings.UseV11CoverageSlider
                ? Mathf.Lerp(0.22f, 0.04f, Mathf.Clamp01(settings.CloudCoverage / 8.5f))
                : settings.MacroVariation;

            CloudSkyProfile effectiveProfile = CloudSkyAuthoringWindow.GetEffectivePreviewProfile(profile, out double liveAnimSeconds);
            float animTime = (float)liveAnimSeconds;
            Vector2 wind2 = new Vector2(effectiveProfile.Wind.x, effectiveProfile.Wind.y);
            Vector2 windNorm = wind2.sqrMagnitude > 1e-5f ? wind2.normalized : new Vector2(0.707f, 0.707f);
            Vector3 seedOff = effectiveProfile.GetSeedOffset();
            Vector2 windDrift = windNorm * (effectiveProfile.Wind.z * animTime)
                              + new Vector2(seedOff.x, seedOff.z)
                              + new Vector2(settings.OffsetMeters.x, settings.OffsetMeters.z);
            float wPhase = settings.FormationPhase + animTime * settings.FormationSpeed * 0.0045f;

            Vector3 sunDir = effectiveProfile.GetSunDirection();
            mat.SetVector("_MapViewRect", new Vector4(viewCenter.x, viewCenter.y, spanZ, settings.UseCloudPaint ? 1f : 0f));
            mat.SetVector("_MapViewSpanXZ", new Vector4(Mathf.Max(spanX, 100f), Mathf.Max(spanZ, 100f), 0f, 0f));
            mat.SetVector("_NnkCloudPaintMapping", new Vector4(
                settings.CloudPaintCenterXZ.x,
                settings.CloudPaintCenterXZ.y,
                Mathf.Clamp(settings.CloudPaintWorldSize, 6000f, 160000f),
                Mathf.Clamp01(settings.CloudPaintOpacity)));
            mat.SetVector("_CloudFieldParams", new Vector4(
                internalDens,
                Mathf.Max(settings.FormationScale, 1000f),
                wPhase,
                settings.FormationMipLevel));
            mat.SetVector("_CloudMacroParams", new Vector4(
                Mathf.Max(settings.MacroScale, 0.2f),
                macroVar,
                simplified,
                mode));
            mat.SetVector("_CloudClusterParams", new Vector4(
                Mathf.Clamp01(settings.ClusterGrouping),
                Mathf.Max(settings.ClusterScaleMeters, 18000f),
                Mathf.Max(height, 256),
                0f));
            mat.SetVector("_CloudDriftXZ", new Vector4(windDrift.x, windDrift.y, sunDir.x, sunDir.z));
            mat.SetVector("_SceneMapBounds", topoRT != null ? topoBounds : new Vector4(0f, 0f, 1000f, 0f));
            mat.SetVector("_CbMapParams", new Vector4(
                settings.CbOffsetXZ.x,
                settings.CbOffsetXZ.y,
                Mathf.Max(settings.CbScale, 28000f),
                settings.CbCoverage));
            mat.SetVector("_CamAndHorizon", new Vector4(
                camXZ.x,
                camXZ.y,
                Mathf.Max(profile.MaxCloudDistance, 12000f),
                profile.CloudBase));

            Graphics.Blit(Texture2D.blackTexture, rt, mat);
        }

        private static void DrawTacticalHudOverlays(
            Rect mapRect,
            CloudSkyProfile profile,
            CloudSkyUdsSettings settings,
            Camera activeCam,
            Vector2 camXZ,
            Vector2 lookXZ,
            float horizHalfFovDeg,
            Vector2 vCenter,
            float spanX,
            float spanZ,
            int currentTool,
            float brushRadNorm,
            bool isCompactMiniMap = false)
        {
            CloudSkyProfile effectiveProfile = CloudSkyAuthoringWindow.GetEffectivePreviewProfile(profile, out _);

            float w = mapRect.width;
            float h = mapRect.height;
            float pxPerMeter = h / Mathf.Max(spanZ, 1f);

            GUIStyle tagStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                fontSize = isCompactMiniMap ? 10 : 11,
                normal = { textColor = new Color(0.86f, 0.94f, 1f, 0.92f) }
            };
            GUIStyle subtleTag = new GUIStyle(EditorStyles.miniLabel)
            {
                fontSize = 10,
                normal = { textColor = new Color(0.62f, 0.78f, 0.92f, 0.85f) }
            };

            GUI.BeginClip(mapRect);
            Handles.BeginGUI();
            Color prevH = Handles.color;
            try
            {
                Vector2 camPt = WorldXZToLocalPixel(camXZ, mapRect.size, vCenter, spanX, spanZ);
                Vector3 origin3 = new Vector3(camPt.x, camPt.y, 0f);

                // 1. 自适应多档距离雷达圈（围绕玩家/镜头）
                float[] ringsKm = ChooseRadarRingsKm(spanZ);
                foreach (float rKm in ringsKm)
                {
                    float rPx = rKm * 1000f * pxPerMeter;
                    if (rPx < 22f || rPx > Mathf.Max(w, h) * 0.95f) continue;
                    Handles.color = new Color(0.45f, 0.80f, 1f, 0.22f);
                    Handles.DrawWireDisc(origin3, Vector3.forward, rPx);
                    string rLabel = rKm < 1f ? $"{(rKm * 1000f):0}m" : $"{rKm:0.#}km";
                    GUI.Label(new Rect(camPt.x + 4f, camPt.y - rPx + 1f, 56f, 15f), rLabel, subtleTag);
                }

                // 2. 太阳 ☀ 与月亮 ☽ 光照入射方位角边缘罗盘标（画云对光神器！）
                Vector3 sunDir = effectiveProfile.GetSunDirection();
                DrawCelestialRimBadge(w, h, new Vector2(sunDir.x, sunDir.z),
                    sunDir.y >= -0.06f ? new Color(1f, 0.82f, 0.34f, 0.96f) : new Color(0.52f, 0.64f, 0.86f, 0.75f),
                    isCompactMiniMap ? "☀" : $"☀ {CloudSkyLoc.Tr("太阳", "太陽", "Sun")} {(Mathf.Asin(Mathf.Clamp(sunDir.y, -1f, 1f)) * Mathf.Rad2Deg):0}°");

                if (effectiveProfile.MoonEnabled)
                {
                    Vector3 moonDir = effectiveProfile.GetMoonDirection();
                    if (moonDir.y > -0.05f)
                    {
                        DrawCelestialRimBadge(w, h, new Vector2(moonDir.x, moonDir.z),
                            new Color(0.74f, 0.86f, 1f, 0.90f),
                            isCompactMiniMap ? "☽" : $"☽ {CloudSkyLoc.Tr("月亮", "月", "Moon")}");
                    }
                }

                // 3. 远景超级单体积雨云 (Supercell Boss) 可拖拽地标
                if (settings.CbCoverage > 0.01f)
                {
                    Vector2 cbPt = WorldXZToLocalPixel(settings.CbOffsetXZ, mapRect.size, vCenter, spanX, spanZ);
                    Vector3 cb3 = new Vector3(cbPt.x, cbPt.y, 0f);
                    Handles.color = new Color(0.68f, 0.52f, 1f, 0.45f);
                    Handles.DrawWireDisc(cb3, Vector3.forward, settings.CbScale * 0.25f * pxPerMeter);
                    Handles.color = new Color(0.12f, 0.08f, 0.22f, 0.92f);
                    Handles.DrawSolidDisc(cb3, Vector3.forward, 9f);
                    Handles.color = new Color(0.78f, 0.62f, 1f, 1f);
                    Handles.DrawWireDisc(cb3, Vector3.forward, 9f);
                    float cbLabelX = cbPt.x > w - 125f ? Mathf.Max(6f, cbPt.x - 118f) : cbPt.x + 12f;
                    GUI.Label(new Rect(cbLabelX, Mathf.Clamp(cbPt.y - 8f, 4f, Mathf.Max(4f, h - 18f)), 114f, 16f),
                        isCompactMiniMap ? "⛈ CB" : CloudSkyLoc.Tr("⛈ 巨型砧状云 (可拖移)", "⛈ かなとこ雲", "⛈ Supercell CB"), tagStyle);
                }

                // 4. 场景 Main Camera（出生点参考锚）
                Camera mainCam = Camera.main;
                if (mainCam != null && mainCam != activeCam)
                {
                    Vector2 mXZ = new Vector2(mainCam.transform.position.x, mainCam.transform.position.z);
                    if (Vector2.Distance(mXZ, camXZ) > spanZ * 0.012f)
                    {
                        Vector2 mPt = WorldXZToLocalPixel(mXZ, mapRect.size, vCenter, spanX, spanZ);
                        Handles.color = new Color(0.98f, 0.80f, 0.26f, 0.95f);
                        Handles.DrawSolidDisc(new Vector3(mPt.x, mPt.y, 0f), Vector3.forward, 4.2f);
                        GUI.Label(new Rect(mPt.x + 6f, mPt.y - 8f, 64f, 16f), "Spawn/Cam", subtleTag);
                    }
                }

                // 5. 玩家 / Scene 镜头高精游戏箭头 + 渐变视野锥 (FOV Vision Cone)
                Vector2 guiLook = new Vector2(lookXZ.x, -lookXZ.y).normalized;
                float coneLen = Mathf.Clamp(Mathf.Min(profile.MaxCloudDistance * pxPerMeter, Mathf.Min(w, h) * 0.56f), 44f, 340f);
                const int segs = 20;
                for (int s = 0; s < segs; s++)
                {
                    float a0 = Mathf.Lerp(-horizHalfFovDeg, horizHalfFovDeg, (float)s / segs) * Mathf.Deg2Rad;
                    float a1 = Mathf.Lerp(-horizHalfFovDeg, horizHalfFovDeg, (float)(s + 1) / segs) * Mathf.Deg2Rad;
                    Vector2 d0 = RotateVec2(guiLook, a0) * coneLen;
                    Vector2 d1 = RotateVec2(guiLook, a1) * coneLen;
                    Handles.color = new Color(0.20f, 0.82f, 1.0f, 0.14f);
                    Handles.DrawAAConvexPolygon(origin3,
                        new Vector3(camPt.x + d0.x, camPt.y + d0.y, 0f),
                        new Vector3(camPt.x + d1.x, camPt.y + d1.y, 0f));
                }
                Vector2 lEdge = RotateVec2(guiLook, -horizHalfFovDeg * Mathf.Deg2Rad) * coneLen;
                Vector2 rEdge = RotateVec2(guiLook, horizHalfFovDeg * Mathf.Deg2Rad) * coneLen;
                Handles.color = new Color(0.32f, 0.88f, 1f, 0.72f);
                Handles.DrawAAPolyLine(2f, origin3, new Vector3(camPt.x + lEdge.x, camPt.y + lEdge.y, 0f));
                Handles.DrawAAPolyLine(2f, origin3, new Vector3(camPt.x + rEdge.x, camPt.y + rEdge.y, 0f));

                // 游戏主角战术箭头图标 (Chevron)
                Vector2 tip = camPt + guiLook * 11f;
                Vector2 wingL = camPt + RotateVec2(guiLook, 2.45f) * 8.5f;
                Vector2 wingR = camPt + RotateVec2(guiLook, -2.45f) * 8.5f;
                Vector2 tail = camPt - guiLook * 3.2f;
                Handles.color = new Color(0.04f, 0.10f, 0.16f, 0.95f);
                Handles.DrawSolidDisc(origin3, Vector3.forward, 9.5f);
                Handles.color = new Color(0.28f, 0.94f, 1.0f, 1f);
                Handles.DrawAAConvexPolygon(
                    new Vector3(tip.x, tip.y, 0f),
                    new Vector3(wingL.x, wingL.y, 0f),
                    new Vector3(tail.x, tail.y, 0f));
                Handles.DrawAAConvexPolygon(
                    new Vector3(tip.x, tip.y, 0f),
                    new Vector3(tail.x, tail.y, 0f),
                    new Vector3(wingR.x, wingR.y, 0f));

                // 6. 四周罗盘刻度与右下角游戏比例尺 (Scale Bar)
                GUI.Label(new Rect(w * 0.5f - 18f, 4f, 44f, 16f), "N  0°", tagStyle);
                GUI.Label(new Rect(w * 0.5f - 20f, h - 19f, 48f, 16f), "S 180°", tagStyle);
                GUI.Label(new Rect(6f, h * 0.5f - 8f, 48f, 16f), "W 270°", tagStyle);
                GUI.Label(new Rect(w - 46f, h * 0.5f - 8f, 44f, 16f), "E  90°", tagStyle);

                DrawScaleBar(w, h, pxPerMeter, tagStyle);

                // 右上角风速风向徽章
                Vector2 wind2 = new Vector2(profile.Wind.x, profile.Wind.y);
                if (wind2.sqrMagnitude > 1e-4f)
                {
                    Rect windBox = new Rect(w - (isCompactMiniMap ? 72f : 116f), 8f, isCompactMiniMap ? 64f : 108f, 24f);
                    EditorGUI.DrawRect(windBox, new Color(0.05f, 0.08f, 0.13f, 0.78f));
                    Vector2 wGui = new Vector2(wind2.x, -wind2.y).normalized;
                    Vector2 wc = new Vector2(windBox.x + 14f, windBox.center.y);
                    Handles.color = new Color(0.56f, 0.88f, 1f, 0.95f);
                    Handles.DrawAAPolyLine(2.2f,
                        new Vector3(wc.x - wGui.x * 7f, wc.y - wGui.y * 7f, 0f),
                        new Vector3(wc.x + wGui.x * 7f, wc.y + wGui.y * 7f, 0f));
                    Handles.DrawSolidDisc(new Vector3(wc.x + wGui.x * 7f, wc.y + wGui.y * 7f, 0f), Vector3.forward, 2.4f);
                    GUI.Label(new Rect(windBox.x + 26f, windBox.y + 4f, windBox.width - 28f, 16f),
                        isCompactMiniMap ? $"{profile.Wind.z:0}m/s" : $"{CloudSkyLoc.Tr("风速", "風速", "Wind")} {profile.Wind.z:0} m/s", subtleTag);
                }

                // 7. 鼠标悬停战术准星 + 世界坐标与预估仰角读数
                Vector2 lm = Event.current.mousePosition;
                if (lm.x >= 0f && lm.x <= w && lm.y >= 0f && lm.y <= h)
                {
                    if (currentTool >= 1)
                    {
                        float rWorld = brushRadNorm * settings.CloudPaintWorldSize;
                        float rPx = Mathf.Max(4f, rWorld * pxPerMeter);
                        Color ringCol = GetToolRingColor(currentTool);
                        Handles.color = ringCol;
                        Handles.DrawWireDisc(new Vector3(lm.x, lm.y, 0f), Vector3.forward, rPx);
                        Handles.color = new Color(ringCol.r, ringCol.g, ringCol.b, 0.35f);
                        Handles.DrawAAPolyLine(1.2f, new Vector3(lm.x - 6f, lm.y, 0f), new Vector3(lm.x + 6f, lm.y, 0f));
                        Handles.DrawAAPolyLine(1.2f, new Vector3(lm.x, lm.y - 6f, 0f), new Vector3(lm.x, lm.y + 6f, 0f));
                    }

                    Vector2 hoverW = LocalPixelToWorldXZ(lm, mapRect.size, vCenter, spanX, spanZ);
                    float distM = Vector2.Distance(hoverW, camXZ);
                    float camY = activeCam != null ? activeCam.transform.position.y : 2f;
                    float cloudMidY = profile.CloudBase + profile.CloudThickness * 0.35f;
                    float elevDeg = Mathf.Atan2(Mathf.Max(cloudMidY - camY, 10f), Mathf.Max(distM, 1f)) * Mathf.Rad2Deg;

                    if (!isCompactMiniMap)
                    {
                        Rect teleBox = new Rect(10f, h - 28f, 430f, 20f);
                        EditorGUI.DrawRect(teleBox, new Color(0.04f, 0.07f, 0.11f, 0.82f));
                        GUI.Label(new Rect(16f, h - 27f, 420f, 18f),
                            CloudSkyLoc.Tr(
                                $"坐标 ({hoverW.x:0}, {hoverW.y:0}) m  |  距镜头 {(distM * 0.001f):0.2} km  |  云层仰角 ~{elevDeg:0.0}°",
                                $"座標 ({hoverW.x:0}, {hoverW.y:0}) m  |  距離 {(distM * 0.001f):0.2} km  |  雲仰角 ~{elevDeg:0.0}°",
                                $"XZ ({hoverW.x:0}, {hoverW.y:0}) m  |  Dist {(distM * 0.001f):0.2} km  |  Cloud Elev ~{elevDeg:0.0}°"),
                            subtleTag);
                    }
                }
            }
            finally
            {
                Handles.color = prevH;
                Handles.EndGUI();
                GUI.EndClip();
            }
        }

        private static void DrawCelestialRimBadge(float w, float h, Vector2 dirXZ, Color col, string label)
        {
            if (dirXZ.sqrMagnitude < 1e-5f)
                return;
            Vector2 guiDir = new Vector2(dirXZ.x, -dirXZ.y).normalized;
            float halfW = Mathf.Max(20f, w * 0.5f - 22f);
            float halfH = Mathf.Max(20f, h * 0.5f - 22f);
            float tx = Mathf.Abs(guiDir.x) > 1e-4f ? halfW / Mathf.Abs(guiDir.x) : 1e6f;
            float ty = Mathf.Abs(guiDir.y) > 1e-4f ? halfH / Mathf.Abs(guiDir.y) : 1e6f;
            float t = Mathf.Min(tx, ty);
            Vector2 pos = new Vector2(w * 0.5f, h * 0.5f) + guiDir * t;

            Handles.color = new Color(0.05f, 0.08f, 0.12f, 0.88f);
            Handles.DrawSolidDisc(new Vector3(pos.x, pos.y, 0f), Vector3.forward, 8f);
            Handles.color = col;
            Handles.DrawWireDisc(new Vector3(pos.x, pos.y, 0f), Vector3.forward, 8f);

            var badgeStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                fontSize = 10,
                alignment = pos.x > w * 0.62f ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                normal = { textColor = col }
            };
            float labelW = label.Length <= 2 ? 20f : 92f;
            float rawX = pos.x > w * 0.62f ? (pos.x - 11f - labelW) : (pos.x + 11f);
            float clampedX = Mathf.Clamp(rawX, 6f, Mathf.Max(6f, w - labelW - 6f));
            float clampedY = Mathf.Clamp(pos.y - 8f, 4f, Mathf.Max(4f, h - 20f));
            GUI.Label(new Rect(clampedX, clampedY, labelW, 16f), label, badgeStyle);
        }

        private static void DrawScaleBar(float w, float h, float pxPerMeter, GUIStyle style)
        {
            float targetMeters = 80f / Mathf.Max(pxPerMeter, 1e-5f);
            float pow10 = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(Mathf.Max(targetMeters, 10f))));
            float nice = pow10;
            if (targetMeters / pow10 >= 5f) nice = pow10 * 5f;
            else if (targetMeters / pow10 >= 2f) nice = pow10 * 2f;

            float barPx = Mathf.Clamp(nice * pxPerMeter, 28f, 140f);
            float xRight = w - 14f;
            float xLeft = xRight - barPx;
            float yBar = h - 12f;

            EditorGUI.DrawRect(new Rect(xLeft - 6f, yBar - 16f, barPx + 12f, 22f), new Color(0.04f, 0.07f, 0.11f, 0.76f));
            EditorGUI.DrawRect(new Rect(xLeft, yBar, barPx, 2f), new Color(0.82f, 0.92f, 1f, 0.9f));
            EditorGUI.DrawRect(new Rect(xLeft, yBar - 4f, 2f, 6f), new Color(0.82f, 0.92f, 1f, 0.9f));
            EditorGUI.DrawRect(new Rect(xRight - 2f, yBar - 4f, 2f, 6f), new Color(0.82f, 0.92f, 1f, 0.9f));
            string unit = nice >= 1000f ? $"{(nice * 0.001f):0.#} km" : $"{nice:0} m";
            GUI.Label(new Rect(xLeft + 4f, yBar - 16f, barPx, 15f), unit, style);
        }

        private static float[] ChooseRadarRingsKm(float spanMeters)
        {
            if (spanMeters <= 4000f) return new[] { 0.25f, 0.5f, 1.0f, 1.5f };
            if (spanMeters <= 16000f) return new[] { 1f, 3f, 6f };
            if (spanMeters <= 45000f) return new[] { 5f, 12f, 20f };
            if (spanMeters <= 95000f) return new[] { 10f, 25f, 45f };
            return new[] { 15f, 35f, 70f };
        }

        private static Color GetToolRingColor(int tool)
        {
            switch (tool)
            {
                case 1: return new Color(1f, 0.78f, 0.28f, 0.95f);   // ☀ 晴空破云（暖阳金）
                case 2: return new Color(0.88f, 0.96f, 1.0f, 0.95f); // ☁ 积云塑形（云母白）
                case 3: return new Color(0.48f, 0.68f, 1.0f, 0.95f); // ⛈ 浓云风暴（雷暴靛蓝）
                case 4: return new Color(0.42f, 0.94f, 0.82f, 0.95f);// ◌ 柔化羽化（青碧）
                default: return new Color(0.75f, 0.82f, 0.90f, 0.90f);
            }
        }

        /// <summary>
        /// 双击或 Alt+左键地图任意点：自动让 SceneView 镜头转向仰望该世界坐标正上方的云层！
        /// </summary>
        private static void AimSceneCameraAtCloudPoint(Vector2 targetWorldXZ, CloudSkyProfile profile)
        {
            SceneView sv = SceneView.lastActiveSceneView;
            if (sv == null || sv.camera == null)
                return;
            Vector3 camPos = sv.camera.transform.position;
            float cloudTargetY = (profile != null ? profile.CloudBase : 650f)
                               + (profile != null ? profile.CloudThickness : 1100f) * 0.32f;
            Vector3 target3D = new Vector3(targetWorldXZ.x, Mathf.Max(cloudTargetY, camPos.y + 80f), targetWorldXZ.y);
            Vector3 dir = target3D - camPos;
            if (dir.sqrMagnitude < 1f)
                return;
            Quaternion lookRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            sv.LookAtDirect(camPos + dir.normalized * sv.cameraDistance, lookRot);
            sv.Repaint();
        }

        // =====================================================================
        // 连续胶囊笔触与局部高斯羽化笔刷算法
        // =====================================================================
        internal static void ApplyToolAtUV(
            Texture2D tex,
            Vector2 fromUV,
            Vector2 toUV,
            float radiusNorm,
            float strength,
            int tool,
            bool isDrag)
        {
            if (tex == null)
                return;

            if (!NNKCloudTextureBakerWindow.EnsurePaintTextureReadable(tex))
                return;

            float dist = Vector2.Distance(fromUV, toUV);
            float stepSize = Mathf.Max(radiusNorm * 0.28f, 0.004f);
            int steps = isDrag ? Mathf.Clamp(Mathf.CeilToInt(dist / stepSize), 1, 96) : 1;
            float perStepStrength = isDrag ? Mathf.Clamp01(strength * 0.42f) : strength;

            for (int i = 0; i < steps; i++)
            {
                float t = steps == 1 ? 1f : (float)(i + 1) / steps;
                Vector2 uv = Vector2.Lerp(fromUV, toUV, t);
                if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f)
                    continue;

                if (tool == 4)
                {
                    FeatherBlurBrush(tex, uv, radiusNorm, perStepStrength);
                }
                else
                {
                    Color targetCol = Color.black;
                    if (tool == 1) targetCol = new Color(1f, 0f, 0f, 1f);
                    else if (tool == 2) targetCol = new Color(0f, 1f, 0f, 1f);
                    else if (tool == 3) targetCol = new Color(0f, 0f, 1f, 1f);
                    NNKCloudTextureBakerWindow.StampRadialBrush(tex, uv, radiusNorm, perStepStrength, targetCol);
                }
            }
        }

        private static void FeatherBlurBrush(Texture2D tex, Vector2 centerUV, float radius, float strength)
        {
            int w = tex.width, h = tex.height;
            Color32[] src = tex.GetPixels32(0);
            Color32[] dst = (Color32[])src.Clone();
            int cx = Mathf.RoundToInt(centerUV.x * w);
            int cy = Mathf.RoundToInt(centerUV.y * h);
            int rPx = Mathf.Max(3, Mathf.RoundToInt(radius * Mathf.Min(w, h)));
            int minX = Mathf.Max(2, cx - rPx), maxX = Mathf.Min(w - 3, cx + rPx);
            int minY = Mathf.Max(2, cy - rPx), maxY = Mathf.Min(h - 3, cy + rPx);

            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / rPx;
                if (d >= 1f) continue;
                float wgt = (1f - d * d) * Mathf.Clamp01(strength * 0.75f);
                Color avg = (Color)src[y * w + x] * 0.28f
                          + ((Color)src[y * w + (x - 2)] + (Color)src[y * w + (x + 2)]
                           + (Color)src[(y - 2) * w + x] + (Color)src[(y + 2) * w + x]) * 0.18f;
                Color next = Color.Lerp(src[y * w + x], avg, wgt);
                next.a = 1f;
                dst[y * w + x] = next;
            }
            tex.SetPixels32(dst);
            tex.Apply(false, false);
            EditorUtility.SetDirty(tex);
        }

        private static void UpgradePaintTextureResolution(Texture2D tex, int newSize)
        {
            if (tex == null || tex.width >= newSize || !NNKCloudTextureBakerWindow.EnsurePaintTextureReadable(tex))
                return;
            Undo.RegisterCompleteObjectUndo(tex, "Upgrade Cloud Paint Texture 512x512");
            int oldW = tex.width, oldH = tex.height;
            Color[] oldPixels = tex.GetPixels();
            tex.Reinitialize(newSize, newSize, TextureFormat.RGBA32, false);
            Color[] newPixels = new Color[newSize * newSize];
            for (int y = 0; y < newSize; y++)
            for (int x = 0; x < newSize; x++)
            {
                float u = (float)x / (newSize - 1) * (oldW - 1);
                float v = (float)y / (newSize - 1) * (oldH - 1);
                int x0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, oldW - 1);
                int x1 = Mathf.Min(x0 + 1, oldW - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(v), 0, oldH - 1);
                int y1 = Mathf.Min(y0 + 1, oldH - 1);
                Color c0 = Color.Lerp(oldPixels[y0 * oldW + x0], oldPixels[y0 * oldW + x1], u - x0);
                Color c1 = Color.Lerp(oldPixels[y1 * oldW + x0], oldPixels[y1 * oldW + x1], u - x0);
                newPixels[y * newSize + x] = Color.Lerp(c0, c1, v - y0);
            }
            tex.SetPixels(newPixels);
            tex.Apply(false, false);
            EditorUtility.SetDirty(tex);
        }

        private void NotifyStudioAndSceneChanged()
        {
            if (boundProfile != null)
                EditorUtility.SetDirty(boundProfile);
            if (HasOpenInstances<CloudSkyAuthoringWindow>())
            {
                var studio = GetWindow<CloudSkyAuthoringWindow>(null, false);
                studio?.NotifyExternalProfileChanged();
            }
            SceneView.RepaintAll();
            Repaint();
        }

        private static Vector2 WorldXZToPaintUV(Vector2 worldXZ, Vector2 centerXZ, float worldSize)
        {
            float span = Mathf.Max(worldSize, 100f);
            return new Vector2((worldXZ.x - centerXZ.x) / span + 0.5f, (worldXZ.y - centerXZ.y) / span + 0.5f);
        }

        private static Vector2 LocalPixelToWorldXZ(Vector2 localPx, Vector2 rectSize, Vector2 viewCenter, float spanX, float spanZ)
        {
            float nx = localPx.x / Mathf.Max(rectSize.x, 1f) - 0.5f;
            float nz = 0.5f - localPx.y / Mathf.Max(rectSize.y, 1f);
            return new Vector2(viewCenter.x + nx * spanX, viewCenter.y + nz * spanZ);
        }

        private static Vector2 WorldXZToLocalPixel(Vector2 worldXZ, Vector2 rectSize, Vector2 viewCenter, float spanX, float spanZ)
        {
            float ux = (worldXZ.x - viewCenter.x) / Mathf.Max(spanX, 1f) + 0.5f;
            float uy = 0.5f - (worldXZ.y - viewCenter.y) / Mathf.Max(spanZ, 1f);
            return new Vector2(ux * rectSize.x, uy * rectSize.y);
        }

        private static Vector2 RotateVec2(Vector2 v, float rad)
        {
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
