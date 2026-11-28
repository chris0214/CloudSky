using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    /// <summary>
    /// Maintains the lightweight zero-script "CloudSky Weather Volume" atmospheric shell for
    /// 3D Exponential Height Fog, Swirling Valley Cloud-Sea Fog, Dust Haze, and Screen-Space 3D
    /// Storm Lightning Bounce (0 runtime C# scripts).
    /// Automatically disables the MeshRenderer (0 draw calls, 0.00ms GPU cost) when Height Fog,
    /// Dust Haze, and Storm Lightning Bounce are all inactive.
    /// Near-field Rain & Snow live in the standalone CloudRain & CloudSnow packages.
    /// </summary>
    [InitializeOnLoad]
    internal static class CloudSkyWeatherVolumeSync
    {
        internal const string VolumeObjectName = "CloudSky Weather Volume";
        internal const string WeatherShaderName = "CloudSky/BIRP/World Space 3D Weather Volume";
        internal const string DefaultMaterialPath = "Assets/CloudSky/Profiles/NNKCloud/NNKCloud_WeatherVolume.mat";

        private static readonly string[] SyncedFloatProps =
        {
            "_AtmosphereModel", "_AirDensity", "_AerosolDensity", "_OzoneDensity",
            "_SunIntensity", "_SunCloudIntensity", "_AmbientIntensity",
            "_AtmosphereAltitude", "_Exposure", "_TwilightAutoExposure",
            "_TwilightBlueClarity", "_ToneMap", "_SkySteps",
            "_MoonEnabled", "_MoonIntensity", "_MoonDiskIntensity", "_MoonAngularRadius",
            "_MoonRotation", "_MoonPhaseBrightness", "_MoonPhaseFromSun", "_MoonPhaseAngle",
            "_MoonSkyViewValid", "_StarsEnabled", "_GalaxyEnabled", "_NightAtmosphere", "_AuroraEnabled",
            "_CloudBase", "_CloudThickness", "_CloudTime",
            "_StormSceneBounce"
        };

        private static readonly string[] SyncedVectorProps =
        {
            "_SunDirection", "_MoonDirection", "_MoonSunDirection", "_Wind",
            "_AtmosphereParams", "_NnkCbGeo", "_NnkCbOffset", "_StormLightning",
            "_WeatherHeightFog", "_WeatherSpecialAtmos", "_WeatherCycleParams"
        };

        private static readonly string[] SyncedColorProps =
        {
            "_SunColor", "_GroundColor", "_MoonColor", "_StormLightningColor", "_WeatherFogTint"
        };

        private static readonly string[] SyncedPersistentTexProps =
        {
            "_AtmosphereTransmittanceLUT", "_AtmosphereMultipleScatteringLUT", "_MoonAlbedoTex"
        };

        private static readonly string[] RuntimeLutProps =
        {
            "_SkyViewLUT", "_MoonSkyViewLUT", "_SpectralTransmittanceLUT", "_SpectralMultiScatteringLUT"
        };

        private static MeshRenderer cachedRenderer;
        private static int cachedSceneHandle = -1;
        private static bool cacheSearched;
        private static Material previewWeatherMaterial;
        private static GameObject previewTemporaryVolume;
        private static Material lastSyncedSkybox;
        private static int lastSyncedCrc;
        private static bool isQuitting;

        static CloudSkyWeatherVolumeSync()
        {
            Camera.onPreCull -= OnCameraPreCull;
            Camera.onPreCull += OnCameraPreCull;
            EditorApplication.hierarchyChanged -= InvalidateCache;
            EditorApplication.hierarchyChanged += InvalidateCache;
            EditorSceneManager.activeSceneChangedInEditMode -= OnSceneChanged;
            EditorSceneManager.activeSceneChangedInEditMode += OnSceneChanged;
            EditorApplication.quitting -= OnEditorQuitting;
            EditorApplication.quitting += OnEditorQuitting;
        }

        private static void OnEditorQuitting()
        {
            isQuitting = true;
            ReleasePreviewMaterial();
        }

        private static void OnSceneChanged(Scene prev, Scene next) => InvalidateCache();

        private static void InvalidateCache()
        {
            cachedRenderer = null;
            cachedSceneHandle = -1;
            cacheSearched = false;
            lastSyncedSkybox = null;
            lastSyncedCrc = 0;
        }

        internal static bool HasActiveAtmosphericVolume(Material skybox)
        {
            if (!CloudSkyDepthVolumeSync.IsRealtimeCloudSky(skybox))
                return false;
            if (skybox.HasProperty("_StormLightning"))
            {
                Vector4 st = skybox.GetVector("_StormLightning");
                float bounce = skybox.HasProperty("_StormSceneBounce") ? skybox.GetFloat("_StormSceneBounce") : 1f;
                if (st.x > 0.001f && bounce > 0.001f)
                    return true;
            }
            if (skybox.HasProperty("_WeatherHeightFog") && skybox.GetVector("_WeatherHeightFog").x > 0.001f)
                return true;
            if (skybox.HasProperty("_WeatherSpecialAtmos") && skybox.GetVector("_WeatherSpecialAtmos").y > 0.002f)
                return true;
            if (skybox.HasProperty("_AtmosphereParams") && skybox.GetVector("_AtmosphereParams").w > 0.005f)
                return true;
            return false;
        }

        internal static bool HasWeatherVolumeInActiveScene()
        {
            if (!CloudSkyDepthVolumeSync.IsSceneReady())
                return false;
            MeshRenderer r = FindVolumeRenderer();
            return r != null && r.gameObject != previewTemporaryVolume;
        }

        [MenuItem("Tools/CloudSky/Install Scene Fog & Lightning Volume (0-Script)", priority = 6)]
        private static void MenuInstallWeatherVolume()
        {
            var r = EnsureWeatherVolumeInScene(RenderSettings.skybox, markDirty: true, recordUndo: true);
            if (r != null)
            {
                Selection.activeGameObject = r.gameObject;
                SceneView.RepaintAll();
                Debug.Log(CloudSkyLoc.Tr(
                    $"CloudSky: 已装配 \"{VolumeObjectName}\"（指数体积高度雾 · 山谷翻涌云海雾 · 屏幕空间落雷照地 · 零运行时脚本）。",
                    $"CloudSky: \"{VolumeObjectName}\" をシーンへ配置しました（高度フォグ・落雷照り返し・0スクリプト）。",
                    $"CloudSky: Installed \"{VolumeObjectName}\" (3D Height Fog, Valley Fog & Storm Lightning Bounce, 0 runtime scripts)."));
            }
        }

        internal static void EnsureAutoInstalledForInteractiveScene(Material skybox)
        {
            if (!CloudSkyDepthVolumeSync.IsSceneReady() || Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!HasActiveAtmosphericVolume(skybox))
                return;
            if (FindVolumeRenderer() != null)
                return;
            if (!EditorUtility.IsPersistent(skybox))
                CreateOrConfigurePreviewTemporaryVolume(skybox);
        }

        private static MeshRenderer CreateOrConfigurePreviewTemporaryVolume(Material skybox)
        {
            Shader weatherShader = Shader.Find(WeatherShaderName);
            if (weatherShader == null)
                return null;
            if (previewTemporaryVolume == null)
            {
                previewTemporaryVolume = new GameObject(VolumeObjectName)
                {
                    hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
                };
                MeshFilter mf = previewTemporaryVolume.AddComponent<MeshFilter>();
                mf.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                previewTemporaryVolume.AddComponent<MeshRenderer>();
            }
            MeshRenderer renderer = previewTemporaryVolume.GetComponent<MeshRenderer>();
            ConfigureVolumeRenderer(previewTemporaryVolume, renderer);
            cachedRenderer = renderer;
            cachedSceneHandle = SceneManager.GetActiveScene().handle;
            cacheSearched = true;
            SyncSceneWeatherVolume(skybox, allowDiskWrite: false);
            return renderer;
        }

        private static void ConfigureVolumeRenderer(GameObject obj, MeshRenderer renderer)
        {
            float s = CloudSkyDepthVolumeSync.SafeVolumeBoundsScale;
            obj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            obj.transform.localScale = new Vector3(s, s, s);
            SceneVisibilityManager.instance?.DisablePicking(obj, true);

            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = false;
        }

        internal static MeshRenderer EnsureWeatherVolumeInScene(Material skybox, bool markDirty = true, bool recordUndo = false)
        {
            if (!CloudSkyDepthVolumeSync.IsSceneReady())
                return null;

            Shader weatherShader = Shader.Find(WeatherShaderName);
            if (weatherShader == null)
                throw new InvalidOperationException(CloudSkyLoc.Tr(
                    "找不到大气体积着色器: " + WeatherShaderName,
                    "大気ボリュームシェーダーが見つかりません: " + WeatherShaderName,
                    "Missing weather volume shader: " + WeatherShaderName));

            if (previewTemporaryVolume != null)
            {
                Object.DestroyImmediate(previewTemporaryVolume);
                previewTemporaryVolume = null;
                InvalidateCache();
            }

            Material persistentMat = EnsurePersistentWeatherMaterial(weatherShader, skybox);
            MeshRenderer renderer = FindVolumeRenderer();
            bool created = false;
            if (renderer == null)
            {
                GameObject go = GameObject.Find(VolumeObjectName);
                if (go == null)
                {
                    go = new GameObject(VolumeObjectName);
                    if (recordUndo)
                        Undo.RegisterCreatedObjectUndo(go, "Create CloudSky Weather Volume");
                    created = true;
                }

                Collider col = go.GetComponent<Collider>();
                if (col != null)
                    Object.DestroyImmediate(col);

                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf == null)
                    mf = go.AddComponent<MeshFilter>();
                if (mf.sharedMesh == null)
                    mf.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

                renderer = go.GetComponent<MeshRenderer>();
                if (renderer == null)
                    renderer = go.AddComponent<MeshRenderer>();
            }

            GameObject obj = renderer.gameObject;
            obj.hideFlags = HideFlags.None;
            ConfigureVolumeRenderer(obj, renderer);

            bool activeVol = HasActiveAtmosphericVolume(skybox);
            if (CloudSkyDepthVolumeSync.IsRealtimeCloudSky(skybox) && EditorUtility.IsPersistent(skybox))
            {
                CopySkyStateToWeather(skybox, persistentMat, persistentOnlyLuts: true);
                EditorUtility.SetDirty(persistentMat);
            }
            renderer.sharedMaterial = persistentMat;
            renderer.enabled = activeVol;

            cachedRenderer = renderer;
            cachedSceneHandle = SceneManager.GetActiveScene().handle;
            cacheSearched = true;
            lastSyncedSkybox = skybox;
            lastSyncedCrc = skybox != null ? skybox.ComputeCRC() : 0;

            if (CloudSkyDepthVolumeSync.IsRealtimeCloudSky(skybox) && !EditorUtility.IsPersistent(skybox))
                SyncSceneWeatherVolume(skybox, allowDiskWrite: false);

            if (markDirty && (created || SceneManager.GetActiveScene().IsValid()))
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            return renderer;
        }

        internal static void SyncSceneWeatherVolume(Material skybox, bool allowDiskWrite = true)
        {
            if (!CloudSkyDepthVolumeSync.IsSceneReady())
                return;

            bool activeVol = HasActiveAtmosphericVolume(skybox);
            MeshRenderer renderer = FindVolumeRenderer();
            if (renderer == null)
            {
                if (!activeVol || !allowDiskWrite)
                    return;
                renderer = EnsureWeatherVolumeInScene(skybox, markDirty: false);
                if (renderer == null)
                    return;
            }

            if (!activeVol)
            {
                renderer.enabled = false;
                lastSyncedSkybox = skybox;
                lastSyncedCrc = skybox != null ? skybox.ComputeCRC() : 0;
                return;
            }

            Shader weatherShader = Shader.Find(WeatherShaderName);
            if (weatherShader == null)
                return;

            renderer.enabled = true;
            if (EditorUtility.IsPersistent(skybox))
            {
                string companionPath = ResolveCompanionMaterialPath(skybox);
                Material persistentMat = AssetDatabase.LoadAssetAtPath<Material>(companionPath);
                if (persistentMat == null && allowDiskWrite)
                    persistentMat = EnsurePersistentWeatherMaterial(weatherShader, skybox);
                if (persistentMat != null)
                {
                    if (allowDiskWrite)
                    {
                        CopySkyStateToWeather(skybox, persistentMat, persistentOnlyLuts: true);
                        EditorUtility.SetDirty(persistentMat);
                    }
                    if (renderer.sharedMaterial != persistentMat)
                        renderer.sharedMaterial = persistentMat;
                }
            }
            else
            {
                if (previewWeatherMaterial == null || previewWeatherMaterial.shader != weatherShader)
                {
                    if (previewWeatherMaterial != null)
                        Object.DestroyImmediate(previewWeatherMaterial);
                    previewWeatherMaterial = new Material(weatherShader)
                    {
                        name = "CloudSky Atmospheric Volume Preview",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
                CopySkyStateToWeather(skybox, previewWeatherMaterial, persistentOnlyLuts: false);
                if (renderer.sharedMaterial != previewWeatherMaterial)
                    renderer.sharedMaterial = previewWeatherMaterial;
            }

            lastSyncedSkybox = skybox;
            lastSyncedCrc = skybox.ComputeCRC();
        }

        internal static void ReleasePreviewMaterial()
        {
            if (previewWeatherMaterial != null)
            {
                Object.DestroyImmediate(previewWeatherMaterial);
                previewWeatherMaterial = null;
            }
            if (previewTemporaryVolume != null)
            {
                Object.DestroyImmediate(previewTemporaryVolume);
                previewTemporaryVolume = null;
                InvalidateCache();
            }
        }

        internal static string ResolveCompanionMaterialPath(Material skybox)
        {
            if (skybox != null && EditorUtility.IsPersistent(skybox))
            {
                string skyPath = AssetDatabase.GetAssetPath(skybox);
                if (!string.IsNullOrEmpty(skyPath) && skyPath != CloudSkyBuilder.DemoRealtimeSkyPath)
                {
                    string dir = System.IO.Path.GetDirectoryName(skyPath)?.Replace('\\', '/') ?? CloudSkyBuilder.UserPublishRoot;
                    string stem = System.IO.Path.GetFileNameWithoutExtension(skyPath);
                    if (stem.EndsWith("_Sky", StringComparison.OrdinalIgnoreCase))
                        stem = stem.Substring(0, stem.Length - 4);
                    return dir + "/" + stem + "_WeatherVolume.mat";
                }
            }
            Scene active = SceneManager.GetActiveScene();
            if (active.path != CloudSkyBuilder.DemoScene && !Application.isBatchMode)
            {
                string sceneSky = CloudSkyBuilder.GetScenePublishMaterialPath(active);
                string dir = System.IO.Path.GetDirectoryName(sceneSky)?.Replace('\\', '/') ?? CloudSkyBuilder.UserPublishRoot;
                string stem = System.IO.Path.GetFileNameWithoutExtension(sceneSky);
                if (stem.EndsWith("_Sky", StringComparison.OrdinalIgnoreCase))
                    stem = stem.Substring(0, stem.Length - 4);
                return dir + "/" + stem + "_WeatherVolume.mat";
            }
            return DefaultMaterialPath;
        }

        private static Material EnsurePersistentWeatherMaterial(Shader weatherShader, Material skybox)
        {
            string targetPath = ResolveCompanionMaterialPath(skybox);
            string dir = System.IO.Path.GetDirectoryName(targetPath)?.Replace('\\', '/') ?? CloudSkyContinuousBanks.Folder;
            CloudSkyBuilder.EnsureFolder(dir);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
            if (mat == null)
            {
                mat = new Material(weatherShader) { name = System.IO.Path.GetFileNameWithoutExtension(targetPath) };
                AssetDatabase.CreateAsset(mat, targetPath);
            }
            else if (mat.shader != weatherShader)
            {
                mat.shader = weatherShader;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static void CopySkyStateToWeather(Material src, Material dst, bool persistentOnlyLuts)
        {
            foreach (string prop in SyncedFloatProps)
                if (src.HasProperty(prop) && dst.HasProperty(prop))
                    dst.SetFloat(prop, src.GetFloat(prop));

            foreach (string prop in SyncedVectorProps)
                if (src.HasProperty(prop) && dst.HasProperty(prop))
                    dst.SetVector(prop, src.GetVector(prop));

            foreach (string prop in SyncedColorProps)
                if (src.HasProperty(prop) && dst.HasProperty(prop))
                    dst.SetColor(prop, src.GetColor(prop));

            foreach (string prop in SyncedPersistentTexProps)
                if (src.HasProperty(prop) && dst.HasProperty(prop))
                    dst.SetTexture(prop, src.GetTexture(prop));

            foreach (string prop in RuntimeLutProps)
            {
                if (!src.HasProperty(prop) || !dst.HasProperty(prop))
                    continue;
                Texture tex = src.GetTexture(prop);
                if (!persistentOnlyLuts || (tex != null && EditorUtility.IsPersistent(tex)))
                    dst.SetTexture(prop, tex);
            }

            bool tonemap = src.IsKeywordEnabled("_CLOUDSKY_TONEMAP");
            if (tonemap) dst.EnableKeyword("_CLOUDSKY_TONEMAP");
            else dst.DisableKeyword("_CLOUDSKY_TONEMAP");
        }

        private static void OnCameraPreCull(Camera cam)
        {
            if (isQuitting || cam == null || !CloudSkyDepthVolumeSync.IsSceneReady())
                return;
            if (cam.cameraType != CameraType.SceneView && cam.cameraType != CameraType.Game)
                return;

            if (cam.cameraType == CameraType.SceneView)
                cam.depthTextureMode |= DepthTextureMode.Depth;

            Material sky = RenderSettings.skybox;
            MeshRenderer r = FindVolumeRenderer();
            if (!HasActiveAtmosphericVolume(sky))
            {
                if (r != null && r.enabled) r.enabled = false;
                return;
            }
            if (r == null)
                return;

            int crc = sky.ComputeCRC();
            if (sky != lastSyncedSkybox || crc != lastSyncedCrc || !r.enabled)
                SyncSceneWeatherVolume(sky, allowDiskWrite: false);
        }

        private static MeshRenderer FindVolumeRenderer()
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded)
                return null;
            if (cachedRenderer != null && cachedRenderer.gameObject.scene == active)
                return cachedRenderer;
            if (cacheSearched && cachedSceneHandle == active.handle)
                return null;

            cachedSceneHandle = active.handle;
            cacheSearched = true;
            cachedRenderer = null;

            foreach (GameObject root in active.GetRootGameObjects())
            {
                MeshRenderer found = FindByNameRecursive(root.transform);
                if (found != null)
                {
                    cachedRenderer = found;
                    return found;
                }
            }
            return null;
        }

        private static MeshRenderer FindByNameRecursive(Transform t)
        {
            if (t.name == VolumeObjectName)
            {
                var mr = t.GetComponent<MeshRenderer>();
                if (mr != null) return mr;
            }
            for (int i = 0; i < t.childCount; i++)
            {
                MeshRenderer sub = FindByNameRecursive(t.GetChild(i));
                if (sub != null) return sub;
            }
            return null;
        }
    }
}
