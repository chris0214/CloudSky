using System;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    public static class CloudSkyWeatherPresets
    {
        public const string Root = "Assets/CloudSky/Profiles/SkyPresets";
        public const string SourceBundle =
            "Assets/CloudSky/Profiles/SkyCreatorReview/SkyCreatorSources.asset";
        public static readonly string[] Names = { "NNK-Cloud V11 主云 + Sky Creator 薄云" };
        public static readonly string[] Assets = { "UdsSkyCreator" };

        // These are editing starting points, not a runtime weather simulation.
        public static void Apply(CloudSkyProfile profile, int index)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (index < 0 || index >= Names.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            var source = profile.ReferenceCloudAssets != null ? profile.ReferenceCloudAssets
                : AssetDatabase.LoadAssetAtPath<CloudSkyReferenceClouds>(SourceBundle);
            if (source == null || source.BackgroundMap == null)
                throw new InvalidOperationException("The Sky Creator background source is required.");
            var uds = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
            if (uds == null || !uds.IsComplete)
                throw new InvalidOperationException("NNK-Cloud V11 贴图资产缺失，请先打开贴图工坊生成。");
            profile.ReferenceCloudAssets = source;
            profile.CloudShape = CloudSkyCloudShape.UdsNative;
            profile.CloudShapeMask = CloudSkyProfile.UdsCloudMask;
            profile.HighCloudShapeMask = 0;
            profile.AnvilEnabled = false;
            profile.UdsCloudAssets = uds;
            profile.UdsSettings = new CloudSkyUdsSettings();
            profile.UdsSettings.ResetToV11Defaults();
            profile.CloudBodyEnabled = false;
            profile.ReferenceCloudsEnabled = false;
            profile.ReferenceBackgroundClouds = true;
            profile.ReferenceSettings = new CloudSkyReferenceSettings();
            profile.ReferencePresetIndex = profile.CloudCompositionIndex = -1;
            profile.CloudBase = 650f;
            profile.CloudThickness = 1100f;
            profile.WeatherPresetIndex = index;
            profile.HighClouds = false;
            profile.HighCloudAltitude = 6500f;
            profile.HighCloudThickness = 700f;
            profile.HighCloudTint = Color.white;
            profile.HighCloudLightResponse = 1f;
            profile.HighCloudHorizonFade = .5f;
            profile.ToneMap = true;
            var daylight = AssetDatabase.LoadAssetAtPath<CloudSkyProfile>(CloudSkyReferenceClouds.FairWeatherSource);
            if (daylight == null) throw new InvalidOperationException("The preserved daylight atmosphere is required.");
            profile.Exposure = daylight.Exposure;
            profile.SunIntensity = daylight.SunIntensity;
            profile.SunAngularRadius = .27f;
            profile.AtmosphereModel = CloudSkyAtmosphereModel.SpectralMultipleScattering;
            profile.AirDensity = profile.OzoneDensity = 1f;
            profile.AerosolDensity = 1f;
            profile.SunCloudIntensity = 1f;
            profile.CloudTint = new Color(.98f, .99f, 1f);
            profile.AmbientIntensity = .4f;
            profile.InternalDiffusion = true;
            profile.DiffusionModel = CloudSkyDiffusionModel.SourceIntegral;
            profile.DiffuseIntensity = .03f;
            profile.DiffusionReferenceLength = 100f;
            profile.DiffusionHigherOrders = .25f;
            profile.ViewSamples = 256;
            profile.SunSamples = 64;
        }
    }
}
