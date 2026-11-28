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
    /// Automatically maintains the zero-script "CloudSky Depth Volume" object in scenes that use it,
    /// keeping RenderSettings.skybox and the Transparent-100 scene depth-composite volume synchronized
    /// so terrain and foreground objects occlude/are-occluded by clouds in true 3D depth order
    /// across both Unity Editor and VRChat runtime without any runtime C# scripts.
    /// </summary>
    [InitializeOnLoad]
    internal static class CloudSkyDepthVolumeSync
    {
        internal const string VolumeObjectName = "CloudSky Depth Volume";
        internal const string CompositeShaderName = "CloudSky/BIRP/Scene Cloud Depth Composite";
        internal const string SkyShaderName = "CloudSky/BIRP/Physical Sky and Volumetric Clouds";
        internal const string DefaultMaterialPath = "Assets/CloudSky/Profiles/NNKCloud/NNKCloud_DepthComposite.mat";
        internal const float SafeVolumeBoundsScale = 20000f;

        private static MeshRenderer cachedRenderer;
        private static int cachedSceneHandle = -1;
        private static bool cacheSearched;
        private static Material previewCompositeMaterial;
        private static GameObject previewTemporaryVolume;
        private static Material lastSyncedSkybox;
        private static int lastSyncedCrc;
        private static bool isQuitting;

        private static readonly string[] RuntimeOnlyLutSlots =
        {
            "_SkyViewLUT",
            "_MoonSkyViewLUT",
            "_SpectralTransmittanceLUT",
            "_SpectralMultiScatteringLUT",
            "_NightCloudLightLUT"
        };

        static CloudSkyDepthVolumeSync()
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

        internal static bool IsSceneReady()
        {
            if (isQuitting)
                return false;
            Scene active = SceneManager.GetActiveScene();
            return active.IsValid() && active.isLoaded;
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

        internal static bool IsRealtimeCloudSky(Material skybox)
        {
            return skybox != null && skybox.shader != null && skybox.shader.name == SkyShaderName;
        }

        [MenuItem("Tools/CloudSky/Install Scene Depth Occluder (0-Script)", priority = 5)]
        private static void MenuInstallDepthVolume()
        {
            var r = EnsureDepthVolumeInScene(RenderSettings.skybox, markDirty: true, recordUndo: true);
            if (r != null)
            {
                Selection.activeGameObject = r.gameObject;
                SceneView.RepaintAll();
                Debug.Log(CloudSkyLoc.Tr(
                    $"CloudSky: 已装配 \"{VolumeObjectName}\"，高空云层与地面/物体的 3D 遮挡关系已同步（零运行时脚本，VRChat 原生生效）。",
                    $"CloudSky: \"{VolumeObjectName}\" をシーンへ配置しました（0スクリプト・VRChat対応）。",
                    $"CloudSky: Installed \"{VolumeObjectName}\" for 3D scene-cloud depth occlusion (0 runtime scripts, VRChat ready)."));
            }
        }

        internal static bool HasDepthVolumeInActiveScene()
        {
            if (!IsSceneReady())
                return false;
            MeshRenderer r = FindVolumeRenderer();
            return r != null && r.gameObject != previewTemporaryVolume;
        }

        internal static void EnsureAutoInstalledForInteractiveScene(Material skybox)
        {
            if (!IsSceneReady() || Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!IsRealtimeCloudSky(skybox))
                return;

            MeshRenderer existing = FindVolumeRenderer();
            if (existing != null)
                return;

            // Create a non-saved temporary preview volume during Studio live preview so closing Studio
            // without clicking Publish leaves ZERO residue or dirty modifications in the user's scene!
            if (!EditorUtility.IsPersistent(skybox))
            {
                CreateOrConfigurePreviewTemporaryVolume(skybox);
            }
        }

        private static MeshRenderer CreateOrConfigurePreviewTemporaryVolume(Material skybox)
        {
            Shader compositeShader = Shader.Find(CompositeShaderName);
            if (compositeShader == null)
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
            SyncSceneDepthVolume(skybox);
            return renderer;
        }

        private static void ConfigureVolumeRenderer(GameObject obj, MeshRenderer renderer)
        {
            obj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            obj.transform.localScale = new Vector3(SafeVolumeBoundsScale, SafeVolumeBoundsScale, SafeVolumeBoundsScale);
            SceneVisibilityManager.instance?.DisablePicking(obj, true);

            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = false;
        }

        internal static MeshRenderer EnsureDepthVolumeInScene(Material skybox, bool markDirty = true, bool recordUndo = false)
        {
            if (!IsSceneReady())
                return null;

            Shader compositeShader = Shader.Find(CompositeShaderName);
            if (compositeShader == null)
                throw new InvalidOperationException(CloudSkyLoc.Tr(
                    "找不到深度合成着色器: " + CompositeShaderName,
                    "深度合成シェーダーが見つかりません: " + CompositeShaderName,
                    "Missing depth composite shader: " + CompositeShaderName));

            if (previewTemporaryVolume != null)
            {
                Object.DestroyImmediate(previewTemporaryVolume);
                previewTemporaryVolume = null;
                InvalidateCache();
            }

            Material persistentMat = EnsurePersistentCompositeMaterial(compositeShader, skybox);
            MeshRenderer renderer = FindVolumeRenderer();
            bool created = false;
            if (renderer == null)
            {
                GameObject go = GameObject.Find(VolumeObjectName);
                if (go == null)
                {
                    go = new GameObject(VolumeObjectName);
                    if (recordUndo)
                        Undo.RegisterCreatedObjectUndo(go, "Create CloudSky Depth Volume");
                    created = true;
                }

                // Strip any Collider so the camera-centered composite shell never blocks raycasts or physics.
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

            if (IsRealtimeCloudSky(skybox) && EditorUtility.IsPersistent(skybox))
            {
                CopyPersistentSafeState(skybox, persistentMat);
                EditorUtility.SetDirty(persistentMat);
            }
            renderer.sharedMaterial = persistentMat;
            renderer.enabled = IsRealtimeCloudSky(skybox);

            cachedRenderer = renderer;
            cachedSceneHandle = SceneManager.GetActiveScene().handle;
            cacheSearched = true;
            lastSyncedSkybox = skybox;
            lastSyncedCrc = skybox != null ? skybox.ComputeCRC() : 0;

            if (IsRealtimeCloudSky(skybox) && !EditorUtility.IsPersistent(skybox))
                SyncSceneDepthVolume(skybox);

            if (markDirty && (created || SceneManager.GetActiveScene().IsValid()))
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            return renderer;
        }

        internal static void SyncSceneDepthVolume(Material skybox, bool allowDiskWrite = true)
        {
            if (!IsSceneReady())
                return;

            MeshRenderer renderer = FindVolumeRenderer();
            if (renderer == null)
                return;

            if (!IsRealtimeCloudSky(skybox))
            {
                renderer.enabled = false;
                lastSyncedSkybox = skybox;
                lastSyncedCrc = skybox != null ? skybox.ComputeCRC() : 0;
                return;
            }

            Shader compositeShader = Shader.Find(CompositeShaderName);
            if (compositeShader == null)
                return;

            renderer.enabled = true;
            if (EditorUtility.IsPersistent(skybox))
            {
                string companionPath = ResolveCompanionMaterialPath(skybox);
                Material persistentMat = AssetDatabase.LoadAssetAtPath<Material>(companionPath);
                if (persistentMat == null && allowDiskWrite)
                    persistentMat = EnsurePersistentCompositeMaterial(compositeShader, skybox);
                if (persistentMat != null)
                {
                    if (allowDiskWrite)
                    {
                        CopyPersistentSafeState(skybox, persistentMat);
                        EditorUtility.SetDirty(persistentMat);
                    }
                    if (renderer.sharedMaterial != persistentMat)
                        renderer.sharedMaterial = persistentMat;
                }
            }
            else
            {
                if (previewCompositeMaterial == null || previewCompositeMaterial.shader != compositeShader)
                {
                    if (previewCompositeMaterial != null)
                        Object.DestroyImmediate(previewCompositeMaterial);
                    previewCompositeMaterial = new Material(compositeShader)
                    {
                        name = "CloudSky Depth Composite Preview",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
                CopySkyStateToComposite(skybox, previewCompositeMaterial);
                if (renderer.sharedMaterial != previewCompositeMaterial)
                    renderer.sharedMaterial = previewCompositeMaterial;
            }
            lastSyncedSkybox = skybox;
            lastSyncedCrc = skybox.ComputeCRC();
        }

        internal static void ReleasePreviewMaterial()
        {
            if (previewCompositeMaterial != null)
            {
                Object.DestroyImmediate(previewCompositeMaterial);
                previewCompositeMaterial = null;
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
                    return dir + "/" + stem + "_DepthComposite.mat";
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
                return dir + "/" + stem + "_DepthComposite.mat";
            }
            return DefaultMaterialPath;
        }

        private static Material EnsurePersistentCompositeMaterial(Shader compositeShader, Material skybox)
        {
            string targetPath = ResolveCompanionMaterialPath(skybox);
            string dir = System.IO.Path.GetDirectoryName(targetPath)?.Replace('\\', '/') ?? CloudSkyContinuousBanks.Folder;
            CloudSkyBuilder.EnsureFolder(dir);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
            if (mat == null)
            {
                mat = new Material(compositeShader) { name = System.IO.Path.GetFileNameWithoutExtension(targetPath) };
                AssetDatabase.CreateAsset(mat, targetPath);
            }
            else if (mat.shader != compositeShader)
            {
                mat.shader = compositeShader;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static void CopyPersistentSafeState(Material sourceSky, Material targetComposite)
        {
            Texture[] prevPersistentLuts = new Texture[RuntimeOnlyLutSlots.Length];
            for (int i = 0; i < RuntimeOnlyLutSlots.Length; i++)
            {
                string slot = RuntimeOnlyLutSlots[i];
                if (targetComposite.HasProperty(slot))
                {
                    Texture t = targetComposite.GetTexture(slot);
                    if (t != null && EditorUtility.IsPersistent(t))
                        prevPersistentLuts[i] = t;
                }
            }
            Shader compShader = targetComposite.shader;
            targetComposite.CopyPropertiesFromMaterial(sourceSky);
            if (compShader != null)
                targetComposite.shader = compShader;
            targetComposite.shaderKeywords = sourceSky.shaderKeywords ?? Array.Empty<string>();
            for (int i = 0; i < RuntimeOnlyLutSlots.Length; i++)
            {
                string slot = RuntimeOnlyLutSlots[i];
                if (!targetComposite.HasProperty(slot))
                    continue;
                Texture tex = targetComposite.GetTexture(slot);
                if (tex != null && !EditorUtility.IsPersistent(tex))
                    targetComposite.SetTexture(slot, prevPersistentLuts[i]);
            }
            targetComposite.SetFloat("_VRChatMirrorMode", 0f);
        }

        private static void CopySkyStateToComposite(Material sourceSky, Material targetComposite)
        {
            Shader compShader = targetComposite.shader;
            targetComposite.CopyPropertiesFromMaterial(sourceSky);
            if (compShader != null)
                targetComposite.shader = compShader;
            targetComposite.shaderKeywords = sourceSky.shaderKeywords ?? Array.Empty<string>();
        }

        private static MeshRenderer FindVolumeRenderer()
        {
            if (!IsSceneReady())
                return null;
            Scene active = SceneManager.GetActiveScene();

            if (cacheSearched && cachedSceneHandle == active.handle)
            {
                if (cachedRenderer != null && cachedRenderer.gameObject.scene == active)
                    return cachedRenderer;
                if (cachedRenderer == null)
                    return null;
            }

            cachedSceneHandle = active.handle;
            cacheSearched = true;
            cachedRenderer = null;

            GameObject[] roots = active.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == VolumeObjectName)
                {
                    cachedRenderer = roots[i].GetComponent<MeshRenderer>();
                    break;
                }
            }
            return cachedRenderer;
        }

        private static void OnCameraPreCull(Camera camera)
        {
            if (camera == null || !IsSceneReady())
                return;
            if (camera.cameraType != CameraType.SceneView && camera.cameraType != CameraType.Game)
                return;

            MeshRenderer volume = FindVolumeRenderer();
            if (volume == null)
                return;

            Material sky = RenderSettings.skybox;
            int crc = sky != null ? sky.ComputeCRC() : 0;
            if (sky != lastSyncedSkybox || crc != lastSyncedCrc)
                SyncSceneDepthVolume(sky, allowDiskWrite: false);

            if (volume.enabled && (camera.depthTextureMode & DepthTextureMode.Depth) == 0)
                camera.depthTextureMode |= DepthTextureMode.Depth;
        }
    }
}
