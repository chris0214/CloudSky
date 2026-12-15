using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    /// <summary>
    /// NNK-Cloud V11 净室默认晴天配置与一键重连入口：
    /// 彻底替代旧版 Value Noise 连续积云，直接装配 V11 净室 3D/2D 体积云贴图与 0→10 联动参数。
    /// </summary>
    internal static class CloudSkyContinuousBanks
    {
        internal const string Folder = "Assets/CloudSky/Profiles/NNKCloud";
        internal const string SkyPath = Folder + "/NNKCloud_Default.asset";
        internal const string UserProfilesFolder = CloudSkyBuilder.UserPublishRoot + "/Profiles";
        internal const string UserSkyPath = UserProfilesFolder + "/StudioProfile.asset";

        internal static void OpenDefaultSky()
        {
            CloudSkyProfile active = EnsureUserEditableDefaultSky();
            string path = AssetDatabase.GetAssetPath(active);
            CloudSkyAuthoringWindow.OpenCloudReview(path, CloudSkyCumulusGroupEditor.Observer,
                CloudSkyCumulusGroupEditor.ReviewRotation);
        }

        [MenuItem("Tools/CloudSky/Reset Default Studio Profile", priority = 7)]
        private static void ResetDefaultProfile()
        {
            CloudSkyProfile template = EnsureSky(forceReset: true);
            CloudSkyProfile target = EnsureUserEditableDefaultSky(forceOverwriteFromTemplate: true);
            string path = AssetDatabase.GetAssetPath(target != null ? target : template);
            CloudSkyAuthoringWindow.OpenCloudReview(path, CloudSkyCumulusGroupEditor.Observer,
                CloudSkyCumulusGroupEditor.ReviewRotation);
        }

        /// <summary>
        /// Clones the read-only package template into Assets/CloudSkyPublished/Profiles/StudioProfile.asset
        /// when editing user scenes so package upgrades never overwrite user Studio settings.
        /// </summary>
        internal static CloudSkyProfile EnsureUserEditableDefaultSky(bool forceOverwriteFromTemplate = false)
        {
            CloudSkyProfile template = EnsureSky(forceReset: false);
            if (template == null)
                return null;

            string activeScenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (Application.isBatchMode || activeScenePath == CloudSkyBuilder.DemoScene)
                return template;

            CloudSkyProfile userSky = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(UserSkyPath);
            if (userSky != null && !forceOverwriteFromTemplate)
            {
                if (userSky.UdsCloudAssets == null || !userSky.UdsCloudAssets.IsComplete)
                {
                    userSky.UdsCloudAssets = template.UdsCloudAssets;
                    EditorUtility.SetDirty(userSky);
                    AssetDatabase.SaveAssetIfDirty(userSky);
                }
                return userSky;
            }

            CloudSkyBuilder.EnsureFolder(UserProfilesFolder);
            if (userSky != null)
            {
                AssetDatabase.DeleteAsset(UserSkyPath);
            }
            userSky = template.DuplicateToAsset(UserSkyPath);
            if (userSky != null)
            {
                EditorUtility.SetDirty(userSky);
                AssetDatabase.SaveAssetIfDirty(userSky);
                return userSky;
            }
            return template;
        }

        internal static CloudSkyProfile EnsureSky(bool forceReset = false)
        {
            CloudSkyUdsClouds maps = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
            if (maps == null || !maps.IsComplete)
                throw new InvalidDataException(CloudSkyLoc.Tr(
                    "CloudSky 体积贴图集不完整，请先打开「3D 噪声烘焙工坊」执行 GPU 烘焙。",
                    "CloudSky 3Dノイズテクスチャが不足しています。「3D Cloud Noise Workshop」でGPUベイクを実行してください。",
                    "CloudSky 3D noise textures are incomplete. Open '3D Cloud Noise Workshop' to run GPU baking first."));

            CloudSkyProfile sky = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(SkyPath);
            if (sky != null && !forceReset)
            {
                bool dirty = false;
                if (sky.UdsCloudAssets != maps)
                {
                    sky.UdsCloudAssets = maps;
                    dirty = true;
                }
                if (sky.ReferenceCloudAssets != null)
                {
                    sky.ReferenceCloudAssets = null;
                    dirty = true;
                }
                if (sky.HasMaterialSnapshot && sky.MaterialSnapshot.HasProperty("_ReferenceBackgroundTex")
                    && sky.MaterialSnapshot.GetTexture("_ReferenceBackgroundTex") != null)
                {
                    sky.MaterialSnapshot.SetTexture("_ReferenceBackgroundTex", null);
                    EditorUtility.SetDirty(sky.MaterialSnapshot);
                    dirty = true;
                }
                if (dirty)
                {
                    EditorUtility.SetDirty(sky);
                    AssetDatabase.SaveAssets();
                }
                return sky;
            }

            CloudSkyBuilder.EnsureFolder(Folder);
            if (sky == null)
            {
                var starter = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(CloudSkyCumulusGroupEditor.StarterSkyPath);
                if (starter != null)
                {
                    sky = starter.DuplicateToAsset(SkyPath);
                }
                else
                {
                    Material dayMat = AssetDatabase.LoadAssetAtPath<Material>(CloudSkyBuilder.Presets + "/Day.mat");
                    if (dayMat == null)
                        throw new InvalidOperationException(CloudSkyLoc.Tr(
                            "缺少基础预设材质 Day.mat。",
                            "基本プリセットマテリアル Day.mat が見つかりません。",
                            "Missing base CloudSky Day.mat material."));
                    sky = CloudSkyProfile.CreateFromMaterial(dayMat, SkyPath);
                }
            }

            ApplyV11CleanRoomDefaults(sky, maps);
            if (sky.HasMaterialSnapshot && sky.MaterialSnapshot.HasProperty("_ReferenceBackgroundTex"))
            {
                sky.MaterialSnapshot.SetTexture("_ReferenceBackgroundTex", null);
                EditorUtility.SetDirty(sky.MaterialSnapshot);
            }
            EditorUtility.SetDirty(sky);
            AssetDatabase.SaveAssets();
            return sky;
        }

        internal static void ApplyV11CleanRoomDefaults(CloudSkyProfile sky, CloudSkyUdsClouds maps)
        {
            sky.CloudBody = null;
            sky.CloudBodyEnabled = false;
            sky.ReferenceCloudAssets = null;
            sky.ReferenceCloudMap = null;
            sky.ReferenceCloudsEnabled = false;
            sky.ReferenceBackgroundClouds = false;
            sky.AnvilEnabled = false;
            sky.CloudShape = CloudSkyCloudShape.UdsNative;
            sky.CloudShapeMask = CloudSkyProfile.UdsCloudMask;
            sky.UdsCloudAssets = maps;
            sky.UdsSettings = new CloudSkyUdsSettings();
            sky.UdsSettings.ResetToV11Defaults();

            // V11 立体饱满积云默认尺度：云底 650m，层厚 1100m（配多高度起伏与风切变微倾）
            sky.CloudBase = 650f;
            sky.CloudThickness = 1100f;
            sky.MaxCloudDistance = 70000f;
            sky.Wind = new Vector4(0.707f, 0.707f, 18f, 0.4f);

            // 光谱大气 + 24小时昼夜无缝日月星辰常驻（白天自动隐身，拖到夜晚即刻亮起月亮、HYG真实星座与银河并给云层染色）
            sky.AtmosphereModel = CloudSkyAtmosphereModel.SpectralMultipleScattering;
            sky.AirDensity = 1f;
            sky.AerosolDensity = 1f;
            sky.OzoneDensity = 1f;
            sky.GroundColor = new Color(0.12f, 0.14f, 0.16f, 1f);
            sky.SunMode = CloudSkySunMode.UnifiedClock;
            sky.SolarTimeHours = 14.3f;
            sky.ClockHeadingDegrees = 135f;
            sky.ClockMaximumElevationDegrees = 62f;
            sky.ManualSunAzimuthDegrees = 315f;
            sky.ManualSunElevationDegrees = 37f;
            sky.SunIntensity = 7.5f;
            sky.Exposure = 0.78f;
            sky.TwilightAutoExposure = 0.82f;
            sky.TwilightBlueClarity = 0.55f;
            sky.ToneMap = true;
            CloudSkyRealSkyAssets.EnsureNightSkyDefaults(sky, enableMoon: true);
            sky.RainbowEnabled = false;
            sky.SecondaryRainbowEnabled = false;
            sky.RainIntensity = sky.SnowIntensity = 0f;
            sky.IceHaloMask = 0;
            sky.IceHaloFreeElevation = false;
            sky.SunCloudIntensity = 1.25f;
            sky.AmbientIntensity = 0.75f;
            sky.ForwardScattering = 0.72f;
            sky.BackwardScattering = 0.20f;
            sky.MultipleScattering = 0.55f;
            sky.PowderStrength = 0.0f;
            sky.InternalDiffusion = true;
            sky.DiffusionModel = CloudSkyDiffusionModel.SourceIntegral;
            sky.DiffuseIntensity = 0.04f;
            sky.DiffusionReferenceLength = 100f;
            sky.DiffusionHigherOrders = 0.45f;
            sky.ViewSamples = 128;
            sky.SunSamples = 16;
            sky.AnimationTimeSeconds = 0d;
        }
    }
}
