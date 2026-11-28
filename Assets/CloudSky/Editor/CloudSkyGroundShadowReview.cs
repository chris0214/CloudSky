using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    public sealed class CloudSkyGroundShadowReview : EditorWindow
    {
        private const string Template = "Assets/CloudSky/Profiles/SkyPresets/LowSunShafts.asset";
        private const string Sample = "Assets/CloudSky/Profiles/SkyPresets/GroundShadowReview.asset";
        private const string Output = "Assets/CloudSkyBakes";
        private const string ReviewName = "Sea Level Cloud Shadow Review";
        private const string SeaLevelScene = Output + "/" + ReviewName + " 1/" + ReviewName + ".unity";
        private const string Receiver = "CloudSky/BIRP/Ground Shadow Receiver";
        internal const string Strength = "_GroundShadowStrength";
        internal const string ShadowShader = "Hidden/CloudSky/Ground Shadow Bake";
        private const int Grid = 257;
        private const int MapSize = 512;
        private const float Size = 20000f;
        internal static readonly Vector4 BoundsXZ = new Vector4(-Size / 2f, -Size / 2f, Size, Size);
        private static readonly Vector3 Observer = new Vector3(0f, 1.7f, 0f);
        private static readonly Quaternion View = Quaternion.LookRotation(new Vector3(0.98f, 0.02f, -0.20f));

        [SerializeField] private CloudSkyProfile profile;
        [SerializeField] private string scenePath;
        private string error;

        [MenuItem("Tools/CloudSky/Ground Cloud Shadows")]
        public static void Open() => Open(null);

        [Serializable]
        private struct ReviewSource
        {
            public string ProfileGuid;
            public string ProfilePath;
        }

#if CLOUDSKY_DEV_TOOLS
        [MenuItem("Tools/CloudSky/Preview Sea Level Clouds %&g")]
#endif
        public static void OpenLivePreview()
        {
            string scene = EditorSceneManager.GetActiveScene().path;
            Camera camera = Camera.main;
            if (Path.GetFileNameWithoutExtension(scene) != ReviewName || camera == null
                || GetGroundMaterial() == null)
            {
                Debug.LogWarning(CloudSkyLoc.Tr(
                    "请先打开海平面云影评图场景。",
                    "先に海面雲影プレビューシーンを開いてください。",
                    "Please open the Sea Level Cloud Shadow Review scene first."));
                return;
            }

            string manifestPath = Path.GetDirectoryName(scene).Replace('\\', '/') + "/Sky/Bake.json";
            var manifest = AssetDatabase.LoadAssetAtPath<TextAsset>(manifestPath);
            var source = manifest != null ? JsonUtility.FromJson<ReviewSource>(manifest.text) : default;
            string path = !string.IsNullOrEmpty(source.ProfileGuid)
                ? AssetDatabase.GUIDToAssetPath(source.ProfileGuid) : null;
            if (string.IsNullOrEmpty(path))
                path = source.ProfilePath;
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning(CloudSkyLoc.Tr(
                    "找不到这份评图场景的实时天空配置。",
                    "このプレビューシーンのリアルタイムスカイ設定が見つかりません。",
                    "Could not find the Sky Profile associated with this review scene."));
                return;
            }

            CloudSkyAuthoringWindow.OpenCloudReview(path, camera.transform.position, camera.transform.rotation, groundReview: true);
        }

        internal static void Open(CloudSkyProfile selection)
        {
            var window = GetWindow<CloudSkyGroundShadowReview>(CloudSkyLoc.Tr("地表云影", "地表の雲影", "Ground Shadows"));
            if (selection != null || window.profile == null)
            {
                window.profile = selection != null ? selection
                    : AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(Sample)
                    ?? AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(Template)
                    ?? CloudSkyContinuousBanks.EnsureSky();
            }
            if (Path.GetFileNameWithoutExtension(window.scenePath) != ReviewName)
            {
                window.scenePath = EditorPrefs.GetString(RecentSceneKey, "");
                if (Path.GetFileNameWithoutExtension(window.scenePath) != ReviewName
                    || AssetDatabase.LoadAssetAtPath<SceneAsset>(window.scenePath) == null)
                {
                    window.scenePath = null;
                    if (AssetDatabase.IsValidFolder(Output))
                    {
                        string[] reviews = AssetDatabase.FindAssets(ReviewName + " t:Scene", new[] { Output });
                        foreach (string review in reviews)
                        {
                            string candidate = AssetDatabase.GUIDToAssetPath(review);
                            if (string.IsNullOrEmpty(window.scenePath)
                                || File.GetLastWriteTimeUtc(candidate) > File.GetLastWriteTimeUtc(window.scenePath))
                                window.scenePath = candidate;
                        }
                    }
                }
            }
            window.minSize = new Vector2(320f, 140f);
            window.Show();
        }

        private void OnGUI()
        {
            profile = (CloudSkyProfile)EditorGUILayout.ObjectField(
                CloudSkyLoc.Tr("天空配置", "スカイ設定", "Sky Profile"), profile, typeof(CloudSkyProfile), false);
            using (new EditorGUI.DisabledScope(profile == null))
            {
                if (GUILayout.Button(CloudSkyLoc.Tr("烘焙并打开地形评图场景", "地形雲影シーンをベイクして開く", "Bake & Open Terrain Shadow Scene"))
                    && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    try
                    {
                        scenePath = CreateReviewScene(profile);
                        error = null;
                    }
                    catch (Exception exception)
                    {
                        error = exception.Message;
                        Debug.LogException(exception);
                    }
                }
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath ?? "") != null
                && EditorSceneManager.GetActiveScene().path != scenePath
                && GUILayout.Button("打开已烘焙的评图场景")
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(scenePath);
                if (Camera.main != null)
                    SceneView.lastActiveSceneView?.AlignViewToObject(Camera.main.transform);
            }

            Material ground = GetGroundMaterial();
            if (ground != null)
            {
                if (GUILayout.Button("实时预览云层"))
                    OpenLivePreview();
                float before = ground.GetFloat(Strength);
                float after = EditorGUILayout.Slider("地表云影强度", before, 0f, 1f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("关闭云影")) after = 0f;
                    if (GUILayout.Button("开启云影")) after = 1f;
                }
                if (after != before)
                {
                    Undo.RecordObject(ground, "Ground Cloud Shadow Strength");
                    ground.SetFloat(Strength, after);
                    EditorUtility.SetDirty(ground);
                    SceneView.RepaintAll();
                }
            }
            if (!string.IsNullOrEmpty(error))
                EditorGUILayout.HelpBox(error, MessageType.Error);
        }

        internal static string CreateReviewScene(CloudSkyProfile source)
        {
            if (!source.AnvilEnabled && (source.EnabledCloudShapes & CloudSkyProfile.UdsCloudMask) == 0)
                throw new InvalidOperationException("请先在天空配置中开启 UDS 云群或砧状积雨云。");

            string path = AssetDatabase.GenerateUniqueAssetPath(Output + "/" + ReviewName);
            Material ground = null;
            Mesh mesh = null;
            Texture2D transmission = null;
            try
            {
                mesh = BuildGround();
                using (var preview = new CloudSkyPreviewRenderer())
                {
                    Material snapshot = preview.Update(source, false, Observer, source.EffectiveAtmosphereSamples);
                    transmission = BakeTransmission(snapshot, source.GetSunDirection(), Observer);
                    AssetDatabase.CreateFolder(Output, Path.GetFileName(path));
                    var bake = CloudSkyCubemapBaker.Bake(snapshot, new CloudSkyBakeSettings
                    {
                        FaceSize = 1024,
                        ObservationPosition = Observer,
                        ViewSamples = source.ViewSamples,
                        SunSamples = source.SunSamples,
                        AtmosphereSamples = source.EffectiveAtmosphereSamples,
                        ShowProgress = false,
                        ProfilePath = AssetDatabase.GetAssetPath(source),
                        ConfigurationJson = EditorJsonUtility.ToJson(source),
                        Lighting = CloudSkyLightingSnapshot.FromProfile(source)
                    }, path, "Sky");
                    if (bake.Cancelled || bake.Material == null)
                        throw new InvalidOperationException("未能烘焙评图场景的天空。");

                    ground = new Material(RequireShader(Receiver)) { name = "Ground Cloud Shadow" };
                    ground.SetTexture("_GroundShadowMap", transmission);
                    ground.SetVector("_GroundShadowBounds", BoundsXZ);
                    AssetDatabase.CreateAsset(mesh, path + "/Terrain.asset");
                    AssetDatabase.CreateAsset(transmission, path + "/Cloud Sun Transmittance.asset");
                    AssetDatabase.CreateAsset(ground, path + "/Ground.mat");
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    RenderSettings.skybox = bake.Material;
                    var sun = new GameObject("Sun").AddComponent<Light>();
                    sun.type = LightType.Directional;
                    sun.renderMode = LightRenderMode.ForcePixel;
                    sun.shadows = LightShadows.Soft;
                    bake.Lighting.Apply(sun);

                    var terrain = new GameObject("Procedural Terrain", typeof(MeshFilter), typeof(MeshRenderer));
                    terrain.GetComponent<MeshFilter>().sharedMesh = mesh;
                    terrain.GetComponent<MeshRenderer>().sharedMaterial = ground;
                    var camera = new GameObject("Review Camera").AddComponent<Camera>();
                    camera.tag = "MainCamera";
                    camera.transform.SetPositionAndRotation(Observer, View);
                    camera.fieldOfView = 48f;
                    camera.nearClipPlane = 0.1f;
                    camera.farClipPlane = 50000f;
                    camera.allowHDR = false;
                    camera.renderingPath = RenderingPath.Forward;

                    string saved = path + "/" + ReviewName + ".unity";
                    if (!EditorSceneManager.SaveScene(scene, saved))
                        throw new IOException("评图场景保存失败。");
                    AssetDatabase.SaveAssets();
                    EditorPrefs.SetString(RecentSceneKey, saved);
                    SceneView.lastActiveSceneView?.AlignViewToObject(camera.transform);
                    return saved;
                }
            }
            finally
            {
                DestroyTemporary(mesh);
                DestroyTemporary(transmission);
                DestroyTemporary(ground);
            }
        }

        private static Texture2D BakeTransmission(Material sky, Vector3 sun, Vector3 observer)
        {
            var bake = new Material(RequireShader(ShadowShader));
            var height = BuildHeightMap(MapSize);
            var target = RenderTexture.GetTemporary(MapSize, MapSize, 0, RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            Texture2D result = null;
            try
            {
                ConfigureShadowMaterial(bake, sky, observer);
                bake.SetFloat("_ShadowSteps", 192f);
                bake.SetTexture("_GroundHeight", height);
                bake.SetVector("_SunDirection", sun);
                bake.SetVector("_GroundShadowBounds", BoundsXZ);
                ShaderUtil.CompilePass(bake, 0, true);
                if (ShaderUtil.ShaderHasError(bake.shader))
                    throw new InvalidOperationException("地表云影烘焙着色器编译失败。");
                GL.sRGBWrite = false;
                Graphics.Blit(null, target, bake, 0);
                RenderTexture.active = target;
                result = new Texture2D(MapSize, MapSize, TextureFormat.RGBAHalf, false, true)
                {
                    name = "Cloud Sun Transmittance",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                result.ReadPixels(new Rect(0, 0, MapSize, MapSize), 0, 0, false);
                result.Apply(false);
                return result;
            }
            catch
            {
                DestroyTemporary(result);
                throw;
            }
            finally
            {
                GL.sRGBWrite = srgb;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                DestroyImmediate(height);
                DestroyImmediate(bake);
            }
        }

        internal static void ConfigureShadowMaterial(Material target, Material sky, Vector3 observer)
        {
            target.CopyPropertiesFromMaterial(sky);
            target.shaderKeywords = Array.Empty<string>();
            bool hasAnvil = sky.IsKeywordEnabled(CloudSkyProfile.AnvilKeyword);
            bool hasUds = sky.IsKeywordEnabled(CloudSkyUdsClouds.Keyword)
                || (sky.IsKeywordEnabled("_CLOUDSKY_MIXED_CLOUDS")
                    && ((int)sky.GetFloat("_CloudShapeMask") & CloudSkyProfile.UdsCloudMask) != 0);
            target.SetFloat("_AnvilUdsEnabled", hasAnvil ? sky.GetFloat("_AnvilUdsEnabled") : hasUds ? 1f : 0f);
            target.SetFloat("_AnvilDensity", hasAnvil ? sky.GetFloat("_AnvilDensity") : 0f);
            target.SetVector("_GroundShadowObserver", observer);
        }

        internal static Texture2D BuildHeightMap(int size)
        {
            var height = new Texture2D(size, size, TextureFormat.RFloat, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var heights = new float[size * size];
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
                heights[z * size + x] = Elevation((x + 0.5f) / size, (z + 0.5f) / size);
            height.SetPixelData(heights, 0);
            height.Apply(false, true);
            return height;
        }

        internal static MeshRenderer FindReceiver()
        {
            var terrain = GameObject.Find("Procedural Terrain");
            if (terrain == null || terrain.scene != EditorSceneManager.GetActiveScene()
                || !terrain.TryGetComponent(out MeshRenderer renderer))
                return null;
            Material material = renderer.sharedMaterial;
            return material != null && material.shader.name == Receiver ? renderer : null;
        }

        private static Material GetGroundMaterial() => FindReceiver()?.sharedMaterial;

        private static Mesh BuildGround()
        {
            var vertices = new Vector3[Grid * Grid];
            var triangles = new int[(Grid - 1) * (Grid - 1) * 6];
            int triangle = 0;
            for (int z = 0; z < Grid; z++)
            for (int x = 0; x < Grid; x++)
            {
                float u = x / (Grid - 1f);
                float v = z / (Grid - 1f);
                int i = z * Grid + x;
                vertices[i] = new Vector3(BoundsXZ.x + Size * u, Elevation(u, v), BoundsXZ.y + Size * v);
                if (x == Grid - 1 || z == Grid - 1) continue;
                triangles[triangle++] = i;
                triangles[triangle++] = i + Grid;
                triangles[triangle++] = i + 1;
                triangles[triangle++] = i + 1;
                triangles[triangle++] = i + Grid;
                triangles[triangle++] = i + Grid + 1;
            }
            var mesh = new Mesh { name = "Procedural Watershed", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Vector3[] normals = mesh.normals;
            var colors = new Color[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = vertices[i];
                float patch = Mathf.PerlinNoise(p.x * 0.00048f + 17f, p.z * 0.00048f + 21f);
                float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.24f, 1f - normals[i].y));
                Color cover = Color.Lerp(new Color(0.10f, 0.16f, 0.07f), new Color(0.29f, 0.30f, 0.15f), patch);
                colors[i] = Color.Lerp(cover, new Color(0.28f, 0.245f, 0.19f), rock);
            }
            mesh.colors = colors;
            return mesh;
        }

        private static float Elevation(float u, float v)
        {
            float foothills = Mathf.PerlinNoise(3.4f * u + 11f, 3.4f * v + 23f);
            float warp = (Mathf.PerlinNoise(4f * u + 31f, 5f * v + 41f) - 0.5f) * 0.14f;
            float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(6f * u + 5f, 7f * (v + warp) + 9f) - 1f);
            float basin = Mathf.SmoothStep(0f, 1f, Mathf.Abs(v - 0.48f - 0.12f * Mathf.Sin(7f * u)) * 4.2f);
            float detail = Mathf.PerlinNoise(38f * u + 13f, 38f * v + 19f);
            float distance = new Vector2(u - 0.5f, v - 0.5f).magnitude * Size;
            float relief = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(120f, 2300f, distance));
            return relief * (24f + 80f * foothills + 295f * basin * Mathf.Pow(ridge, 3.3f)
                * (0.45f + 0.55f * foothills) + 24f * detail);
        }

        internal static Shader RequireShader(string name)
        {
            Shader shader = Shader.Find(name);
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("无法加载 " + name);
            return shader;
        }

        private static string RecentSceneKey => "CloudSky.GroundShadowReview." + Application.dataPath;

        private static void DestroyTemporary(Object value)
        {
            if (value != null && !EditorUtility.IsPersistent(value))
                DestroyImmediate(value);
        }

        public static void Verify()
        {
            int exit = 1;
            CloudSkyProfile controls = null;
            try
            {
                string[] arguments = Environment.GetCommandLineArgs();
                string evidence = arguments[Array.IndexOf(arguments, "-groundOutput") + 1];
                Directory.CreateDirectory(evidence);
                var source = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(Sample);
                if (source == null)
                {
                    source = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(Template).DuplicateToAsset(Sample);
                    source.ManualSunElevationDegrees = 24f;
                    source.AtmosphereAltitude = 0f;
                    source.SunIntensity = 12f;
                    source.UdsSettings.CloudDensity = 1.29f;
                    source.UdsSettings.OffsetMeters = new Vector3(-2740f, 0f, 0f);
                    source.AnvilPosition = new Vector2(9490f, -6900f);
                    EditorUtility.SetDirty(source);
                    AssetDatabase.SaveAssets();
                }
                controls = Instantiate(source);
                controls.hideFlags = HideFlags.HideAndDontSave;
                controls.AtmosphereAltitude = 0f;
                string path = CreateReviewScene(controls);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
                EditorSceneManager.OpenScene(path);
                Material material = GetGroundMaterial();
                var map = material.GetTexture("_GroundShadowMap") as Texture2D;
                ReportTransmission("Combined, after scene reopen", map, true);
                var camera = Camera.main;
                float cloudBase = Mathf.Min(controls.CloudBase, controls.AnvilBase);
                var terrain = GameObject.Find("Procedural Terrain").GetComponent<MeshFilter>();
                Vector3 vertex = terrain.transform.TransformPoint(terrain.sharedMesh.vertices[(Grid * Grid - 1) / 2]);
                Debug.Log($"Terrain under camera: {vertex.y:F1} m; camera: {camera.transform.position.y:F1} m; cloud base: {cloudBase:F0} m.");
                Require(vertex == Vector3.zero && camera.transform.position == Observer && controls.AtmosphereAltitude == 0f
                    && Observer.y < cloudBase, "The reopened review scene is not at sea level.");
                Require(Vector3.Dot(-RenderSettings.sun.transform.forward, controls.GetSunDirection()) > 0.9999f,
                    "The reopened scene has a different sun direction.");
                Color32[] on = Capture(camera, Path.Combine(evidence, "02-shadows-on.png"));
                material.SetFloat(Strength, 0f);
                Color32[] off;
                try { off = Capture(camera, Path.Combine(evidence, "01-shadows-off.png")); }
                finally { material.SetFloat(Strength, 1f); }
                Require(!ShaderUtil.ShaderHasError(material.shader), "The terrain receiver had a shader error.");
                int changed = 0;
                int brighter = 0;
                int maxDelta = 0;
                for (int i = 0; i < on.Length; i++)
                {
                    int delta = off[i].g - on[i].g;
                    if (delta > 5) changed++;
                    if (delta < -3) brighter++;
                    maxDelta = Math.Max(maxDelta, delta);
                }
                Debug.Log($"Terrain render: {changed} pixels darkened, {brighter} brightened, max green delta {maxDelta}.");
                Require(changed > on.Length * 0.02f && brighter == 0, "The receiver did not visibly attenuate direct light.");

                using (var preview = new CloudSkyPreviewRenderer())
                {
                    controls.AnvilEnabled = false;
                    CheckCaster(preview, controls, "UDS only", true);
                    controls.AnvilEnabled = true;
                    controls.CloudShapeMask = 0;
                    CheckCaster(preview, controls, "Anvil only", true);
                    controls.AnvilEnabled = false;
                    CheckCaster(preview, controls, "Cloudless", false);
                }
                Debug.Log($"Ground shadow verification passed. Scene: {path}");
                exit = 0;
            }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                DestroyTemporary(controls);
                if (Application.isBatchMode) EditorApplication.Exit(exit);
            }
        }

        public static void VerifyLive()
        {
            int exit = 1;
            CloudSkyProfile source = null;
            Material warmup = null;
            try
            {
                string[] arguments = Environment.GetCommandLineArgs();
                string evidence = arguments[Array.IndexOf(arguments, "-groundOutput") + 1];
                Directory.CreateDirectory(evidence);
                var spatial = new Vector3Int(512, 32, (int)CloudSkyDiffusionModel.SpatialScattering);
                for (int i = -1; i <= 2; i++)
                {
                    Vector3Int expected = i == 2 ? spatial : new Vector3Int(16, 2, 2);
                    Require(CloudSkyAuthoringWindow.CustomPreviewSettings(spatial, i) == expected,
                        "Spatial preview did not reset its budget only on entry.");
                }
                EditorSceneManager.OpenScene(SeaLevelScene);
                var camera = Camera.main;
                MeshRenderer ground = FindReceiver();
                var asset = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(Sample);
                Require(camera != null && ground != null && asset != null, "The sea-level review assets are incomplete.");
                source = Instantiate(asset);
                source.hideFlags = HideFlags.HideAndDontSave;
                source.AnvilEnabled = true;
                source.LensFlareEnabled = false;
                var view = camera.transform.position;
                Color32[] baseline = Capture(camera, Path.Combine(evidence, "00-baked.png"), 640, 360);
                using (var sky = new CloudSkyPreviewRenderer())
                using (var live = new CloudSkyLiveShadows(ground))
                {
                    Material material = sky.Update(source, false, view, source.EffectiveAtmosphereSamples);
                    Require(material.GetFloat("_SpatialPreviewBudget") == 4f, "Full quality snapshot lost its original budget.");
                    warmup = new Material(RequireShader(ShadowShader));
                    ShaderUtil.CompilePass(warmup, 0, true);
                    ShaderUtil.CompilePass(warmup, 1, true);
                    Require(!ShaderUtil.ShaderHasError(warmup.shader), "The live shadow shader did not compile.");
                    live.Update(material, view, 0f, false);
                    Color32[] off = Capture(camera, Path.Combine(evidence, "01-ground-off.png"), 640, 360);
                    live.Update(material, view, 1f, false);
                    Color32[] on = Capture(camera, Path.Combine(evidence, "02-ground-on.png"), 640, 360);
                    Require(!live.Pending && ChangedPixels(off, on) > 500, "Live cloud shadow did not affect the terrain.");
                    Color[] combined = ReadLiveMap(ground);
                    source.ManualSunElevationDegrees = 14f;
                    live.Update(sky.Update(source, false, view, source.EffectiveAtmosphereSamples), view, 1f, false);
                    Require(MapDifference(combined, ReadLiveMap(ground)) > 0.01f, "Ground projection did not follow the sun.");
                    source.ManualSunElevationDegrees = asset.ManualSunElevationDegrees;
                    source.AnvilEnabled = false;
                    live.Update(sky.Update(source, false, view, source.EffectiveAtmosphereSamples), view, 1f, false);
                    Color[] uds = ReadLiveMap(ground);
                    Require(Array.Exists(uds, p => p.r < 0.8f), "UDS alone did not make a live shadow.");
                    source.UdsSettings.OffsetMeters += new Vector3(1400f, 0f, 730f);
                    live.Update(sky.Update(source, false, view, source.EffectiveAtmosphereSamples), view, 1f, false);
                    Color[] shifted = ReadLiveMap(ground);
                    Require(MapDifference(uds, shifted) > 0.01f, "Ground projection did not follow cloud edits.");
                    source.AnimationTimeSeconds += 60d;
                    live.Update(sky.Update(source, false, view, source.EffectiveAtmosphereSamples), view, 1f, false);
                    Require(MapDifference(shifted, ReadLiveMap(ground)) > 0.005f, "Ground projection did not follow cloud time.");
                    source.CloudShapeMask = 0;
                    source.AnvilEnabled = true;
                    live.Update(sky.Update(source, false, view, source.EffectiveAtmosphereSamples), view, 1f, false);
                    Require(Array.Exists(ReadLiveMap(ground), p => p.r < 0.8f), "Anvil alone did not make a live shadow.");
                    source.AnvilEnabled = false;
                    live.Update(sky.Update(source, false, view, source.EffectiveAtmosphereSamples), view, 1f, false);
                    Require(Array.TrueForAll(ReadLiveMap(ground), p => p.r == 1f), "Cloudless ground should receive full sun.");
                }
                Require(camera.GetCommandBuffers(CameraEvent.BeforeForwardAlpha).Length == 0
                    && camera.depthTextureMode == DepthTextureMode.None
                    && ChangedPixels(baseline, Capture(camera, Path.Combine(evidence, "05-restored.png"), 640, 360)) == 0,
                    "Stopping live shadows did not restore the review scene.");
                CheckLiveSky(camera, source, evidence);
                Debug.Log("Live ground and volume verification passed.");
                exit = 0;
            }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                DestroyTemporary(warmup);
                DestroyTemporary(source);
                if (Application.isBatchMode) EditorApplication.Exit(exit);
            }
        }

        public static void VerifyLiveMenu()
        {
            try
            {
                string[] arguments = Environment.GetCommandLineArgs();
                string evidence = arguments[Array.IndexOf(arguments, "-groundOutput") + 1];
                EditorSceneManager.OpenScene(SeaLevelScene);
                MeshRenderer ground = FindReceiver();
                Camera camera = Camera.main;
                Require(ground != null && camera != null, "The sea-level review scene is incomplete.");
                Material original = RenderSettings.skybox;
                OpenLivePreview();
                var window = GetWindow<CloudSkyAuthoringWindow>();
                var properties = new MaterialPropertyBlock();
                bool closed = false;
                double deadline = EditorApplication.timeSinceStartup + 120d;
                EditorApplication.update += Check;

                void Check()
                {
                    try
                    {
                        if (!closed)
                        {
                            ground.GetPropertyBlock(properties);
                            if (RenderSettings.skybox == original
                                || !(properties.GetTexture("_GroundShadowMap") is RenderTexture))
                            {
                                Require(EditorApplication.timeSinceStartup < deadline,
                                    "The sea-level menu timed out waiting for the live sky and cloud shadow.");
                                return;
                            }
                            Capture(camera, Path.Combine(evidence, "13-live-menu.png"), 640, 360);
                            window.Close();
                            closed = true;
                            return;
                        }
                        bool skyRestored = RenderSettings.skybox == original;
                        bool groundRestored = !ground.HasPropertyBlock();
                        Require(skyRestored && groundRestored,
                            $"Closing Sky Studio did not restore the scene (sky: {skyRestored}; ground: {groundRestored}).");
                        Debug.Log("Sea-level menu started the live sky and shadow and restored the scene on close.");
                        EditorApplication.update -= Check;
                        if (Application.isBatchMode) EditorApplication.Exit(0);
                    }
                    catch (Exception exception)
                    {
                        EditorApplication.update -= Check;
                        if (window != null) window.Close();
                        Debug.LogException(exception);
                        if (Application.isBatchMode) EditorApplication.Exit(1);
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static void CheckDepthStop(Camera camera, CloudSkyLiveShadows live, Material sky, Vector3 view,
            string evidence)
        {
            GameObject blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                blocker.transform.position = camera.ViewportToWorldPoint(new Vector3(0.5f, 0.42f, 0.5f));
                blocker.transform.localScale = Vector3.one * 0.15f;
                live.Update(sky, view, 0f, false);
                Color32[] clear = Capture(camera, Path.Combine(evidence, "06-depth-volume-off.png"), 640, 360);
                live.Update(sky, view, 0f, true);
                Color32[] volume = Capture(camera, Path.Combine(evidence, "07-depth-volume-on.png"), 640, 360);
                int center = 151 * 640 + 320;
                int delta = Math.Abs(clear[center].g - volume[center].g);
                int outside = ChangedPixels(clear, volume);
                Debug.Log($"Depth stop: foreground delta {delta}, frame changed {outside} pixels.");
                Require(delta <= 1 && outside > 500, "Volume did not stop at the foreground object.");
            }
            finally { DestroyImmediate(blocker); }
        }

        private static void CheckLiveSky(Camera camera, CloudSkyProfile source, string evidence)
        {
            using (var sky = new CloudSkyPreviewRenderer())
            using (var live = new CloudSkyLiveShadows(FindReceiver()))
            {
                Vector3 view = camera.transform.position;
                var lowSun = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(Template);
                Require(lowSun != null, "Missing the low-sun review profile.");
                EditorUtility.CopySerialized(lowSun, source);
                source.ViewSamples = 64;
                source.SunSamples = 16;
                Vector3 sun = source.GetSunDirection();
                camera.transform.rotation = Quaternion.LookRotation(new Vector3(sun.x, 0.09f, sun.z));
                CloudSkyLightingSnapshot.FromProfile(source).Apply(RenderSettings.sun);
                Material material = sky.Update(source, false, view, source.EffectiveAtmosphereSamples);
                RenderSettings.skybox = material;
                live.Update(material, view, 1f, false);
                Color32[] dry = Capture(camera, Path.Combine(evidence, "08-dawn-sky-and-ground.png"), 768, 432);
                live.Update(material, view, 1f, true);
                Color32[] wet = Capture(camera, Path.Combine(evidence, "09-dawn-with-near-volume.png"), 768, 432);
                int changed = ChangedPixels(dry, wet);
                int skyChanged = ChangedPixels(dry, wet, 768 * 240);
                Debug.Log($"Low-altitude haze changed {changed} pixels, including {skyChanged} in the upper frame.");
                Require(skyChanged > 500 && changed - skyChanged > 500 && !live.Pending,
                    "Cloud-gap volume should affect both sky and terrain.");
                Require(camera.GetCommandBuffers(CameraEvent.BeforeForwardAlpha).Length > 0,
                    "The depth-aware volume was not attached to the camera.");
                CheckDepthStop(camera, live, material, view, evidence);
                source.UdsSettings.OffsetMeters += new Vector3(3000f, 0f, 1000f);
                material = sky.Update(source, false, view, source.EffectiveAtmosphereSamples);
                live.Update(material, view, 1f, false);
                Color32[] shiftedDry = Capture(camera, null, 768, 432);
                live.Update(material, view, 1f, true);
                Color32[] shiftedWet = Capture(camera, Path.Combine(evidence, "14-shifted-clouds.png"), 768, 432);
                int moved = 0;
                for (int i = 768 * 240; i < wet.Length; i++)
                    if (Math.Abs((wet[i].g - dry[i].g) - (shiftedWet[i].g - shiftedDry[i].g)) > 4)
                        moved++;
                Require(moved > 500, "Moving the UDS clouds did not move the volume pattern.");
                Debug.Log($"Moving the clouds changed the haze contribution in {moved} upper-frame pixels.");

                source.CloudShapeMask = 0;
                source.AnvilEnabled = false;
                material = sky.Update(source, false, view, source.EffectiveAtmosphereSamples);
                live.Update(material, view, 0f, false);
                Color32[] clearDry = Capture(camera, null, 640, 360);
                live.Update(material, view, 0f, true);
                Color32[] clearWet = Capture(camera, Path.Combine(evidence, "15-no-clouds.png"), 640, 360);
                Require(ChangedPixels(clearDry, clearWet) == 0, "Cloudless sky should not turn on the cloud-gap volume.");
                live.Update(material, view, 0f, false);

                EditorUtility.CopySerialized(lowSun, source);
                source.ViewSamples = 144;
                source.SunSamples = 16;
                source.CloudShapeMask = 0;
                source.AnvilScale = 0.42f;
                source.AnvilBase = 1100f;
                source.AnvilPosition = new Vector2(0f, 5100f);
                source.AnvilDensity = 1.5f;
                source.ManualSunElevationDegrees = 21f;
                source.ManualSunAzimuthDegrees = 0f;
                camera.transform.SetPositionAndRotation(view + Vector3.up * 95f, Quaternion.Euler(-11f, 8f, 0f));
                Vector3 rainView = camera.transform.position;
                CloudSkyLightingSnapshot.FromProfile(source).Apply(RenderSettings.sun);
                material = sky.Update(source, false, rainView, source.EffectiveAtmosphereSamples);
                live.Update(material, rainView, 1f, false);
                Capture(camera, Path.Combine(evidence, "16-anvil-gap-off.png"), 850, 480);
                live.Update(material, rainView, 1f, true, haze: 0.75f);
                Capture(camera, Path.Combine(evidence, "17-anvil-gap-on.png"), 850, 480);
                live.Update(material, view, 0f, false);
                camera.transform.position = view;

                EditorUtility.CopySerialized(lowSun, source);
                source.DiffusionModel = CloudSkyDiffusionModel.SpatialScattering;
                source.CloudLightShafts = 0f;
                source.ViewSamples = 16;
                source.SunSamples = 2;
                material = sky.Update(source, false, view, source.EffectiveAtmosphereSamples);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                ShaderUtil.CompilePass(material, 0, true);
                Require(!ShaderUtil.ShaderHasError(material.shader), "Spatial scattering shader failed to compile.");
                Debug.Log($"Spatial scattering compile request: {timer.Elapsed.TotalMilliseconds:F0} ms.");
                material.SetFloat("_SpatialPreviewBudget", 1f);
                Capture(camera, Path.Combine(evidence, "10-spatial-preview-warmup.png"), 160, 90);
                timer.Restart();
                Capture(camera, Path.Combine(evidence, "11-spatial-preview-minimum.png"), 160, 90);
                long minimum = timer.ElapsedMilliseconds;
                material.SetFloat("_SpatialPreviewBudget", 4f);
                material.SetFloat("_ViewSteps", 512f);
                material.SetFloat("_LightSteps", 32f);
                timer.Restart();
                Capture(camera, Path.Combine(evidence, "12-spatial-preview-full.png"), 160, 90);
                Debug.Log($"Spatial scattering with cached shader (160x90, render plus readback and PNG): " +
                    $"16/2 low budget {minimum} ms, 512/32 full budget {timer.ElapsedMilliseconds} ms.");
            }
        }

        private static Color[] ReadLiveMap(MeshRenderer ground)
        {
            var properties = new MaterialPropertyBlock();
            ground.GetPropertyBlock(properties);
            var map = properties.GetTexture("_GroundShadowMap") as RenderTexture;
            Require(map != null, "Expected a GPU-only live ground map.");
            var frame = new Texture2D(map.width, map.height, TextureFormat.RGBAHalf, false, true);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = map;
                frame.ReadPixels(new Rect(0, 0, map.width, map.height), 0, 0);
                return frame.GetPixels();
            }
            finally
            {
                RenderTexture.active = previous;
                DestroyImmediate(frame);
            }
        }

        private static float MapDifference(Color[] a, Color[] b)
        {
            float sum = 0f;
            for (int i = 0; i < a.Length; i++) sum += Mathf.Abs(a[i].r - b[i].r);
            float mean = sum / a.Length;
            Debug.Log($"Mean live transmittance change: {mean:F4}");
            return mean;
        }

        private static int ChangedPixels(Color32[] a, Color32[] b, int start = 0)
        {
            int changed = 0;
            for (int i = start; i < a.Length; i++)
                if (Math.Abs(a[i].g - b[i].g) > 2) changed++;
            return changed;
        }

        private static void CheckCaster(CloudSkyPreviewRenderer preview, CloudSkyProfile profile, string label,
            bool expectShadow)
        {
            Material snapshot = preview.Update(profile, false, Observer, profile.EffectiveAtmosphereSamples);
            Texture2D texture = BakeTransmission(snapshot, profile.GetSunDirection(), Observer);
            try { ReportTransmission(label, texture, expectShadow); }
            finally { DestroyImmediate(texture); }
        }

        private static void ReportTransmission(string label, Texture2D texture, bool expectShadow)
        {
            Require(texture != null && texture.width == MapSize, label + " missing transmittance map.");
            int shadow = 0;
            int clear = 0;
            foreach (Color pixel in texture.GetPixels())
            {
                Require(pixel.r >= 0f && pixel.r <= 1f, label + " transmittance out of range.");
                if (pixel.r < 0.85f) shadow++;
                if (pixel.r > 0.995f) clear++;
            }
            Debug.Log($"{label}: {shadow} shadow texels, {clear} clear texels out of {MapSize * MapSize}.");
            Require(expectShadow ? shadow > 250 && clear > 250 : clear == MapSize * MapSize,
                label + " did not produce the expected footprint.");
        }

        private static Color32[] Capture(Camera camera, string path, int width = 1280, int height = 720)
        {
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            var frame = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                if (path != null) File.WriteAllBytes(path, frame.EncodeToPNG());
                return frame.GetPixels32();
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                DestroyImmediate(frame);
            }
        }

        private static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException(message);
        }
    }
}
