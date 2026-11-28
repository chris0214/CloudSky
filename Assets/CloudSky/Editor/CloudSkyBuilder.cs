using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CloudSky.Editor
{
    public static class CloudSkyBuilder
    {
        public const string Root = "Assets/CloudSky";
        public const string Generated = Root + "/Generated";
        public const string Presets = Root + "/Presets";
        public const string DemoScene = Root + "/Scenes/CloudSky Demo.unity";
        public const string DemoRealtimeSkyPath = Root + "/Profiles/NNKCloud/NNKCloud_VRChatRealtimeSky.mat";
        public const string UserPublishRoot = "Assets/CloudSkyPublished";
        public const string ShaderName = "CloudSky/BIRP/Physical Sky and Volumetric Clouds";
        internal const int AtmosphereRevision = 5;

        public static bool IsAuthoringRepository()
        {
            return File.Exists(Root + "/Editor/CloudSkyHandoffEntry.cs");
        }

        public static string GetScenePublishMaterialPath(Scene scene = default)
        {
            if (!scene.IsValid())
                scene = SceneManager.GetActiveScene();
            if (scene.path == DemoScene && IsAuthoringRepository())
                return DemoRealtimeSkyPath;
            string rawName = !string.IsNullOrWhiteSpace(scene.name) ? scene.name : "UntitledScene";
            string safeScene = SanitizeName(rawName.Trim());
            if (string.IsNullOrEmpty(safeScene))
                safeScene = "UntitledScene";
            return $"{UserPublishRoot}/{safeScene}/{safeScene}_Sky.mat";
        }

#if CLOUDSKY_DEV_TOOLS
        [MenuItem("Tools/CloudSky/Build Textures and Presets", priority = 0)]
#endif
        public static void BuildAssets()
        {
            EnsureFolder(Generated);
            EnsureFolder(Presets);
            CloudNoiseTextures noise = CloudNoiseBaker.Bake();
            noise.Shape = SaveAsset(noise.Shape, Generated + "/CloudShape.asset");
            noise.Detail = SaveAsset(noise.Detail, Generated + "/CloudDetail.asset");
            noise.Weather = SaveAsset(noise.Weather, Generated + "/Weather.asset");
            noise.Profile = SaveAsset(noise.Profile, Generated + "/CloudProfile.asset");
            AtmosphereLuts luts = AtmosphereBaker.Bake();
            luts.Transmittance = SaveAsset(luts.Transmittance, Generated + "/AtmosphereTransmittance.asset");
            luts.MultipleScattering = SaveAsset(luts.MultipleScattering, Generated + "/AtmosphereMultipleScattering.asset");
            BuildPreset("Day", new Vector3(0.45f, 0.65f, 0.61f).normalized, noise, luts, false);
            BuildPreset("Sunset", new Vector3(0.95f, 0.045f, 0.28f).normalized, noise, luts, true);
            AssetDatabase.SaveAssets();
            Debug.Log("CloudSky: textures and Day/Sunset materials are ready.");
        }

        private static void BuildPreset(string name, Vector3 sunDirection, CloudNoiseTextures noise,
            AtmosphereLuts luts, bool sunset)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
                throw new InvalidOperationException("CloudSky shader was not imported.");
            string path = Presets + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_ShapeTex", noise.Shape);
            material.SetTexture("_DetailTex", noise.Detail);
            material.SetTexture("_WeatherTex", noise.Weather);
            material.SetTexture("_CloudProfileTex", noise.Profile);
            material.SetFloat("_ShapeResolution", noise.Shape.width);
            material.SetFloat("_DetailResolution", noise.Detail.width);
            material.SetTexture("_AtmosphereTransmittanceLUT", luts.Transmittance);
            material.SetTexture("_AtmosphereMultipleScatteringLUT", luts.MultipleScattering);
            material.SetVector("_SunDirection", sunDirection);
            material.SetColor("_SunColor", new Color(1f, 0.98f, 0.95f));
            material.SetFloat("_SunIntensity", 8.4f);
            material.SetFloat("_Exposure", sunset ? 0.85f : 0.73f);
            material.SetFloat("_CloudBase", 1650f);
            material.SetFloat("_CloudThickness", sunset ? 1700f : 1400f);
            material.SetFloat("_Coverage", sunset ? 0.52f : 0.46f);
            material.SetFloat("_Density", 1.9f);
            material.SetFloat("_CloudType", 0.82f);
            material.SetFloat("_CloudShape", (float)CloudSkyCloudShape.DefaultCloudField);
            material.SetFloat("_ShapeErosion", 0.42f);
            material.SetFloat("_HeightShear", 0.08f);
            material.SetFloat("_PowderStrength", 0.35f);
            material.SetFloat("_BaseScale", 7000f);
            material.SetFloat("_DetailScale", 850f);
            material.SetFloat("_DetailStrength", 0.36f);
            material.SetFloat("_WeatherWorldSize", 42000f);
            material.SetFloat("_CloudDevelopment", 0.78f);
            material.SetFloat("_BottomFlattening", 0.72f);
            material.SetFloat("_BaseSoftness", 0.065f);
            material.SetFloat("_TopSoftness", 0.22f);
            material.SetFloat("_VerticalStretch", 0.9f);
            material.SetFloat("_BillowStrength", 0.52f);
            material.SetFloat("_BillowScale", 2400f);
            material.SetFloat("_CloudEdgeWidth", 0.11f);
            material.SetFloat("_WispyStrength", 0.14f);
            material.SetFloat("_Turbulence", 0.2f);
            material.SetFloat("_WeatherVariation", 0.55f);
            material.SetFloat("_LayerConnectivity", 0.82f);
            material.SetFloat("_LayerUndulation", 0.48f);
            material.SetFloat("_CloudBaseVariation", 0.2f);
            material.SetFloat("_CloudDetailCarving", 0.25f);
            material.SetFloat("_CloudDetailWarp", 0.2f);
            material.SetFloat("_CloudMediumRecess", 0.18f);
            material.SetFloat("_Extinction", 0.002f);
            material.SetFloat("_ViewSteps", 128f);
            material.SetFloat("_LightSteps", 8f);
            material.SetFloat("_MirrorQuality", 0.45f);
            material.SetFloat("_MaxCloudDistance", 70000f);
            material.SetFloat("_MultipleScattering", 0.45f);
            material.SetFloat("_DiffuseIntensity", sunset ? 0.80f : 0.60f);
            material.SetFloat("_AmbientIntensity", 0.40f);
            material.SetFloat("_ForwardScattering", 0.60f);
            material.SetFloat("_BackwardScattering", 0.20f);
            material.SetFloat("_AerialPerspective", 1f);
            material.SetFloat("_AtmosphereAltitude", 200f);
            material.SetFloat("_CloudTime", -1f);
            material.SetVector("_Wind", new Vector4(0.8f, 0.6f, 12f, 1f));
            material.SetColor("_CloudTint", new Color(0.98f, 0.99f, 1f));
            material.SetColor("_GroundColor", new Color(0.12f, 0.14f, 0.16f));
            material.SetFloat("_HighCloudCoverage", sunset ? 0.50f : 0.46f);
            material.SetFloat("_HighCloudAltitude", 7600f);
            material.SetFloat("_HighCloudOpacity", sunset ? 0.18f : 0.16f);
            material.SetFloat("_HighCloudShape", (float)CloudSkyHighCloudShape.Cirrus);
            material.SetFloat("_HighCloudScale", 24000f);
            material.SetFloat("_HighCloudDetail", 0.42f);
            material.SetFloat("_HighCloudThickness", 900f);
            material.SetFloat("_HighCloudFibers", 0.45f);
            material.SetFloat("_HighCloudCurl", 0.3f);
            material.SetFloat("_HighCloudWindShear", 0.22f);
            material.SetFloat("_HighCloudLayers", 20f);
            material.SetFloat("_HighCloudFiberElongation", 0.58f);
            material.SetFloat("_HighCloudSoftness", 0.22f);
            material.SetFloat("_HighCloudLayerScatter", 0f);
            material.SetFloat("_HighCloudIndependentWind", 1f);
            material.SetFloat("_HighCloudWindDirection", 35f);
            material.SetFloat("_HighCloudWindSpeed", 3f);
            material.SetColor("_HighCloudTint", new Color(0.96f, 0.98f, 1f));
            material.SetFloat("_HighCloudLightResponse", 1f);
            material.SetFloat("_HighCloudHorizonFade", 0.35f);
            material.SetVector("_HighCloudAcParams", new Vector4(1f, 0.5f, 1f, 1f));
            material.SetFloat("_HighCloudAcShadow", 1f);
            SetFeature(material, "_ToneMap", "_CLOUDSKY_TONEMAP", true);
            material.SetFloat("_DiffuseField", 1f);
            material.DisableKeyword("_CLOUDSKY_DIFFUSE");
            material.DisableKeyword("_CLOUDSKY_QUALITY_SCATTERING");
            SetFeature(material, "_HighClouds", "_CLOUDSKY_HIGH", true);
            SetFeature(material, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", false);
            SyncCloudShapeSettings(material);
            BakeSky(material, luts, Generated + "/" + name + "_SkyView.asset");
            EditorUtility.SetDirty(material);
        }

        public static void RebuildSky(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != ShaderName)
                throw new ArgumentException("Select a CloudSky material.");
            SyncCloudShapeSettings(material);
            SyncMoonSettings(material);
            SyncStarSettings(material);
            if (material.GetFloat("_AtmosphereModel") > 0.5f)
            {
                RebuildSpectralSky(material);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssets();
                return;
            }
            EnsureFolder(Generated);
            Texture2D transmittance = material.GetTexture("_AtmosphereTransmittanceLUT") as Texture2D;
            Texture2D multipleScattering = material.GetTexture("_AtmosphereMultipleScatteringLUT") as Texture2D;
            AtmosphereLuts luts;
            if (transmittance == null || multipleScattering == null)
            {
                luts = AtmosphereBaker.Bake();
                luts.Transmittance = SaveAsset(luts.Transmittance, Generated + "/AtmosphereTransmittance.asset");
                luts.MultipleScattering = SaveAsset(luts.MultipleScattering, Generated + "/AtmosphereMultipleScattering.asset");
                material.SetTexture("_AtmosphereTransmittanceLUT", luts.Transmittance);
                material.SetTexture("_AtmosphereMultipleScatteringLUT", luts.MultipleScattering);
            }
            else
            {
                luts = new AtmosphereLuts
                {
                    Transmittance = transmittance,
                    MultipleScattering = multipleScattering
                };
            }
            string materialPath = AssetDatabase.GetAssetPath(material);
            string directory = string.IsNullOrEmpty(materialPath)
                ? Generated : Path.GetDirectoryName(materialPath).Replace('\\', '/');
            string output = directory + "/" + SanitizeName(material.name) + "_SkyView.asset";
            BakeSky(material, luts, output);
            SetFeature(material, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", false);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Bakes a zero-script VRChat-ready realtime volumetric cloud & spectral sky material with persistent
        /// _SpectralTransmittanceLUT (256x128 RGBAHalf), _SpectralMultiScatteringLUT (64x64 RGBAHalf), and _SkyViewLUT
        /// saved as disk Texture2D assets, and synchronizes CloudSky Depth Volume so Editor == VRChat 100%.
        /// </summary>
        public static Material BakeRealtimeVRChatMaterial(
            CloudSkyProfile profile,
            string materialAssetPath = null)
        {
            if (profile == null)
                throw new ArgumentNullException(nameof(profile));
            if (string.IsNullOrEmpty(materialAssetPath))
                materialAssetPath = GetScenePublishMaterialPath();
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
                throw new InvalidOperationException(CloudSkyLoc.Tr(
                    "找不到 CloudSky 主着色器，请确认着色器已完整导入。",
                    "CloudSky シェーダーが見つかりません。インポート状態を確認してください。",
                    "CloudSky shader was not imported."));
            string dir = Path.GetDirectoryName(materialAssetPath).Replace('\\', '/');
            EnsureFolder(dir);

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(materialAssetPath);
            if (mat == null)
            {
                mat = profile.HasMaterialSnapshot
                    ? new Material(profile.MaterialSnapshot) { name = Path.GetFileNameWithoutExtension(materialAssetPath) }
                    : new Material(shader) { name = Path.GetFileNameWithoutExtension(materialAssetPath) };
                mat.shader = shader;
                AssetDatabase.CreateAsset(mat, materialAssetPath);
            }
            else
            {
                if (profile.HasMaterialSnapshot)
                    mat.CopyPropertiesFromMaterial(profile.MaterialSnapshot);
                // Re-assign shader AFTER CopyPropertiesFromMaterial so Unity refreshes any newly added shader properties
                // (such as _SpectralMultiScatteringLUT and _TwilightAutoExposure) from older MaterialSnapshots!
                mat.shader = shader;
            }

            profile.ApplyTo(mat, linearHdr: false);
            if (!profile.ReferenceBackgroundClouds && mat.HasProperty("_ReferenceBackgroundTex"))
                mat.SetTexture("_ReferenceBackgroundTex", null);
            // Enable live _Time.y cloud drift & horizon chromatic star scintillation in VRChat runtime:
            mat.SetFloat("_CloudTime", -1f);
            if (mat.HasProperty("_WeatherCycleParams"))
                mat.SetVector("_WeatherCycleParams", new Vector4(0f, 720f, -1f, 0f));
            RebuildSky(mat);
            if (profile.VrchatDynamicSky)
                SetFeature(mat, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", true);
            CloudSkyDepthVolumeSync.EnsureDepthVolumeInScene(mat, markDirty: false);
            CloudSkyDepthVolumeSync.SyncSceneDepthVolume(mat, allowDiskWrite: true);
            CloudSkyWeatherVolumeSync.EnsureWeatherVolumeInScene(mat, markDirty: false);
            CloudSkyWeatherVolumeSync.SyncSceneWeatherVolume(mat, allowDiskWrite: true);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void RebuildSpectralSky(Material material)
        {
            string materialPath = AssetDatabase.GetAssetPath(material);
            string directory = string.IsNullOrEmpty(materialPath)
                ? Generated : Path.GetDirectoryName(materialPath).Replace('\\', '/');
            if (!directory.StartsWith("Assets/", StringComparison.Ordinal) && directory != "Assets")
                throw new InvalidOperationException("Save the material inside Assets before rebuilding its sky.");
            EnsureFolder(directory);
            string fileStem = string.IsNullOrEmpty(materialPath) ? "" : Path.GetFileNameWithoutExtension(materialPath);
            string name = string.IsNullOrEmpty(fileStem) || string.Equals(fileStem, material.name, StringComparison.OrdinalIgnoreCase)
                ? material.name : fileStem + "_" + material.name;
            string prefix = directory + "/" + SanitizeName(name);
            Material working = null;
            RenderTexture transmittance = null;
            RenderTexture multiScattering = null;
            RenderTexture sky = null;
            RenderTexture moonSky = null;
            Texture2D savedTransmittance = null;
            Texture2D savedMultiScattering = null;
            Texture2D savedSky = null;
            Texture2D savedMoonSky = null;
            try
            {
                working = new Material(material) { hideFlags = HideFlags.HideAndDontSave };
                Vector4 storedSun = working.GetVector("_SunDirection");
                Vector3 sun = new Vector3(storedSun.x, storedSun.y, storedSun.z);
                sun = sun.sqrMagnitude > 0.000001f ? sun.normalized : Vector3.up;
                working.SetVector("_SunDirection", sun);
                transmittance = CloudSkyPreviewRenderer.CreateSpectralTransmittance(working);
                working.SetTexture("_SpectralTransmittanceLUT", transmittance);
                multiScattering = CloudSkyPreviewRenderer.CreateSpectralMultiScattering(working, transmittance);
                if (working.HasProperty("_SpectralMultiScatteringLUT"))
                    working.SetTexture("_SpectralMultiScatteringLUT", multiScattering);
                sky = CloudSkyPreviewRenderer.CreateSkyView(working, 0f, 40);
                savedTransmittance = ReadLinearTexture(transmittance, material.name + " Spectral Transmittance");
                savedMultiScattering = ReadLinearTexture(multiScattering, material.name + " Spectral MultiScattering");
                savedSky = ReadLinearTexture(sky, material.name + " Sky View");
                savedTransmittance = SaveAsset(savedTransmittance, prefix + "_SpectralTransmittance.asset");
                savedMultiScattering = SaveAsset(savedMultiScattering, prefix + "_SpectralMultiScattering.asset");
                savedSky = SaveAsset(savedSky, prefix + "_SkyView.asset");
                material.SetTexture("_SpectralTransmittanceLUT", savedTransmittance);
                if (material.HasProperty("_SpectralMultiScatteringLUT"))
                    material.SetTexture("_SpectralMultiScatteringLUT", savedMultiScattering);
                material.SetTexture("_SkyViewLUT", savedSky);
                if (material.HasProperty("_MoonEnabled") && material.GetFloat("_MoonEnabled") > 0.5f)
                {
                    Vector4 storedMoon = working.GetVector("_MoonDirection");
                    Vector3 moonDir = new Vector3(storedMoon.x, storedMoon.y, storedMoon.z);
                    moonDir = moonDir.sqrMagnitude > 1e-6f ? moonDir.normalized : Vector3.up;
                    moonSky = CloudSkyPreviewRenderer.CreateSkyView(working, 0f, 40, moonDir);
                    savedMoonSky = ReadLinearTexture(moonSky, material.name + " Moon Sky View");
                    savedMoonSky = SaveAsset(savedMoonSky, prefix + "_MoonSkyView.asset");
                    material.SetTexture("_MoonSkyViewLUT", savedMoonSky);
                    material.SetFloat("_MoonSkyViewValid", 1f);
                }
                material.SetVector("_SunDirection", sun);
                RecordSkyInputs(material, sun, Mathf.Clamp(material.GetFloat("_AtmosphereAltitude"), 3f, 99000f));
                SetFeature(material, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", false);
            }
            finally
            {
                if (working != null)
                    Object.DestroyImmediate(working);
                ReleaseTemporaryTexture(transmittance);
                ReleaseTemporaryTexture(multiScattering);
                ReleaseTemporaryTexture(sky);
                ReleaseTemporaryTexture(moonSky);
                if (savedTransmittance != null && !EditorUtility.IsPersistent(savedTransmittance))
                    Object.DestroyImmediate(savedTransmittance);
                if (savedMultiScattering != null && !EditorUtility.IsPersistent(savedMultiScattering))
                    Object.DestroyImmediate(savedMultiScattering);
                if (savedSky != null && !EditorUtility.IsPersistent(savedSky))
                    Object.DestroyImmediate(savedSky);
                if (savedMoonSky != null && !EditorUtility.IsPersistent(savedMoonSky))
                    Object.DestroyImmediate(savedMoonSky);
            }
        }

        private static Texture2D ReadLinearTexture(RenderTexture source, string name)
        {
            RenderTexture previous = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                RenderTexture.active = source;
                texture = new Texture2D(source.width, source.height, TextureFormat.RGBAHalf, false, true)
                {
                    name = name,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 0
                };
                texture.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0, false);
                texture.Apply(false, false);
                return texture;
            }
            catch
            {
                if (texture != null)
                    Object.DestroyImmediate(texture);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private static void ReleaseTemporaryTexture(RenderTexture texture)
        {
            if (texture == null)
                return;
            texture.Release();
            Object.DestroyImmediate(texture);
        }

        private static void RecordSkyInputs(Material material, Vector3 sun, float altitude)
        {
            material.SetFloat("_BakedSunElevation", sun.y);
            material.SetFloat("_BakedAtmosphereAltitude", altitude);
            material.SetColor("_BakedGroundColor", material.GetColor("_GroundColor"));
            material.SetFloat("_BakedAtmosphereModel", material.GetFloat("_AtmosphereModel"));
            material.SetFloat("_BakedAtmosphereRevision", AtmosphereRevision);
            material.SetVector("_BakedAtmosphereDensities", new Vector4(material.GetFloat("_AirDensity"),
                material.GetFloat("_AerosolDensity"), material.GetFloat("_OzoneDensity"), 0f));
            if (material.HasProperty("_BakedAtmosphereOptics") && material.HasProperty("_AtmosphereParams"))
                material.SetVector("_BakedAtmosphereOptics", material.GetVector("_AtmosphereParams"));
        }

        internal static bool IsSkyLookupCurrent(Material material)
        {
            if (material.GetTexture("_SkyViewLUT") == null)
                return false;
            Vector4 direction = material.GetVector("_SunDirection");
            Vector3 sun = new Vector3(direction.x, direction.y, direction.z);
            sun = sun.sqrMagnitude > 0.000001f ? sun.normalized : Vector3.up;
            if (Mathf.Abs(sun.y - material.GetFloat("_BakedSunElevation")) > 0.000001f
                || Mathf.Abs(Mathf.Clamp(material.GetFloat("_AtmosphereAltitude"), 3f, 99000f)
                    - material.GetFloat("_BakedAtmosphereAltitude")) > 0.001f)
                return false;
            Color ground = material.GetColor("_GroundColor");
            Color bakedGround = material.GetColor("_BakedGroundColor");
            if (Mathf.Abs(ground.r - bakedGround.r) + Mathf.Abs(ground.g - bakedGround.g)
                + Mathf.Abs(ground.b - bakedGround.b) > 0.00001f)
                return false;
            float model = material.GetFloat("_AtmosphereModel");
            if (Mathf.Abs(model - material.GetFloat("_BakedAtmosphereModel")) > 0.5f)
                return false;
            if (model > 0.5f)
            {
                if (!IsSpectralTransmittanceCurrent(material))
                    return false;
            }
            return true;
        }

        public static void SyncCloudShapeSettings(Material material)
        {
            if (material == null)
                return;
            CloudSkyCloudBodyMaterial.Sync(material);
            if (material.HasProperty("_HighCloudTexValid"))
            {
                Texture hcTex = material.GetTexture("_HighCloudTex");
                if (hcTex == null)
                    material.SetFloat("_HighCloudTexValid", 0f);
                else if (material.GetFloat("_HighCloudTexValid") < 0.5f)
                {
                    bool isAtlas4 = hcTex.name.IndexOf("HighClouds", StringComparison.OrdinalIgnoreCase) >= 0;
                    material.SetFloat("_HighCloudTexValid", isAtlas4 ? 2f : 1f);
                }
            }
            if (material.HasProperty("_HighCloud3DTexValid"))
            {
                bool has3D = material.GetTexture("_UdsCellsTex") != null && material.GetTexture("_NnkScShapeTex") != null;
                material.SetFloat("_HighCloud3DTexValid", has3D ? 1f : 0f);
            }
            material.DisableKeyword("_CLOUDSKY_DIFFUSE");
            material.DisableKeyword("_CLOUDSKY_QUALITY_SCATTERING");
            bool body = CloudSkyCloudBodyMaterial.IsEnabled(material);
            bool hasUds = CloudSkyUdsClouds.IsEnabled(material);
            bool anvil = !body && material.HasProperty("_AnvilDensity")
                && material.GetFloat("_AnvilDensity") > 0f && material.GetTexture("_AnvilSigma") != null;
            if (anvil) material.EnableKeyword(CloudSkyProfile.AnvilKeyword);
            else material.DisableKeyword(CloudSkyProfile.AnvilKeyword);
            int mask = material.HasProperty("_CloudShapeMask")
                ? Mathf.Max(0, Mathf.RoundToInt(material.GetFloat("_CloudShapeMask"))) & 255 : 0;
            bool reference = CloudSkyReferenceClouds.IsEnabled(material) && !body && !hasUds && !anvil;
            bool mixed = (mask & (mask - 1)) != 0 && !reference && !body && !anvil;
            bool uds = hasUds && !mixed && !anvil;
            if (material.HasProperty("_AnvilUdsEnabled"))
                material.SetFloat("_AnvilUdsEnabled", anvil && hasUds ? 1f : 0f);
            if (uds) material.EnableKeyword(CloudSkyUdsClouds.Keyword);
            else material.DisableKeyword(CloudSkyUdsClouds.Keyword);
            if (mixed) material.EnableKeyword("_CLOUDSKY_MIXED_CLOUDS");
            else material.DisableKeyword("_CLOUDSKY_MIXED_CLOUDS");
            if (reference) material.EnableKeyword(CloudSkyReferenceClouds.Keyword);
            else material.DisableKeyword(CloudSkyReferenceClouds.Keyword);
            bool referenceArt = reference && (material.GetVector("_ReferenceStormBody").x > 0f
                || material.GetVector("_ReferenceStormBody").w > 0f
                || material.GetVector("_ReferenceSculpt").x > 0f || material.GetVector("_ReferenceSculpt").z > 0f
                || material.GetVector("_ReferenceVolume").x > 0f || material.GetVector("_ReferenceVolume").y > 0f
                || material.GetVector("_ReferenceVolume").w > 0f || material.GetVector("_ReferenceFairWeather").x > 0f);
            if (referenceArt) material.EnableKeyword(CloudSkyReferenceClouds.ArtKeyword);
            else material.DisableKeyword(CloudSkyReferenceClouds.ArtKeyword);
            if (reference || uds || mixed || anvil)
            {
                material.DisableKeyword("_CLOUDSKY_LAYERED_CLOUDS");
                material.DisableKeyword("_CLOUDSKY_STORM_CLOUDS");
                material.DisableKeyword("_CLOUDSKY_DEFAULT_CLOUDS");
                material.DisableKeyword("_CLOUDSKY_DETAIL_WARP");
                material.DisableKeyword("_CLOUDSKY_MEDIUM_RECESS");
                return;
            }
            if (CloudSkyCloudBodyMaterial.IsEnabled(material))
            {
                material.DisableKeyword("_CLOUDSKY_LAYERED_CLOUDS");
                material.DisableKeyword("_CLOUDSKY_STORM_CLOUDS");
                material.DisableKeyword("_CLOUDSKY_DEFAULT_CLOUDS");
                material.DisableKeyword("_CLOUDSKY_DETAIL_WARP");
                material.DisableKeyword("_CLOUDSKY_MEDIUM_RECESS");
                return;
            }
            int shape = material.HasProperty("_CloudShape")
                ? Mathf.RoundToInt(material.GetFloat("_CloudShape")) : 6;
            bool layered = shape == 7 || shape == 8 || shape == 9;
            bool storm = shape == 10 || shape == 11;
            bool defaultClouds = shape == 12;
            if (layered) material.EnableKeyword("_CLOUDSKY_LAYERED_CLOUDS");
            else material.DisableKeyword("_CLOUDSKY_LAYERED_CLOUDS");
            if (storm) material.EnableKeyword("_CLOUDSKY_STORM_CLOUDS");
            else material.DisableKeyword("_CLOUDSKY_STORM_CLOUDS");
            if (defaultClouds) material.EnableKeyword("_CLOUDSKY_DEFAULT_CLOUDS");
            else material.DisableKeyword("_CLOUDSKY_DEFAULT_CLOUDS");
            // The authoring model keeps one variant as sliders cross zero.
            // Its density function already bypasses zero-strength work.
            bool detailWarp = shape == 12 || (shape == 8 || storm)
                && material.HasProperty("_CloudDetailWarp") && material.GetFloat("_CloudDetailWarp") > 0f
                && material.HasProperty("_DetailStrength") && material.GetFloat("_DetailStrength") > 0.001f;
            if (detailWarp) material.EnableKeyword("_CLOUDSKY_DETAIL_WARP");
            else material.DisableKeyword("_CLOUDSKY_DETAIL_WARP");
            bool mediumRecess = shape == 12 || (shape == 8 || storm)
                && material.HasProperty("_CloudMediumRecess") && material.GetFloat("_CloudMediumRecess") > 0f;
            if (mediumRecess) material.EnableKeyword("_CLOUDSKY_MEDIUM_RECESS");
            else material.DisableKeyword("_CLOUDSKY_MEDIUM_RECESS");
        }

        internal static void SyncMoonSettings(Material material)
        {
            if (!material.HasProperty("_MoonEnabled"))
                return;
            Vector4 storedMoon = material.GetVector("_MoonDirection");
            Vector4 storedSun = material.GetVector("_SunDirection");
            Vector3 moon = new Vector3(storedMoon.x, storedMoon.y, storedMoon.z);
            Vector3 sun = new Vector3(storedSun.x, storedSun.y, storedSun.z);
            moon = moon.sqrMagnitude > 1e-8f ? moon.normalized : Vector3.up;
            sun = sun.sqrMagnitude > 1e-8f ? sun.normalized : Vector3.up;
            Vector3 moonSun = CloudSkyProfile.EvaluateMoonSunDirection(moon, sun,
                material.GetFloat("_MoonPhaseFromSun") > 0.5f, material.GetFloat("_MoonPhaseAngle"));
            material.SetVector("_MoonSunDirection", moonSun);
            material.SetFloat("_MoonPhaseBrightness", CloudSkyProfile.EvaluateMoonPhaseBrightness(moon, moonSun));
            material.SetTexture("_MoonSkyViewLUT", null);
            material.SetFloat("_MoonSkyViewValid", 0f);
        }

        internal static void SyncStarSettings(Material material)
        {
            if (!material.HasProperty("_StarsEnabled") || !material.HasProperty("_GalaxyEnabled"))
                return;
            bool enabled = material.GetFloat("_StarsEnabled") > 0.5f
                || material.GetFloat("_GalaxyEnabled") > 0.5f;
            if (enabled)
                material.EnableKeyword("_CLOUDSKY_STAR_BACKGROUND");
            else
                material.DisableKeyword("_CLOUDSKY_STAR_BACKGROUND");
            bool night = material.HasProperty("_NightAtmosphere")
                && (material.GetFloat("_NightAtmosphere") > 0.5f
                    || material.GetFloat("_AuroraEnabled") > 0.5f);
            if (night) material.EnableKeyword("_CLOUDSKY_NIGHT_EFFECTS");
            else material.DisableKeyword("_CLOUDSKY_NIGHT_EFFECTS");
        }

        internal static bool IsSpectralTransmittanceCurrent(Material material)
        {
            Texture spectral = material.GetTexture("_SpectralTransmittanceLUT");
            Texture multiScattering = material.HasProperty("_SpectralMultiScatteringLUT")
                ? material.GetTexture("_SpectralMultiScatteringLUT") : spectral;
            Vector4 densities = material.GetVector("_BakedAtmosphereDensities");
            Color ground = material.GetColor("_GroundColor");
            Color bakedGround = material.GetColor("_BakedGroundColor");
            Vector4 ap = material.HasProperty("_AtmosphereParams") ? material.GetVector("_AtmosphereParams") : new Vector4(0.80f, 0.972f, 1f, 0f);
            Vector4 bakedAp = material.HasProperty("_BakedAtmosphereOptics") ? material.GetVector("_BakedAtmosphereOptics") : ap;
            return material.GetFloat("_BakedAtmosphereModel") > 0.5f
                  && Mathf.RoundToInt(material.GetFloat("_BakedAtmosphereRevision")) == AtmosphereRevision
                && spectral != null && spectral.width > 4
                && multiScattering != null && multiScattering.width > 4
                && Mathf.Abs(ground.r - bakedGround.r) + Mathf.Abs(ground.g - bakedGround.g)
                    + Mathf.Abs(ground.b - bakedGround.b) <= 0.00001f
                && Mathf.Abs(material.GetFloat("_AirDensity") - densities.x) <= 0.000001f
                && Mathf.Abs(material.GetFloat("_AerosolDensity") - densities.y) <= 0.000001f
                && Mathf.Abs(material.GetFloat("_OzoneDensity") - densities.z) <= 0.000001f
                && Mathf.Abs(ap.x - bakedAp.x) <= 0.00001f
                && Mathf.Abs(ap.y - bakedAp.y) <= 0.00001f;
        }

        private static void BakeSky(Material material, AtmosphereLuts luts, string path)
        {
            Vector4 storedSun = material.GetVector("_SunDirection");
            Vector3 sun = new Vector3(storedSun.x, storedSun.y, storedSun.z);
            sun = sun.sqrMagnitude > 0.000001f ? sun.normalized : Vector3.up;
            float altitude = Mathf.Clamp(material.GetFloat("_AtmosphereAltitude"), 3f, 99000f);
            Color ground = material.GetColor("_GroundColor");
            Color linearGround = QualitySettings.activeColorSpace == ColorSpace.Linear ? ground.linear : ground;
            Texture2D texture = AtmosphereBaker.BakeSkyView(luts, sun, altitude * 0.001f, linearGround);
            material.SetTexture("_SkyViewLUT", SaveAsset(texture, path));
            material.SetVector("_SunDirection", sun);
            RecordSkyInputs(material, sun, altitude);
        }

#if CLOUDSKY_DEV_TOOLS
        [MenuItem("Tools/CloudSky/Create Demo Scene", priority = 1)]
#endif
        public static void CreateDemoScene()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<Material>(Presets + "/Day.mat") == null)
                BuildAssets();
            EnsureFolder(Root + "/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 2f, 0f);
            camera.transform.rotation = Quaternion.Euler(-14f, 20f, 0f);
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 65f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 200000f;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            var sunObject = new GameObject("CloudSky Sun");
            Light light = sunObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
            ApplyPresetToScene("Day");

            Material ground = AssetDatabase.LoadAssetAtPath<Material>(Presets + "/DemoGround.mat");
            if (ground == null)
            {
                ground = new Material(Shader.Find("Standard")) { name = "DemoGround" };
                ground.SetColor("_Color", new Color(0.14f, 0.18f, 0.20f));
                ground.SetFloat("_Glossiness", 0.12f);
                AssetDatabase.CreateAsset(ground, Presets + "/DemoGround.mat");
            }
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.position = new Vector3(0f, -3f, 0f);
            plane.transform.localScale = new Vector3(1000f, 1f, 1000f);
            plane.GetComponent<Renderer>().sharedMaterial = ground;
            for (int i = 0; i < 4; i++)
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.name = "Foreground " + (i + 1);
                marker.transform.position = new Vector3(-26f + i * 19f, 0f, 90f + i * 30f);
                marker.transform.localScale = new Vector3(5f + i, 16f + i * 10f, 6f);
                marker.GetComponent<Renderer>().sharedMaterial = ground;
            }
            CloudSkyDepthVolumeSync.EnsureDepthVolumeInScene(RenderSettings.skybox, markDirty: false);
            EditorSceneManager.SaveScene(scene, DemoScene);
            AssetDatabase.SaveAssets();
            Debug.Log("CloudSky: demo scene created at " + DemoScene);
        }

#if CLOUDSKY_DEV_TOOLS
        [MenuItem("Tools/CloudSky/Apply Day", priority = 10)]
#endif
        private static void ApplyDay()
        {
            ApplyPresetToScene("Day");
        }

#if CLOUDSKY_DEV_TOOLS
        [MenuItem("Tools/CloudSky/Apply Sunset", priority = 11)]
#endif
        private static void ApplySunset()
        {
            ApplyPresetToScene("Sunset");
        }

        public static void ApplyPresetToScene(string name)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Presets + "/" + name + ".mat");
            if (material == null)
                throw new InvalidOperationException("Build the CloudSky presets first.");
            SyncCloudShapeSettings(material);
            RenderSettings.skybox = material;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            bool sunset = name == "Sunset";
            RenderSettings.ambientSkyColor = sunset ? new Color(0.34f, 0.27f, 0.25f) : new Color(0.48f, 0.60f, 0.75f);
            RenderSettings.ambientEquatorColor = sunset ? new Color(0.22f, 0.17f, 0.18f) : new Color(0.32f, 0.39f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.13f, 0.15f);
            if (RenderSettings.sun != null)
            {
                Vector4 sun = material.GetVector("_SunDirection");
                RenderSettings.sun.transform.rotation = Quaternion.LookRotation(-new Vector3(sun.x, sun.y, sun.z));
                RenderSettings.sun.color = sunset ? new Color(1f, 0.62f, 0.35f) : new Color(1f, 0.97f, 0.91f);
                RenderSettings.sun.intensity = sunset ? 0.8f : 1.1f;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        public static readonly string[] ReleaseWhitelist =
        {
            Root + "/LICENSE.txt",
            Root + "/Shaders",
            Root + "/Editor",
            Root + "/Generated",
            Root + "/Textures/Celestial",
            Root + "/ThirdParty",
            Root + "/Presets",
            Root + "/Profiles/NNKCloud",
            Root + "/Profiles/Studio.asset",
            Root + "/Scenes/CloudSky Demo.unity",
            Root + "/Documentation/USER_GUIDE.md",
            Root + "/Documentation/TA_HANDOFF_REPORT.md",
            Root + "/Documentation/ThirdPartyNotices.md",
            Root + "/Documentation/HPVolumeCloud-LICENSE.txt"
        };

        private static readonly System.Collections.Generic.HashSet<string> ExcludedInternalQaFiles =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Root + "/Editor/CloudSkyHandoffEntry.cs",
                Root + "/Editor/CloudSkyAuthoringValidation.cs",
                Root + "/Editor/CloudSkyValidation.cs",
                Root + "/Editor/CloudSkyNoCloudDiagnostic.cs",
                Root + "/Editor/CloudSkyIceHaloValidation.cs"
            };

#if CLOUDSKY_DEV_TOOLS
        [MenuItem("Tools/CloudSky/Export Unity Package", priority = 30)]
#endif
        public static void ExportPackage()
        {
            Directory.CreateDirectory("Releases");
            Directory.CreateDirectory("Releases/CloudSky_v1.0_Release");
            Directory.CreateDirectory("Releases/CloudSky_v1.0.1_Release");
            var assetFiles = new System.Collections.Generic.List<string>();
            foreach (string entry in ReleaseWhitelist)
            {
                if (AssetDatabase.IsValidFolder(entry))
                {
                    foreach (string f in Directory.GetFiles(entry, "*", SearchOption.AllDirectories))
                    {
                        if (f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                            continue;
                        string norm = f.Replace('\\', '/');
                        if (!ExcludedInternalQaFiles.Contains(norm))
                            assetFiles.Add(norm);
                    }
                }
                else if (File.Exists(entry) && !ExcludedInternalQaFiles.Contains(entry))
                {
                    assetFiles.Add(entry);
                }
            }
            string releasePkgV101 = "Releases/CloudSky_v1.0.1_Release/CloudSky-BIRP-PC.unitypackage";
            AssetDatabase.ExportPackage(assetFiles.ToArray(), releasePkgV101, ExportPackageOptions.Default);
            File.Copy(releasePkgV101, "Releases/CloudSky_v1.0_Release/CloudSky-BIRP-PC.unitypackage", overwrite: true);
            File.Copy(releasePkgV101, "Releases/CloudSky-BIRP-PC.unitypackage", overwrite: true);
            Debug.Log("CloudSky: exported clean commercial package (0 internal QA scripts) -> " + releasePkgV101);
        }

        public static void BuildFinalReleasePackage()
        {
            int exit = 1;
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                string demoScenePath = Root + "/Scenes/CloudSky Demo.unity";
                if (File.Exists(demoScenePath))
                    EditorSceneManager.OpenScene(demoScenePath, OpenSceneMode.Single);

                CloudSkyProfile studioAsset = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(Root + "/Profiles/Studio.asset");
                if (studioAsset != null)
                {
                    studioAsset.ReferenceCloudAssets = null;
                    studioAsset.ReferenceCloudMap = null;
                    studioAsset.ReferenceCloudsEnabled = false;
                    studioAsset.ReferenceBackgroundClouds = false;
                    if (studioAsset.HasMaterialSnapshot && studioAsset.MaterialSnapshot.HasProperty("_ReferenceBackgroundTex"))
                    {
                        studioAsset.MaterialSnapshot.SetTexture("_ReferenceBackgroundTex", null);
                        EditorUtility.SetDirty(studioAsset.MaterialSnapshot);
                    }
                    EditorUtility.SetDirty(studioAsset);
                }

                CloudSkyProfile defaultSky = CloudSkyContinuousBanks.EnsureSky(forceReset: true);
                defaultSky.WeatherPresetIndex = 1; // 晴空积云
                EditorUtility.SetDirty(defaultSky);

                Material vrcMat = BakeRealtimeVRChatMaterial(defaultSky, DemoRealtimeSkyPath);
                RenderSettings.skybox = vrcMat;
                CloudSkyLightingSnapshot.FromProfile(defaultSky).Apply(RenderSettings.sun);
                CloudSkyDepthVolumeSync.EnsureDepthVolumeInScene(vrcMat, markDirty: false);
                CloudSkyDepthVolumeSync.SyncSceneDepthVolume(vrcMat, allowDiskWrite: true);
                CloudSkyWeatherVolumeSync.EnsureWeatherVolumeInScene(vrcMat, markDirty: false);
                CloudSkyWeatherVolumeSync.SyncSceneWeatherVolume(vrcMat, allowDiskWrite: true);

                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

                ExportPackage();
                exit = 0;
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                exit = 1;
            }
            finally
            {
                if (Application.isBatchMode)
                    EditorApplication.Exit(exit);
            }
        }

        internal static void SetFeature(Material material, string property, string keyword, bool enabled)
        {
            material.SetFloat(property, enabled ? 1f : 0f);
            if (enabled)
                material.EnableKeyword(keyword);
            else
                material.DisableKeyword(keyword);
        }

        internal static T SaveAsset<T>(T generated, string path) where T : Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(generated, path);
                return generated;
            }
            EditorUtility.CopySerialized(generated, existing);
            Object.DestroyImmediate(generated);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        internal static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static string SanitizeName(string name)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');
            return name;
        }
    }
}
