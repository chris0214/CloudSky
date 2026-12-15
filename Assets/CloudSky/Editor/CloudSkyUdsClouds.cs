using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    public enum NnkMainCloudMode
    {
        UdsV11 = 0,
        SkyCreatorClean = 1,
        UdsPlusSkyCreator = 2
    }

    public enum NnkWeatherPreset
    {
        ClearSky = 0,
        FairCumulus = 1,
        PartlyCloudy = 2,
        CloudySea = 3,
        Overcast = 4,
        GoldenSunset = 5,
        SupercellAnvil = 6,
        SunsetAnvil = 7,
        StormySky = 8,
        BlueHour = 9,
        AmberDusk = 10,
        CrimsonAfterglow = 11,
        BeltOfVenus = 12,
        GoldenDawn = 13,
        ClearBlueHour = 14,
        SummerCloudBlueHour = 15,
        PeachCoralSunset = 16,
        MoonlitCloudSea = 17,
        MilkyWayCloudNight = 18,
        LakesideAiryCumulus = 19,
        GrandSummerCumulus = 20,
        MeteorShowerNight = 21,
        NoctilucentBlueHour = 22,
        MammatusSunsetAnvil = 23,
        SummerCongestusCastle = 24,
        DarkNimbostratusPannus = 25,
        ThunderstormDownpour = 26,
        MistyRainShowers = 27,
        WinterSnowfall = 28,
        SunshowerDoubleRainbow = 29,
        MorningValleyFogSea = 30,
        MoonHaloCirrusNight = 31,
        SunsetJetContrails = 32,
        WinterBlizzardWhiteout = 33
    }

    /// <summary>
    /// NNK-Cloud V11 净室体积云形参数集：
    /// 包含 0→10 单滑杆六联动云量映射、双层异构云、五组件电影级砧状积雨云、
    /// 三次幂内凹雕刻、3.5x 双层域扭曲高频菜花及局部手绘云图控制。
    /// </summary>
    [Serializable]
    public sealed class CloudSkyUdsSettings
    {
        [Header("0-10 智能联动云量")]
        public bool UseV11CoverageSlider = true;
        [Range(0f, 10f)] public float CloudCoverage = 3.8f;
        [Range(-0.2f, 3f)] public float CloudDensity = 1.311f;
        public bool AutoSimplifyWhenOvercast = true;

        [Header("宏观阵型与三维演化")]
        [Min(100f)] public float FormationScale = 12000f;
        public Vector3 OffsetMeters;
        public Vector3 NoiseScaleMeters = new Vector3(1180f, 800f, 1180f);
        public float FormationPhase = 0.25f;
        [Range(0f, 3f)] public float FormationSpeed = 0.7f;
        [Range(-1f, 1f)] public float ZFormationShift = 0f;
        [Range(0f, 4f)] public float FormationMipLevel = 0f;
        [Min(0.01f)] public float MacroScale = 1.30f;
        [Range(0f, 1f)] public float MacroVariation = 0.16f;
        [Range(0f, 1f)] public float Simplified = 0f;

        [Header("云底起伏与逐云高度微调")]
        [Range(0f, 1f)] public float FloorClear = 0.10f;
        [Range(0f, 1.2f)] public float FloorCloudy = 0.80f;
        [Range(0f, 1f)] public float FloorVariationShade = 0.52f;
        [Range(0f, 1f)] public float ToweringIntensity = 0.62f;
        [Range(0f, 1.5f)] public float OvercastTurbulence = 0.72f;

        [Header("双层异构云")]
        public bool TwoLayers = false;
        [Range(1f, 1.8f)] public float LayerGapRatio = 1.18f;
        [Range(0f, 2f)] public float Layer2CoverageScale = 0.85f;
        public Vector2 Layer2XYScale = new Vector2(0.6f, 1.4f);
        [Range(0f, 4f)] public float Layer2MipOffset = 1.0f;
        [Range(0.05f, 2f)] public float Layer2ExtinctionScale = 0.45f;

        [Header("3D 雕刻与双层 3.5x 高频菜花")]
        [Range(1f, 4f)] public float ErosionPower = 3f;
        [Range(0f, 1f)] public float MinimumErosion = 0f;
        [Range(0f, 3f)] public float Erosion = 1.20f;
        [Range(0f, 0.5f)] public float BottomCurlIntensity = 0f;
        [Range(0f, 1f)] public float HighFrequency = 0.24f;
        [Range(0f, 1f)] public float HighFrequencyDistortion = 0.21f;
        [Range(0f, 3f)] public float HighFrequencyOctaves = 2f;
        [Min(1000f)] public float HighFrequencyDistance = 15000f;
        [Range(0.5f, 30f)] public float ExtinctionScale = 9.2f;
        [Min(0f)] public float CloseFadeOffset = 6f;
        [Min(1f)] public float CloseFadeDistance = 36f;
        [Range(10f, 120f)] public float DetailReferenceFov = 49f;

        [Header("电影级砧状积雨云")]
        [Range(0f, 1f)] public float CbCoverage = 0f;
        [Range(0f, 1f)] public float CbAnvil = 0.95f;
        [Range(2500f, 10500f)] public float CbHeight = 7600f;
        [Range(28000f, 100000f)] public float CbScale = 90000f;
        [Range(0f, 8000f)] public float CbWindSkew = 3000f;
        [Range(0f, 1f)] public float CbBottomOcclusion = 0.65f;
        [Range(0.3f, 2.5f)] public float CbDensity = 1.35f;
        public Vector2 CbOffsetXZ = new Vector2(6500f, 23500f);

        [Header("局部手绘云图")]
        public bool UseCloudPaint = false;
        public Vector2 CloudPaintCenterXZ = Vector2.zero;
        [Range(6000f, 160000f)] public float CloudPaintWorldSize = 80000f;
        [Range(0f, 1f)] public float CloudPaintOpacity = 1f;

        [Header("近景精度与双通道雕刻")]
        [Range(0.02f, 0.35f)] public float BottomSmoothHeight = 0.09f;
        [Range(0f, 1f)] public float EdgeCrispness = 0.68f;
        [Range(0f, 1.2f)] public float NearDetailStrength = 0.68f;
        [Range(0f, 1f)] public float WispyEdgeAmount = 0.30f;
        [Range(0f, 1f)] public float TopCohesion = 0.68f;

        [Header("云内各向同性多重散射")]
        [Range(0f, 3f)] public float PhiFwdIntensity = 0.62f;
        [Range(0.05f, 1.5f)] public float PhiFwdMSBuildScale = 0.28f;
        [Range(0f, 1f)] public float PhiFwdBoundaryConfidence = 0.72f;
        [Range(0f, 3f)] public float PhiFwdCompress = 0.62f;
        [Range(-0.1f, 0.2f)] public float PhiFwdDepthBias = 0.0f;
        [Range(0.2f, 3f)] public float PhiFwdDepthPow = 1.20f;
        [Range(0.01f, 1f)] public float ScatterEdgeODScale = 0.14f;
        [Range(0.2f, 2f)] public float ScatterEdgeCurvePow = 0.65f;

        [Header("主云造型引擎 (标准积云 / 多层气团 / 复合云系)")]
        public NnkMainCloudMode MainCloudMode = NnkMainCloudMode.UdsV11;
        [Range(0f, 1f)] public float ScHybridAmount = 0.55f;
        public Vector3 ScLayerWeights = new Vector3(0.25f, 0.85f, 1.00f);
        [Range(2000f, 12000f)] public float ScShapeScale = 6000f;

        [Header("柔透巨云与天青暗部风格")]
        [Range(0f, 1f)] public float SoftRimWidth = 0.18f;
        [Range(0f, 1.5f)] public float BackdropTranslucency = 0.55f;
        [Range(0f, 1f)] public float SkyBlueShadowTint = 0.28f;
        [Range(0f, 1f)] public float BillowPlumpness = 0.0f;
        [Range(0f, 1f)] public float ClusterGrouping = 0.0f;
        [Range(12000f, 60000f)] public float ClusterScaleMeters = 28000f;
        [Range(0f, 1f)] public float CoreSolidness = 0.0f;

        [Header("特色新云种塑形 (乳状云 / 夏日浓积云城堡 / 压城雨层云+碎雨云)")]
        [Range(0f, 1f)] public float CbMammatus = 0.0f;
        [Range(0f, 1f)] public float CongestusTurrets = 0.0f;
        [Range(0f, 1f)] public float NimboPannus = 0.0f;

        [Header("TA 调试视图")]
        [Range(0, 7)] public int DebugViewMode = 0;

        public float GetEffectiveInternalDensity()
        {
            if (!UseV11CoverageSlider)
                return Mathf.Clamp(CloudDensity, -0.20f, 3.00f);
            float cov03 = Mathf.Clamp(CloudCoverage, 0f, 10f) / (10f / 3f);
            float zeroPush = cov03 < 0.2f ? (0.2f * (1f - cov03 / 0.2f)) : 0f;
            return Mathf.Clamp((cov03 - zeroPush) * 1.15f, -0.20f, 3.00f);
        }

        public float GetEffectiveLayer2InternalDensity()
        {
            float cov03 = (UseV11CoverageSlider
                ? Mathf.Clamp(CloudCoverage, 0f, 10f) / (10f / 3f)
                : Mathf.Clamp(CloudDensity, 0f, 3f) / 1.15f) * Mathf.Max(Layer2CoverageScale, 0f);
            float zeroPush = cov03 < 0.2f ? (0.2f * (1f - cov03 / 0.2f)) : 0f;
            return Mathf.Clamp((cov03 - zeroPush) * 1.15f, -0.20f, 3.00f);
        }

        public float GetEffectiveMacroVariation()
        {
            float baseMacro = Mathf.Clamp01(MacroVariation);
            if (!UseV11CoverageSlider)
                return baseMacro;
            float cov03 = Mathf.Clamp(CloudCoverage, 0f, 10f) / (10f / 3f);
            float rampIn = Mathf.Clamp01(cov03 / 0.30f);
            float rampOut = 1f - Mathf.Clamp01((cov03 - 1.75f) / 0.20f);
            return baseMacro * rampIn * rampOut;
        }

        public float GetEffectiveSimplifiedLerp()
        {
            if (!UseV11CoverageSlider)
                return Mathf.Clamp01(Simplified);
            if (AutoSimplifyWhenOvercast && !UseCloudPaint)
            {
                float cov03 = Mathf.Clamp(CloudCoverage, 0f, 10f) / (10f / 3f);
                return Mathf.Clamp01((cov03 - 1.98f) / 0.24f);
            }
            return Mathf.Clamp01(Simplified);
        }

        public bool HasActiveClouds()
        {
            float dayCutoff = UseV11CoverageSlider ? -0.199f : 0.00001f;
            bool hasDay = (GetEffectiveInternalDensity() > dayCutoff || UseCloudPaint) && ExtinctionScale > 0.00001f;
            bool hasStorm = CbCoverage > 0.002f && ExtinctionScale > 0.00001f && CbDensity > 0.00001f;
            return hasDay || hasStorm;
        }

        public void ResetToV11Defaults()
        {
            UseV11CoverageSlider = true;
            CloudCoverage = 3.8f;
            CloudDensity = 1.311f;
            AutoSimplifyWhenOvercast = true;
            FormationScale = 12000f;
            OffsetMeters = Vector3.zero;
            NoiseScaleMeters = new Vector3(1180f, 800f, 1180f);
            FormationPhase = 0.25f;
            FormationSpeed = 0.7f;
            ZFormationShift = 0f;
            FormationMipLevel = 0f;
            MacroScale = 1.30f;
            MacroVariation = 0.16f;
            Simplified = 0f;
            FloorClear = 0.10f;
            FloorCloudy = 0.80f;
            FloorVariationShade = 0.52f;
            ToweringIntensity = 0.62f;
            OvercastTurbulence = 0.72f;
            TwoLayers = false;
            LayerGapRatio = 1.18f;
            Layer2CoverageScale = 0.85f;
            Layer2XYScale = new Vector2(0.6f, 1.4f);
            Layer2MipOffset = 1f;
            Layer2ExtinctionScale = 0.45f;
            ErosionPower = 3f;
            MinimumErosion = 0f;
            Erosion = 1.20f;
            BottomCurlIntensity = 0f;
            HighFrequency = 0.24f;
            HighFrequencyDistortion = 0.21f;
            HighFrequencyOctaves = 2f;
            HighFrequencyDistance = 15000f;
            ExtinctionScale = 9.2f;
            CloseFadeOffset = 6f;
            CloseFadeDistance = 36f;
            CbCoverage = 0f;
            CbAnvil = 0.95f;
            CbHeight = 7600f;
            CbScale = 90000f;
            CbWindSkew = 3000f;
            CbBottomOcclusion = 0.65f;
            CbDensity = 1.35f;
            CbOffsetXZ = new Vector2(6500f, 23500f);
            UseCloudPaint = false;
            CloudPaintCenterXZ = Vector2.zero;
            CloudPaintWorldSize = 80000f;
            CloudPaintOpacity = 1f;
            BottomSmoothHeight = 0.09f;
            EdgeCrispness = 0.68f;
            NearDetailStrength = 0.68f;
            WispyEdgeAmount = 0.30f;
            TopCohesion = 0.68f;
            PhiFwdIntensity = 0.62f;
            PhiFwdMSBuildScale = 0.28f;
            PhiFwdBoundaryConfidence = 0.72f;
            PhiFwdCompress = 0.62f;
            PhiFwdDepthBias = 0.0f;
            PhiFwdDepthPow = 1.20f;
            ScatterEdgeODScale = 0.14f;
            ScatterEdgeCurvePow = 0.65f;
            MainCloudMode = NnkMainCloudMode.UdsV11;
            ScHybridAmount = 0.55f;
            ScLayerWeights = new Vector3(0.25f, 0.85f, 1.00f);
            ScShapeScale = 6000f;
            SoftRimWidth = 0.18f;
            BackdropTranslucency = 0.55f;
            SkyBlueShadowTint = 0.28f;
            BillowPlumpness = 0.0f;
            ClusterGrouping = 0.0f;
            ClusterScaleMeters = 28000f;
            CoreSolidness = 0.0f;
            CbMammatus = 0.0f;
            CongestusTurrets = 0.0f;
            NimboPannus = 0.0f;
            DebugViewMode = 0;
        }

        public void ApplyPreset(NnkWeatherPreset preset, CloudSkyProfile profile)
        {
            UseV11CoverageSlider = true;
            AutoSimplifyWhenOvercast = true;
            ZFormationShift = 0f;
            ToweringIntensity = 0.62f;
            BottomCurlIntensity = 0f;
            FormationScale = 12000f;
            OffsetMeters = Vector3.zero;
            NoiseScaleMeters = new Vector3(1180f, 800f, 1180f);
            Erosion = 1.20f;
            ErosionPower = 3.0f;
            HighFrequency = 0.24f;
            HighFrequencyDistortion = 0.21f;
            HighFrequencyOctaves = 2.0f;
            HighFrequencyDistance = 15000f;
            FloorClear = 0.10f;
            MacroScale = 1.30f;
            MacroVariation = 0.16f;
            CloseFadeOffset = 6f;
            CloseFadeDistance = 36f;
            BottomSmoothHeight = 0.09f;
            ClusterGrouping = 0.0f;
            ClusterScaleMeters = 28000f;
            CoreSolidness = 0.0f;
            CbMammatus = 0.0f;
            CongestusTurrets = 0.0f;
            NimboPannus = 0.0f;
            EdgeCrispness = 0.68f;
            NearDetailStrength = 0.68f;
            WispyEdgeAmount = 0.30f;
            TopCohesion = 0.68f;
            PhiFwdIntensity = 0.62f;
            PhiFwdCompress = 0.62f;
            SoftRimWidth = 0.18f;
            BackdropTranslucency = 0.55f;
            SkyBlueShadowTint = 0.28f;
            BillowPlumpness = 0.0f;
            TwoLayers = false;
            MainCloudMode = NnkMainCloudMode.UdsV11;

            if (profile != null)
            {
                profile.AtmosphereModel = CloudSkyAtmosphereModel.SpectralMultipleScattering;
                profile.AirDensity = 1.0f;
                profile.AerosolDensity = 1.0f;
                profile.OzoneDensity = 1.0f;
                profile.Exposure = 0.78f;
                profile.TwilightAutoExposure = 0.80f;
                profile.TwilightBlueClarity = 0.55f;
                profile.SunIntensity = 7.5f;
                profile.SunAngularRadius = 0.27f;
                profile.SunColor = new Color(1f, 0.98f, 0.95f);
                profile.CloudTint = new Color(0.98f, 0.99f, 1f);
                profile.SunCloudIntensity = 1.25f;
                profile.AmbientIntensity = 0.75f;
                profile.ForwardScattering = 0.72f;
                profile.AerialPerspective = 1.0f;
                profile.CloudLightShafts = 0f;
                profile.HighClouds = false;
                profile.HighCloudShapeMask = 0;
                profile.MeteorShowerEnabled = false;
                profile.LightningEnabled = false;
                profile.RainIntensity = profile.SnowIntensity = 0f;
                profile.VirgaIntensity = 0f;
                profile.PrecipWindTilt = 0.45f;
                profile.LightningSceneBounce = 1.0f;
                profile.HeightFogDensity = 0f;
                profile.HeightFogFalloff = 85f;
                profile.HeightFogBaseAltitude = 0f;
                profile.HeightFogValleyBillow = 0.65f;
                profile.HeightFogTint = new Color(0.86f, 0.92f, 1.00f);
                profile.WeatherCycleEnabled = false;
                profile.WeatherCycleManualPhase = -0.01f;
                profile.RainbowEnabled = false;
                profile.SecondaryRainbowEnabled = false;
                profile.RainbowAutoCoupling = 0f;
                profile.LunarOpticsEnabled = false;
                profile.ContrailIntensity = 0f;
                profile.DustHazeIntensity = 0f;
                bool isTwilightShowcase = preset == NnkWeatherPreset.GoldenSunset
                    || preset == NnkWeatherPreset.SunsetAnvil
                    || preset == NnkWeatherPreset.BlueHour
                    || preset == NnkWeatherPreset.AmberDusk
                    || preset == NnkWeatherPreset.CrimsonAfterglow
                    || preset == NnkWeatherPreset.BeltOfVenus
                    || preset == NnkWeatherPreset.GoldenDawn
                    || preset == NnkWeatherPreset.ClearBlueHour
                    || preset == NnkWeatherPreset.SummerCloudBlueHour
                    || preset == NnkWeatherPreset.PeachCoralSunset
                    || preset == NnkWeatherPreset.MilkyWayCloudNight
                    || preset == NnkWeatherPreset.NoctilucentBlueHour
                    || preset == NnkWeatherPreset.MammatusSunsetAnvil
                    || preset == NnkWeatherPreset.ThunderstormDownpour
                    || preset == NnkWeatherPreset.MistyRainShowers
                    || preset == NnkWeatherPreset.WinterSnowfall
                    || preset == NnkWeatherPreset.SunshowerDoubleRainbow
                    || preset == NnkWeatherPreset.MorningValleyFogSea
                    || preset == NnkWeatherPreset.SunsetJetContrails
                    || preset == NnkWeatherPreset.WinterBlizzardWhiteout;
                // Keep Real HYG Constellations + Milky Way + Moon armed by default so dragging time to night is never pitch-black!
                CloudSkyRealSkyAssets.EnsureNightSkyDefaults(profile, enableMoon: !isTwilightShowcase);
            }

            switch (preset)
            {
                case NnkWeatherPreset.ClearSky:
                    CloudCoverage = 0.0f;
                    CbCoverage = 0f;
                    ExtinctionScale = 9.2f;
                    FloorCloudy = 0.75f;
                    FloorVariationShade = 0.50f;
                    if (profile != null) { profile.CloudBase = 650f; profile.CloudThickness = 1100f; }
                    break;
                case NnkWeatherPreset.FairCumulus:
                    CloudCoverage = 1.8f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.68f;
                    ExtinctionScale = 9.2f;
                    FloorCloudy = 0.75f;
                    FloorVariationShade = 0.50f;
                    if (profile != null) { profile.CloudBase = 650f; profile.CloudThickness = 950f; }
                    break;
                case NnkWeatherPreset.PartlyCloudy:
                    CloudCoverage = 3.8f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.62f;
                    ExtinctionScale = 9.2f;
                    FloorCloudy = 0.80f;
                    FloorVariationShade = 0.52f;
                    if (profile != null) { profile.CloudBase = 650f; profile.CloudThickness = 1100f; }
                    break;
                case NnkWeatherPreset.CloudySea:
                    CloudCoverage = 5.8f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.52f;
                    ExtinctionScale = 9.4f;
                    FloorCloudy = 0.80f;
                    FloorVariationShade = 0.56f;
                    if (profile != null) { profile.CloudBase = 650f; profile.CloudThickness = 1150f; }
                    break;
                case NnkWeatherPreset.Overcast:
                    CloudCoverage = 8.8f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.0f;
                    ExtinctionScale = 9.8f;
                    FloorCloudy = 0.82f;
                    FloorVariationShade = 0.64f;
                    if (profile != null) { profile.CloudBase = 600f; profile.CloudThickness = 1050f; }
                    break;
                case NnkWeatherPreset.GoldenSunset:
                    CloudCoverage = 3.8f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.62f;
                    ExtinctionScale = 9.2f;
                    FloorCloudy = 0.80f;
                    FloorVariationShade = 0.52f;
                    if (profile != null)
                    {
                        profile.CloudBase = 650f;
                        profile.CloudThickness = 1100f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 6.5f;
                        profile.ManualSunAzimuthDegrees = 250f;
                    }
                    break;
                case NnkWeatherPreset.SupercellAnvil:
                    CloudCoverage = 2.8f;
                    CbCoverage = 1.0f;
                    CbAnvil = 0.95f;
                    CbHeight = 7600f;
                    CbScale = 90000f;
                    CbWindSkew = 3000f;
                    CbBottomOcclusion = 0.65f;
                    CbDensity = 1.35f;
                    CbOffsetXZ = new Vector2(6500f, 23500f);
                    ToweringIntensity = 0.58f;
                    ExtinctionScale = 9.2f;
                    FloorCloudy = 0.65f;
                    FloorVariationShade = 0.50f;
                    if (profile != null)
                    {
                        profile.CloudBase = 650f;
                        profile.CloudThickness = 1000f;
                        profile.Wind = new Vector4(0.906f, -0.423f, profile.Wind.z, profile.Wind.w);
                    }
                    break;
                case NnkWeatherPreset.SunsetAnvil:
                    CloudCoverage = 2.7f;
                    CbCoverage = 1.0f;
                    CbAnvil = 0.95f;
                    CbHeight = 7600f;
                    CbScale = 90000f;
                    CbWindSkew = 3000f;
                    CbBottomOcclusion = 0.65f;
                    CbDensity = 1.35f;
                    CbOffsetXZ = new Vector2(6500f, 23500f);
                    ToweringIntensity = 0.58f;
                    ExtinctionScale = 9.2f;
                    FloorCloudy = 0.65f;
                    FloorVariationShade = 0.50f;
                    if (profile != null)
                    {
                        profile.CloudBase = 650f;
                        profile.CloudThickness = 1000f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 7.5f;
                        profile.ManualSunAzimuthDegrees = 255f;
                        profile.Wind = new Vector4(0.906f, -0.423f, profile.Wind.z, profile.Wind.w);
                    }
                    break;
                case NnkWeatherPreset.StormySky:
                    CloudCoverage = 8.6f;
                    CbCoverage = 0.90f;
                    CbAnvil = 0.92f;
                    CbHeight = 7600f;
                    CbScale = 90000f;
                    CbWindSkew = 2800f;
                    CbBottomOcclusion = 0.78f;
                    CbDensity = 1.45f;
                    CbOffsetXZ = new Vector2(6500f, 23500f);
                    ToweringIntensity = 0.45f;
                    ExtinctionScale = 10.0f;
                    FloorCloudy = 0.86f;
                    FloorVariationShade = 0.72f;
                    if (profile != null) { profile.CloudBase = 620f; profile.CloudThickness = 1150f; }
                    break;
                case NnkWeatherPreset.BlueHour:
                    CloudCoverage = 2.5f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.65f;
                    ExtinctionScale = 8.4f;
                    EdgeCrispness = 0.58f;
                    NearDetailStrength = 0.58f;
                    SoftRimWidth = 0.42f;
                    BackdropTranslucency = 0.80f;
                    SkyBlueShadowTint = 0.78f;
                    FloorCloudy = 0.76f;
                    FloorVariationShade = 0.38f;
                    if (profile != null)
                    {
                        profile.CloudBase = 680f;
                        profile.CloudThickness = 1050f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -3.35f;
                        profile.ManualSunAzimuthDegrees = 250f;
                        profile.AirDensity = 1.06f;
                        profile.AerosolDensity = 0.52f;
                        profile.OzoneDensity = 2.15f;
                        profile.Exposure = 6.2f;
                        profile.TwilightAutoExposure = 0.88f;
                        profile.TwilightBlueClarity = 0.34f;
                        profile.AmbientIntensity = 1.52f;
                        profile.SunCloudIntensity = 1.35f;
                        profile.ApplyHighCloudPreset(CloudSkyHighCloudShape.Cirrus);
                        profile.HighCloudShapeMask = 1;
                        profile.HighCloudAltitude = 8200f;
                        profile.HighCloudCoverage = 0.34f;
                        profile.HighCloudOpacity = 0.12f;
                        profile.HighCloudFibers = 0.32f;
                        profile.HighCloudSoftness = 0.55f;
                        profile.HighCloudLightResponse = 0.78f;
                        profile.StarsEnabled = true;
                        profile.StarsAutomaticVisibility = true;
                        profile.StarIntensity = 1.10f;
                    }
                    break;
                case NnkWeatherPreset.AmberDusk:
                    CloudCoverage = 3.5f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.66f;
                    ExtinctionScale = 8.6f;
                    SoftRimWidth = 0.32f;
                    BackdropTranslucency = 0.72f;
                    FloorCloudy = 0.80f;
                    FloorVariationShade = 0.50f;
                    if (profile != null)
                    {
                        profile.CloudBase = 650f;
                        profile.CloudThickness = 1120f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 2.0f;
                        profile.ManualSunAzimuthDegrees = 250f;
                        profile.AirDensity = 1.00f;
                        profile.AerosolDensity = 1.48f;
                        profile.OzoneDensity = 0.84f;
                        profile.Exposure = 0.92f;
                        profile.TwilightAutoExposure = 0.76f;
                        profile.TwilightBlueClarity = 0.10f;
                        profile.AmbientIntensity = 0.96f;
                        profile.ForwardScattering = 0.76f;
                        profile.CloudLightShafts = 0.38f;
                        profile.ApplyHighCloudPreset(CloudSkyHighCloudShape.Cirrus);
                        profile.HighCloudShapeMask = 1;
                        profile.HighCloudAltitude = 7800f;
                        profile.HighCloudCoverage = 0.32f;
                        profile.HighCloudOpacity = 0.11f;
                        profile.HighCloudLightResponse = 0.68f;
                    }
                    break;
                case NnkWeatherPreset.CrimsonAfterglow:
                    // True Scarlet-Crimson Volumetric Fire-Clouds ("绯红火烧云"): High Chappuis ozone (2.55) strips 560nm yellow,
                    // while sun at -0.35 deg grazes 3D cumulus undersides & billows in blazing 630nm scarlet-crimson with glowing ruby rims!
                    CloudCoverage = 2.85f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.68f;
                    ExtinctionScale = 8.4f;
                    EdgeCrispness = 0.58f;
                    NearDetailStrength = 0.58f;
                    SoftRimWidth = 0.44f;
                    BackdropTranslucency = 0.86f;
                    FloorCloudy = 0.76f;
                    FloorVariationShade = 0.40f;
                    if (profile != null)
                    {
                        profile.CloudBase = 700f;
                        profile.CloudThickness = 1260f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -0.35f;
                        profile.ManualSunAzimuthDegrees = 250f;
                        profile.SunColor = new Color(1.00f, 0.74f, 0.80f);
                        profile.AirDensity = 1.10f;
                        profile.AerosolDensity = 0.66f;
                        profile.OzoneDensity = 2.55f;
                        profile.Exposure = 1.25f;
                        profile.TwilightAutoExposure = 0.84f;
                        profile.TwilightBlueClarity = 0.0f;
                        profile.AmbientIntensity = 1.36f;
                        profile.SunCloudIntensity = 1.72f;
                        profile.ForwardScattering = 0.76f;
                        profile.ApplyHighCloudPreset(CloudSkyHighCloudShape.Cirrus);
                        profile.HighCloudShapeMask = 1; // Silky scarlet Cirrus high canopy (zero cross-layer slice steps)
                        profile.HighCloudAltitude = 7400f;
                        profile.HighCloudThickness = 720f;
                        profile.HighCloudLayers = 32;
                        profile.HighCloudCoverage = 0.52f;
                        profile.HighCloudOpacity = 0.17f;
                        profile.HighCloudScale = 19500f;
                        profile.HighCloudFibers = 0.72f;
                        profile.HighCloudSoftness = 0.36f;
                        profile.HighCloudLayerScatter = 0f;
                        profile.HighCloudLightResponse = 0.72f;
                    }
                    break;
                case NnkWeatherPreset.BeltOfVenus:
                    CloudCoverage = 1.6f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.62f;
                    ExtinctionScale = 9.0f;
                    FloorCloudy = 0.75f;
                    FloorVariationShade = 0.46f;
                    if (profile != null)
                    {
                        profile.CloudBase = 720f;
                        profile.CloudThickness = 940f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -1.85f;
                        profile.ManualSunAzimuthDegrees = 250f;
                        profile.AirDensity = 1.18f;
                        profile.AerosolDensity = 0.38f;
                        profile.OzoneDensity = 1.45f;
                        profile.Exposure = 3.1f;
                        profile.TwilightAutoExposure = 0.88f;
                        profile.TwilightBlueClarity = 0.25f;
                        profile.AmbientIntensity = 1.22f;
                        profile.HighClouds = false;
                        profile.HighCloudShapeMask = 0;
                    }
                    break;
                case NnkWeatherPreset.GoldenDawn:
                    CloudCoverage = 3.0f;
                    CbCoverage = 0f;
                    TwoLayers = true;
                    LayerGapRatio = 1.22f;
                    Layer2CoverageScale = 0.62f;
                    ToweringIntensity = 0.60f;
                    ExtinctionScale = 9.2f;
                    FloorCloudy = 0.78f;
                    FloorVariationShade = 0.50f;
                    if (profile != null)
                    {
                        profile.CloudBase = 640f;
                        profile.CloudThickness = 1040f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 1.4f;
                        profile.ManualSunAzimuthDegrees = 72f;
                        profile.AirDensity = 0.98f;
                        profile.AerosolDensity = 0.68f;
                        profile.OzoneDensity = 1.28f;
                        profile.Exposure = 0.92f;
                        profile.TwilightAutoExposure = 0.76f;
                        profile.TwilightBlueClarity = 0.15f;
                        profile.AmbientIntensity = 0.96f;
                        profile.ForwardScattering = 0.74f;
                        profile.ApplyHighCloudPreset(CloudSkyHighCloudShape.Cirrus);
                        profile.HighCloudShapeMask = 1;
                        profile.HighCloudAltitude = 7800f;
                        profile.HighCloudCoverage = 0.36f;
                        profile.HighCloudOpacity = 0.13f;
                        profile.HighCloudLightResponse = 0.75f;
                    }
                    break;
                case NnkWeatherPreset.ClearBlueHour:
                    // Photo 2 (Links Cherry Blossom Tree): Pure, crystal-clear cerulean-cobalt sky dome to glowing ice-blue horizon with soft pale-blue wisps
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 1.15f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.34f;
                    ExtinctionScale = 3.8f;
                    FloorCloudy = 0.70f;
                    FloorVariationShade = 0.24f;
                    WispyEdgeAmount = 0.58f;
                    if (profile != null)
                    {
                        profile.CloudBase = 880f;
                        profile.CloudThickness = 680f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -2.75f;
                        profile.ManualSunAzimuthDegrees = 138f;
                        profile.SunIntensity = 18.5f;
                        profile.SunColor = new Color(0.24f, 0.84f, 1.00f);
                        profile.CloudTint = new Color(0.95f, 0.98f, 1.00f);
                        profile.AirDensity = 1.18f;
                        profile.AerosolDensity = 0.36f;
                        profile.OzoneDensity = 1.95f;
                        profile.Exposure = 8.6f;
                        profile.TwilightAutoExposure = 0.96f;
                        profile.TwilightBlueClarity = 1.00f;
                        profile.AmbientIntensity = 1.95f;
                        profile.SunCloudIntensity = 1.20f;
                        profile.AerialPerspective = 1.25f;
                    }
                    break;
                case NnkWeatherPreset.SummerCloudBlueHour:
                    // Photos 4 & 5 (Kamakura Sea / Bay Blue Hour): Layered marine stratocumulus in clean slate-cobalt with bright glowing ice-cyan sky rifts
                    MainCloudMode = NnkMainCloudMode.UdsPlusSkyCreator;
                    ScHybridAmount = 0.65f;
                    ScLayerWeights = new Vector3(0.28f, 1.15f, 0.62f);
                    CloudCoverage = 3.55f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.34f;
                    ExtinctionScale = 8.5f;
                    FloorCloudy = 0.76f;
                    FloorVariationShade = 0.44f;
                    if (profile != null)
                    {
                        profile.CloudBase = 720f;
                        profile.CloudThickness = 940f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -2.75f;
                        profile.ManualSunAzimuthDegrees = 158f;
                        profile.SunIntensity = 23.5f;
                        profile.SunColor = new Color(0.26f, 0.95f, 1.00f);
                        profile.CloudTint = new Color(0.86f, 0.95f, 1.00f);
                        profile.AirDensity = 1.15f;
                        profile.AerosolDensity = 0.44f;
                        profile.OzoneDensity = 1.90f;
                        profile.Exposure = 11.4f;
                        profile.TwilightAutoExposure = 0.96f;
                        profile.TwilightBlueClarity = 1.00f;
                        profile.AmbientIntensity = 0.42f;
                        profile.SunCloudIntensity = 1.15f;
                        profile.AerialPerspective = 1.22f;
                        profile.HighClouds = false;
                        profile.HighCloudShapeMask = 0;
                    }
                    break;
                case NnkWeatherPreset.PeachCoralSunset:
                    // Photo 1 (Links Cherry Blossom Island Sunset): Warm misty salmon-peach-coral sky dome + soft glowing pearl sun disc
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 0.45f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.34f;
                    ExtinctionScale = 5.5f;
                    FloorCloudy = 0.68f;
                    FloorVariationShade = 0.34f;
                    if (profile != null)
                    {
                        profile.CloudBase = 950f;
                        profile.CloudThickness = 660f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 3.10f;
                        profile.ManualSunAzimuthDegrees = 248f;
                        profile.SunAngularRadius = 0.42f;
                        profile.SunIntensity = 4.5f;
                        profile.SunColor = new Color(1.00f, 0.42f, 0.34f);
                        profile.CloudTint = new Color(1.00f, 0.92f, 0.90f);
                        profile.AirDensity = 0.28f;
                        profile.AerosolDensity = 4.50f;
                        profile.OzoneDensity = 1.10f;
                        profile.Exposure = 0.92f;
                        profile.TwilightAutoExposure = 0.60f;
                        profile.TwilightBlueClarity = 0.0f;
                        profile.AmbientIntensity = 0.92f;
                        profile.AerialPerspective = 1.55f;
                    }
                    break;
                case NnkWeatherPreset.MoonlitCloudSea:
                    // UDS-style Silver-Lining Moonlit Cloud Sea + HYG 7.5-mag Real Constellations + Soft Milky Way
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 3.2f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.58f;
                    ExtinctionScale = 8.4f;
                    FloorCloudy = 0.76f;
                    FloorVariationShade = 0.44f;
                    if (profile != null)
                    {
                        profile.CloudBase = 680f;
                        profile.CloudThickness = 1040f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -26f;
                        profile.ManualSunAzimuthDegrees = 70f;
                        CloudSkyRealSkyAssets.EnsureNightSkyDefaults(profile, enableMoon: true);
                        profile.MoonElevation = 24f;
                        profile.MoonAzimuth = 246f;
                        profile.MoonAngularRadius = 0.52f;
                        profile.MoonPhaseFromSun = false;
                        profile.MoonPhaseAngle = 16f;
                        profile.MoonColor = new Color(0.74f, 0.86f, 1.00f);
                        profile.MoonIntensity = 0.075f;
                        profile.MoonDiskIntensity = 3.4f;
                        profile.MoonCloudIntensity = 1.85f;
                        profile.StarIntensity = 1.15f;
                        profile.GalaxyIntensity = 1.10f;
                        profile.StarCloudIntensity = 0.95f;
                        profile.Exposure = 0.62f;
                        profile.TwilightAutoExposure = 0.88f;
                        profile.TwilightBlueClarity = 0.55f;
                        profile.AmbientIntensity = 0.58f;
                        profile.ForwardScattering = 0.72f;
                        profile.AerialPerspective = 1.05f;
                    }
                    break;
                case NnkWeatherPreset.MilkyWayCloudNight:
                    // Moonless Starry Milky Way Night (Astronomical J2000 Summer Galactic Core + Real Constellations Dyeing Clouds)
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 2.15f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.52f;
                    ExtinctionScale = 7.8f;
                    FloorCloudy = 0.74f;
                    FloorVariationShade = 0.40f;
                    if (profile != null)
                    {
                        profile.CloudBase = 720f;
                        profile.CloudThickness = 960f;
                        profile.SunMode = CloudSkySunMode.Astronomical;
                        profile.CalendarYear = 2026;
                        profile.CalendarMonth = 7;
                        profile.CalendarDay = 15;
                        profile.SolarTimeHours = 22.4f;
                        profile.UtcOffsetHours = 9f;
                        profile.Latitude = 35f;
                        profile.Longitude = 135f;
                        profile.WorldNorthDegrees = 0f;
                        CloudSkyRealSkyAssets.EnsureNightSkyDefaults(profile, enableMoon: false);
                        profile.StarIntensity = 1.35f;
                        profile.GalaxyIntensity = 1.65f;
                        profile.StarCloudIntensity = 2.40f;
                        profile.Exposure = 0.96f;
                        profile.TwilightAutoExposure = 0.92f;
                        profile.TwilightBlueClarity = 0.55f;
                        profile.AmbientIntensity = 1.35f;
                        profile.AerialPerspective = 1.05f;
                    }
                    break;
                case NnkWeatherPreset.LakesideAiryCumulus:
                    // VRChat Lakeside Reference Cumulus: Giant coalesced looming mountain massifs, feathery translucent outer rim,
                    // luminous periwinkle sky-blue bellies, and soft silver-blue backlit crepuscular glow!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 2.45f;
                    CbCoverage = 0f;
                    FormationScale = 24000f;
                    OffsetMeters = new Vector3(-2250f, 0f, -5550f);
                    NoiseScaleMeters = new Vector3(1460f, 1020f, 1460f);
                    MacroScale = 1.75f;
                    MacroVariation = 0.30f;
                    ToweringIntensity = 0.88f;
                    Erosion = 0.92f;
                    ErosionPower = 2.55f;
                    HighFrequency = 0.145f;
                    HighFrequencyDistortion = 0.19f;
                    BottomSmoothHeight = 0.11f;
                    EdgeCrispness = 0.44f;
                    NearDetailStrength = 0.46f;
                    WispyEdgeAmount = 0.24f;
                    TopCohesion = 0.88f;
                    ExtinctionScale = 8.1f;
                    SoftRimWidth = 0.80f;
                    BackdropTranslucency = 0.94f;
                    SkyBlueShadowTint = 0.94f;
                    BillowPlumpness = 0.68f;
                    ClusterGrouping = 0.88f;
                    ClusterScaleMeters = 34000f;
                    CoreSolidness = 0.82f;
                    PhiFwdIntensity = 0.82f;
                    PhiFwdCompress = 0.56f;
                    FloorCloudy = 0.68f;
                    FloorVariationShade = 0.30f;
                    if (profile != null)
                    {
                        profile.CloudBase = 760f;
                        profile.CloudThickness = 2650f;
                        profile.AmbientIntensity = 1.06f;
                        profile.SunCloudIntensity = 1.36f;
                        profile.ForwardScattering = 0.78f;
                        profile.CloudLightShafts = 0.34f;
                        profile.AerialPerspective = 0.92f;
                    }
                    break;
                case NnkWeatherPreset.GrandSummerCumulus:
                    // Godot-RealisticEnvironments (2.6km towering summer cumulus + 20km weather) + light Sky Creator Cumulus crown fusion:
                    // Majestic sunlit white cauliflower cumulus mountains over vivid cerulean summer sky (zero flat overcast ceiling!)
                    MainCloudMode = NnkMainCloudMode.UdsPlusSkyCreator;
                    ScHybridAmount = 0.22f;
                    ScShapeScale = 8400f;
                    ScLayerWeights = new Vector3(0.0f, 0.16f, 0.92f);
                    CloudCoverage = 2.65f;
                    CbCoverage = 0f;
                    FormationScale = 23500f;
                    OffsetMeters = new Vector3(3800f, 0f, 2400f);
                    NoiseScaleMeters = new Vector3(1560f, 1100f, 1560f);
                    MacroScale = 1.46f;
                    MacroVariation = 0.28f;
                    ToweringIntensity = 0.86f;
                    Erosion = 1.05f;
                    ErosionPower = 2.65f;
                    HighFrequency = 0.175f;
                    HighFrequencyDistortion = 0.20f;
                    BottomSmoothHeight = 0.10f;
                    EdgeCrispness = 0.48f;
                    NearDetailStrength = 0.50f;
                    WispyEdgeAmount = 0.26f;
                    TopCohesion = 0.82f;
                    ExtinctionScale = 8.4f;
                    SoftRimWidth = 0.64f;
                    BackdropTranslucency = 0.86f;
                    SkyBlueShadowTint = 0.84f;
                    BillowPlumpness = 0.56f;
                    ClusterGrouping = 0.72f;
                    ClusterScaleMeters = 38000f;
                    CoreSolidness = 0.68f;
                    PhiFwdIntensity = 0.80f;
                    PhiFwdCompress = 0.58f;
                    FloorCloudy = 0.70f;
                    FloorVariationShade = 0.34f;
                    if (profile != null)
                    {
                        profile.CloudBase = 960f;
                        profile.CloudThickness = 2550f;
                        profile.AmbientIntensity = 0.88f;
                        profile.SunCloudIntensity = 1.30f;
                        profile.ForwardScattering = 0.76f;
                        profile.CloudLightShafts = 0.28f;
                        profile.AerialPerspective = 0.94f;
                    }
                    break;
                case NnkWeatherPreset.MeteorShowerNight:
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 1.35f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.48f;
                    ExtinctionScale = 7.4f;
                    FloorCloudy = 0.72f;
                    FloorVariationShade = 0.36f;
                    if (profile != null)
                    {
                        profile.CloudBase = 760f;
                        profile.CloudThickness = 920f;
                        profile.SunMode = CloudSkySunMode.Astronomical;
                        profile.CalendarYear = 2026;
                        profile.CalendarMonth = 8;
                        profile.CalendarDay = 13;
                        profile.SolarTimeHours = 1.2f;
                        profile.UtcOffsetHours = 9f;
                        profile.Latitude = 35f;
                        profile.Longitude = 135f;
                        profile.WorldNorthDegrees = 0f;
                        CloudSkyRealSkyAssets.EnsureNightSkyDefaults(profile, enableMoon: false);
                        profile.StarIntensity = 1.40f;
                        profile.GalaxyIntensity = 1.55f;
                        profile.StarCloudIntensity = 1.45f;
                        profile.Exposure = 0.92f;
                        profile.TwilightAutoExposure = 0.90f;
                        profile.TwilightBlueClarity = 0.45f;
                        profile.AmbientIntensity = 0.88f;
                        profile.AerialPerspective = 1.00f;
                        profile.MeteorShowerEnabled = true;
                        profile.MeteorRadiantElevation = 42f;
                        profile.MeteorRadiantAzimuth = 62f;
                        profile.MeteorRate = 4.2f;
                        profile.MeteorBrightness = 1.35f;
                        profile.MeteorFireballRatio = 0.40f;
                    }
                    break;
                case NnkWeatherPreset.NoctilucentBlueHour:
                    // 1. 82km 极夜蓝调夜光云 (Polar Mesospheric Noctilucent Clouds): Sweeping horizontal electric ice-cyan silk waves over sapphire-amber twilight!
                    CloudCoverage = 1.15f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.55f;
                    ExtinctionScale = 8.6f;
                    SoftRimWidth = 0.38f;
                    SkyBlueShadowTint = 0.68f;
                    if (profile != null)
                    {
                        profile.CloudBase = 680f;
                        profile.CloudThickness = 920f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -3.85f;
                        profile.ManualSunAzimuthDegrees = 250f;
                        profile.AirDensity = 1.04f;
                        profile.AerosolDensity = 0.46f;
                        profile.OzoneDensity = 2.45f;
                        profile.Exposure = 1.62f;
                        profile.TwilightAutoExposure = 0.88f;
                        profile.TwilightBlueClarity = 0.72f;
                        profile.AmbientIntensity = 1.38f;
                        profile.StarsEnabled = true;
                        profile.StarsAutomaticVisibility = true;
                        profile.StarIntensity = 1.25f;
                        profile.ApplyHighCloudPreset(CloudSkyHighCloudShape.Noctilucent);
                        profile.HighCloudShapeMask = 8; // Noctilucent 82km bit (1 << 3)
                        profile.HighCloudCoverage = 0.78f;
                        profile.HighCloudOpacity = 0.88f;
                    }
                    break;
                case NnkWeatherPreset.MammatusSunsetAnvil:
                    // 2. 金霞乳状砧状云 (Anvil Underside Mammatus): Solid overhanging storm anvil with bold golden-lit downward-sagging Mammatus pouches!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 0.35f;
                    CbCoverage = 1.0f;
                    CbAnvil = 0.96f;
                    CbHeight = 8200f;
                    CbScale = 86000f;
                    CbWindSkew = 3800f;
                    CbBottomOcclusion = 0.22f;
                    CbDensity = 2.45f;
                    CbMammatus = 1.0f;
                    CbOffsetXZ = new Vector2(4200f, 14000f);
                    Erosion = 0.72f;
                    NearDetailStrength = 0.18f;
                    ToweringIntensity = 0.45f;
                    ExtinctionScale = 9.6f;
                    if (profile != null)
                    {
                        profile.CloudBase = 740f;
                        profile.CloudThickness = 820f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 3.8f;
                        profile.ManualSunAzimuthDegrees = 252f;
                        profile.OzoneDensity = 1.55f;
                        profile.AerosolDensity = 1.05f;
                        profile.Exposure = 0.98f;
                        profile.SunCloudIntensity = 1.72f;
                        profile.AmbientIntensity = 1.08f;
                        profile.Wind = new Vector4(0.88f, -0.47f, profile.Wind.z, profile.Wind.w);
                    }
                    break;
                case NnkWeatherPreset.SummerCongestusCastle:
                    // 3. 夏日浓积云城堡 (Colossal Broad-Shouldered Cumulus Congestus Massif): Stage 3C hero peak widened +42% into an imposing 5.8km summer fortress!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 2.66f;
                    CbCoverage = 0f;
                    CongestusTurrets = 1.00f;
                    FormationScale = 31000f;
                    OffsetMeters = new Vector3(-480f, 0f, -10900f);
                    NoiseScaleMeters = new Vector3(1680f, 1040f, 1680f);
                    MacroScale = 1.66f;
                    MacroVariation = 0.28f;
                    ToweringIntensity = 1.00f;
                    Erosion = 1.06f;
                    ErosionPower = 2.68f;
                    HighFrequency = 0.21f;
                    HighFrequencyDistortion = 0.20f;
                    BottomSmoothHeight = 0.09f;
                    EdgeCrispness = 0.78f;
                    NearDetailStrength = 0.72f;
                    WispyEdgeAmount = 0.14f;
                    TopCohesion = 0.72f;
                    ExtinctionScale = 9.8f;
                    SoftRimWidth = 0.16f;
                    BackdropTranslucency = 0.68f;
                    SkyBlueShadowTint = 0.80f;
                    BillowPlumpness = 0.20f;
                    ClusterGrouping = 0.84f;
                    ClusterScaleMeters = 44000f;
                    CoreSolidness = 0.88f;
                    PhiFwdIntensity = 0.84f;
                    PhiFwdCompress = 0.56f;
                    FloorCloudy = 0.70f;
                    FloorVariationShade = 0.34f;
                    if (profile != null)
                    {
                        profile.CloudBase = 680f;
                        profile.CloudThickness = 5100f;
                        profile.ViewSamples = Mathf.Max(profile.ViewSamples, 160);
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 36f;
                        profile.ManualSunAzimuthDegrees = 62f;
                        profile.Exposure = 0.79f;
                        profile.AmbientIntensity = 0.92f;
                        profile.SunCloudIntensity = 1.38f;
                        profile.ForwardScattering = 0.76f;
                        profile.CloudLightShafts = 0.30f;
                    }
                    break;
                case NnkWeatherPreset.DarkNimbostratusPannus:
                    // 6. 黑云压城碎雨云 (Nimbostratus + Pannus / Fractus + Virga): Cross-lit slate storm bellies + stark low charcoal scud + rain curtains!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 6.35f;
                    CbCoverage = 0f;
                    NimboPannus = 1.0f;
                    FormationScale = 16500f;
                    ToweringIntensity = 0.32f;
                    OvercastTurbulence = 1.35f;
                    BottomCurlIntensity = 0.32f;
                    ExtinctionScale = 11.4f;
                    FloorCloudy = 0.92f;
                    FloorVariationShade = 0.82f;
                    PhiFwdIntensity = 0.52f;
                    PhiFwdCompress = 0.68f;
                    if (profile != null)
                    {
                        profile.CloudBase = 360f;
                        profile.CloudThickness = 2550f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 19f;
                        profile.ManualSunAzimuthDegrees = 98f;
                        profile.AirDensity = 1.06f;
                        profile.AerosolDensity = 0.68f;
                        profile.Exposure = 0.88f;
                        profile.AmbientIntensity = 0.80f;
                        profile.SunCloudIntensity = 1.18f;
                        profile.AerialPerspective = 1.05f;
                    }
                    break;
                case NnkWeatherPreset.ThunderstormDownpour:
                    // 阴雨雷暴 · 远景雨幡 (Moody Slate Storm Deck + Volumetric Cloud Lightning + Forked Bolt + Horizon Virga; pairs with CloudRain)
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 7.15f;
                    CbCoverage = 0f;
                    NimboPannus = 0.88f;
                    FormationScale = 17500f;
                    ToweringIntensity = 0.42f;
                    OvercastTurbulence = 1.28f;
                    BottomCurlIntensity = 0.30f;
                    ExtinctionScale = 10.4f;
                    FloorCloudy = 0.90f;
                    FloorVariationShade = 0.72f;
                    SkyBlueShadowTint = 0.46f;
                    PhiFwdIntensity = 0.60f;
                    PhiFwdCompress = 0.64f;
                    if (profile != null)
                    {
                        profile.CloudBase = 480f;
                        profile.CloudThickness = 2250f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 14.5f;
                        profile.ManualSunAzimuthDegrees = 195f;
                        profile.CloudTint = new Color(0.84f, 0.90f, 0.98f);
                        profile.AerosolDensity = 1.95f;
                        profile.OzoneDensity = 1.35f;
                        profile.Exposure = 0.92f;
                        profile.AmbientIntensity = 0.88f;
                        profile.SunCloudIntensity = 0.96f;
                        profile.Wind = new Vector4(0.85f, 0.52f, 20f, 1.3f);
                        profile.LightningEnabled = true;
                        profile.LightningIntensity = 2.15f;
                        profile.LightningFrequency = 0.55f;
                        profile.LightningBoltAmount = 0.92f;
                        profile.LightningRadiusMeters = 3900f;
                        profile.LightningColor = new Color(0.58f, 0.74f, 1.00f);
                        profile.RainIntensity = 1f;
                        profile.VirgaIntensity = 0.82f;
                        profile.PrecipWindTilt = 0.44f;
                        profile.HeightFogDensity = 0.14f;
                        profile.HeightFogFalloff = 125f;
                        profile.HeightFogValleyBillow = 0.38f;
                        profile.HeightFogTint = new Color(0.66f, 0.75f, 0.88f);
                    }
                    break;
                case NnkWeatherPreset.MistyRainShowers:
                    // 阴雨层云 · 远景雨幡 (Moody Rain Cloud Deck + Distant Cloud-Base Virga Curtains; pairs with CloudRain)
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 5.45f;
                    CbCoverage = 0f;
                    NimboPannus = 0.55f;
                    FormationScale = 18500f;
                    ToweringIntensity = 0.46f;
                    OvercastTurbulence = 1.05f;
                    BottomCurlIntensity = 0.20f;
                    ExtinctionScale = 9.8f;
                    FloorCloudy = 0.84f;
                    FloorVariationShade = 0.68f;
                    SkyBlueShadowTint = 0.52f;
                    if (profile != null)
                    {
                        profile.CloudBase = 560f;
                        profile.CloudThickness = 1550f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 14f;
                        profile.ManualSunAzimuthDegrees = 175f;
                        profile.AerosolDensity = 1.75f;
                        profile.Exposure = 0.86f;
                        profile.AmbientIntensity = 0.88f;
                        profile.SunCloudIntensity = 1.08f;
                        profile.Wind = new Vector4(0.82f, 0.57f, 14f, 1.0f);
                        profile.RainIntensity = 0.35f;
                        profile.VirgaIntensity = 0.72f;
                        profile.PrecipWindTilt = 0.36f;
                    }
                    break;
                case NnkWeatherPreset.WinterSnowfall:
                    // 寒冬铅灰雪云天 (Soft Pale-Silver Winter Overcast + Distant Snow Virga + Horizon Snow Mist; pairs with CloudSnow)
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 7.45f;
                    CbCoverage = 0f;
                    FormationScale = 20000f;
                    ToweringIntensity = 0.22f;
                    OvercastTurbulence = 0.65f;
                    ExtinctionScale = 7.8f;
                    SoftRimWidth = 0.65f;
                    BackdropTranslucency = 0.85f;
                    SkyBlueShadowTint = 0.86f;
                    BillowPlumpness = 0.58f;
                    FloorCloudy = 0.76f;
                    FloorVariationShade = 0.36f;
                    if (profile != null)
                    {
                        profile.CloudBase = 580f;
                        profile.CloudThickness = 1150f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 17f;
                        profile.ManualSunAzimuthDegrees = 162f;
                        profile.CloudTint = new Color(0.95f, 0.97f, 1.00f);
                        profile.AirDensity = 1.05f;
                        profile.AerosolDensity = 2.10f;
                        profile.OzoneDensity = 1.25f;
                        profile.Exposure = 0.94f;
                        profile.AmbientIntensity = 1.24f;
                        profile.SunCloudIntensity = 1.12f;
                        profile.Wind = new Vector4(0.76f, 0.65f, 8.5f, 0.8f);
                        profile.SnowIntensity = 0.8f;
                        profile.VirgaIntensity = 0.68f;
                        profile.PrecipWindTilt = 0.26f;
                        profile.HeightFogDensity = 0.22f;
                        profile.HeightFogFalloff = 155f;
                        profile.HeightFogValleyBillow = 0.35f;
                        profile.HeightFogTint = new Color(0.88f, 0.92f, 0.98f);
                    }
                    break;
                case NnkWeatherPreset.SunshowerDoubleRainbow:
                    // 雨收初晴双彩虹: Dark receding storm clouds ahead + golden sun behind camera + automatic double rainbow!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 4.65f;
                    CbCoverage = 0f;
                    NimboPannus = 0.45f;
                    FormationScale = 18500f;
                    ToweringIntensity = 0.58f;
                    OvercastTurbulence = 0.95f;
                    ExtinctionScale = 10.2f;
                    FloorCloudy = 0.82f;
                    FloorVariationShade = 0.62f;
                    SkyBlueShadowTint = 0.48f;
                    if (profile != null)
                    {
                        profile.CloudBase = 580f;
                        profile.CloudThickness = 1750f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 17.5f;
                        profile.ManualSunAzimuthDegrees = 192f;
                        profile.AerosolDensity = 1.35f;
                        profile.Exposure = 0.82f;
                        profile.AmbientIntensity = 0.90f;
                        profile.SunCloudIntensity = 1.28f;
                        profile.RainIntensity = 0.2f;
                        profile.VirgaIntensity = 0.62f;
                        profile.RainbowAutoCoupling = 1.35f;
                    }
                    break;
                case NnkWeatherPreset.MorningValleyFogSea:
                    // 晨曦山谷翻涌云海雾: Low golden morning sun + 3D wind-drifted valley cloud-sea mist + light cumulus above!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 2.15f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.64f;
                    ExtinctionScale = 8.8f;
                    SoftRimWidth = 0.28f;
                    BackdropTranslucency = 0.65f;
                    if (profile != null)
                    {
                        profile.CloudBase = 1150f;
                        profile.CloudThickness = 1280f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 10.5f;
                        profile.ManualSunAzimuthDegrees = 18f;
                        profile.AerosolDensity = 1.35f;
                        profile.Exposure = 0.84f;
                        profile.AmbientIntensity = 1.05f;
                        profile.SunCloudIntensity = 1.35f;
                        profile.HeightFogDensity = 0.92f;
                        profile.HeightFogFalloff = 11.5f;
                        profile.HeightFogBaseAltitude = -2.5f;
                        profile.HeightFogValleyBillow = 0.88f;
                        profile.HeightFogTint = new Color(0.96f, 0.94f, 0.90f);
                    }
                    break;
                case NnkWeatherPreset.MoonHaloCirrusNight:
                    // 高云彩边月华与 22° 冰晶月晕夜: Full moon shining through translucent Cirrus/Altocumulus + Corona + 22° Halo!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 0.85f;
                    CbCoverage = 0f;
                    ExtinctionScale = 8.2f;
                    if (profile != null)
                    {
                        profile.CloudBase = 780f;
                        profile.CloudThickness = 880f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = -28f;
                        profile.ManualSunAzimuthDegrees = 70f;
                        CloudSkyRealSkyAssets.EnsureNightSkyDefaults(profile, enableMoon: true);
                        profile.MoonElevation = 25f;
                        profile.MoonAzimuth = 185f;
                        profile.MoonAngularRadius = 0.44f;
                        profile.MoonPhaseFromSun = false;
                        profile.MoonPhaseAngle = 8f;
                        profile.MoonColor = new Color(0.82f, 0.90f, 1.00f);
                        profile.MoonIntensity = 0.085f;
                        profile.MoonDiskIntensity = 5.2f;
                        profile.MoonCloudIntensity = 2.15f;
                        profile.ApplyHighCloudPreset(CloudSkyHighCloudShape.Cirrus);
                        profile.HighCloudShapeMask = 1;
                        profile.HighCloudCoverage = 0.66f;
                        profile.HighCloudOpacity = 0.24f;
                        profile.LunarOpticsEnabled = true;
                        profile.LunarCoronaIntensity = 1.25f;
                        profile.LunarHalo22Intensity = 1.18f;
                        profile.LunarCoronaRadiusScale = 1.05f;
                        profile.Exposure = 0.68f;
                        profile.TwilightAutoExposure = 0.88f;
                    }
                    break;
                case NnkWeatherPreset.SunsetJetContrails:
                    // 晚霞余晖高空航迹云: Golden-coral dusk sky + 3 high-altitude 9.5km sunlit twin-vortex-to-cirrus contrails!
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 1.55f;
                    CbCoverage = 0f;
                    ToweringIntensity = 0.56f;
                    ExtinctionScale = 8.6f;
                    SoftRimWidth = 0.26f;
                    BackdropTranslucency = 0.62f;
                    if (profile != null)
                    {
                        profile.CloudBase = 880f;
                        profile.CloudThickness = 1050f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 1.6f;
                        profile.ManualSunAzimuthDegrees = 202f;
                        profile.AirDensity = 1.08f;
                        profile.AerosolDensity = 1.15f;
                        profile.OzoneDensity = 1.85f;
                        profile.Exposure = 0.92f;
                        profile.TwilightAutoExposure = 0.82f;
                        profile.TwilightBlueClarity = 0.25f;
                        profile.AmbientIntensity = 1.08f;
                        profile.SunCloudIntensity = 1.45f;
                        profile.ApplyHighCloudPreset(CloudSkyHighCloudShape.Cirrus);
                        profile.HighCloudShapeMask = 1;
                        profile.HighCloudCoverage = 0.34f;
                        profile.HighCloudOpacity = 0.18f;
                        profile.ContrailIntensity = 1.55f;
                        profile.ContrailCount = 2;
                        profile.ContrailSpread = 0.72f;
                        profile.ContrailHeading = 196f;
                    }
                    break;
                case NnkWeatherPreset.WinterBlizzardWhiteout:
                    // 寒潮浓雾雪云天: Dense winter cloud deck + cold low-altitude atmospheric mist (pairs with CloudSnow)
                    MainCloudMode = NnkMainCloudMode.UdsV11;
                    CloudCoverage = 5.35f;
                    CbCoverage = 0f;
                    FormationScale = 19000f;
                    ToweringIntensity = 0.36f;
                    OvercastTurbulence = 0.92f;
                    ExtinctionScale = 9.2f;
                    SoftRimWidth = 0.55f;
                    SkyBlueShadowTint = 0.82f;
                    if (profile != null)
                    {
                        profile.CloudBase = 520f;
                        profile.CloudThickness = 1450f;
                        profile.SunMode = CloudSkySunMode.Manual;
                        profile.ManualSunElevationDegrees = 12.5f;
                        profile.ManualSunAzimuthDegrees = 104f;
                        profile.AerosolDensity = 1.45f;
                        profile.Exposure = 0.84f;
                        profile.AmbientIntensity = 1.02f;
                        profile.SunCloudIntensity = 1.16f;
                        profile.Wind = new Vector4(0.88f, 0.48f, 18.5f, 1.1f);
                        profile.SnowIntensity = 1f;
                        profile.VirgaIntensity = 0.68f;
                        profile.PrecipWindTilt = 0.62f;
                        profile.HeightFogDensity = 0.18f;
                        profile.HeightFogFalloff = 75f;
                        profile.HeightFogBaseAltitude = -3f;
                    }
                    break;
            }
            CloudDensity = GetEffectiveInternalDensity();
        }

        public void PlaceSupercellInFrontOf(Vector3 worldPos, Vector3 forward, CloudSkyProfile profile, float distanceMeters = 24000f)
        {
            Vector2 flatFwd = new Vector2(forward.x, forward.z);
            if (flatFwd.sqrMagnitude < 1e-4f) flatFwd = Vector2.up;
            flatFwd.Normalize();
            Vector2 rightXZ = new Vector2(flatFwd.y, -flatFwd.x);
            CbOffsetXZ = new Vector2(worldPos.x, worldPos.z) + flatFwd * distanceMeters - rightXZ * 3600f;
            if (profile != null)
            {
                profile.Wind = new Vector4(rightXZ.x, rightXZ.y, profile.Wind.z, profile.Wind.w);
                profile.CloudBase = Mathf.Max(profile.CloudBase, 650f);
            }
            if (CbCoverage < 0.1f)
            {
                CbCoverage = 1.0f;
                CbAnvil = 0.95f;
                CbHeight = 7600f;
                CbScale = 90000f;
                CbWindSkew = 3000f;
                CbBottomOcclusion = 0.65f;
                CbDensity = 1.35f;
            }
        }
    }

    // NNK-Cloud V11 净室体积云贴图资源容器
    public sealed class CloudSkyUdsClouds : ScriptableObject
    {
        public const int CurrentCleanRoomNoiseVersion = 15;
        public const int CurrentHighCloudAtlasVersion = 7;
        public const string Keyword = "_CLOUDSKY_UDS_NATIVE";
        public const string AssetTag = "CloudSkyUdsSource";
        public const string SourcePath = NNKCloudTextureBakerConfig.DefaultSourcesPath;
        public const string LegacySourcePath = "Assets/CloudSky/Profiles/UdsNative/UdsSources.asset";

        public Texture3D Formation;
        public Texture3D Cells;
        public Texture3D ScShape;
        public Texture2D Profile;
        public Texture2D OvercastTurbulence;
        public Texture2D SupercellCurl;
        public Texture2D HighClouds;
        public Texture2D CloudPaint;
        public NNKCloudProfileAsset ProfileData;
        public bool IsV11CleanRoom = true;
        public int BakedNoiseVersion = 0;
        public int BakedHighCloudVersion = 0;
        public string SourceReceipt;

        public bool IsComplete => Formation != null && Cells != null && Profile != null;

        public static bool IsEnabled(Material material)
        {
            return material != null && material.HasProperty("_UdsShape")
                && (material.HasProperty("_CloudShapeMask") && material.GetFloat("_CloudShapeMask") >= 0f
                    ? (Mathf.RoundToInt(material.GetFloat("_CloudShapeMask")) & CloudSkyProfile.UdsCloudMask) != 0
                    : Mathf.RoundToInt(material.GetFloat("_CloudShape")) == 13)
                && material.GetTexture("_UdsFormationTex") != null
                && material.GetTexture("_UdsCellsTex") != null
                && material.GetTexture("_UdsProfileTex") != null;
        }

        public static bool HasActiveClouds(Material material)
        {
            if (!IsEnabled(material)) return false;
            float formW = material.HasProperty("_UdsFormation") ? material.GetVector("_UdsFormation").w : 0f;
            float dayCutoff = formW > 0.5f ? -0.199f : 0.00001f;
            if (material.GetVector("_UdsShape").x > dayCutoff) return true;
            if (material.HasProperty("_NnkCbGeo") && material.GetVector("_NnkCbGeo").x > 0.002f) return true;
            if (material.HasProperty("_NnkDetailExtra") && material.GetVector("_NnkDetailExtra").w > 0.5f) return true;
            return false;
        }

        public static void Apply(CloudSkyProfile profile, Material material)
        {
            if ((profile.EnabledCloudShapes & CloudSkyProfile.UdsCloudMask) == 0)
                return;
            var assets = profile.UdsCloudAssets;
            if (assets == null || !assets.IsComplete)
                assets = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
            if (assets == null || !assets.IsComplete)
                throw new InvalidOperationException("NNK-Cloud V11 体积云缺少 Formation / 3DCells / Profile 贴图资产。");

            var s = profile.UdsSettings ?? new CloudSkyUdsSettings();
            material.SetFloat("_CloudBodyEnabled", 0f);
            material.SetFloat("_ReferenceCloudsEnabled", 0f);

            material.SetTexture("_UdsFormationTex", assets.Formation);
            material.SetTexture("_UdsCellsTex", assets.Cells);
            if (material.HasProperty("_NnkScShapeTex"))
                material.SetTexture("_NnkScShapeTex", assets.ScShape != null ? assets.ScShape : assets.Cells);
            material.SetTexture("_UdsProfileTex", assets.Profile);
            if (material.HasProperty("_NnkOvercastTurbTex"))
                material.SetTexture("_NnkOvercastTurbTex", assets.OvercastTurbulence != null ? assets.OvercastTurbulence : Texture2D.grayTexture);
            if (material.HasProperty("_NnkSupercellCurlTex"))
                material.SetTexture("_NnkSupercellCurlTex", assets.SupercellCurl != null ? assets.SupercellCurl : Texture2D.blackTexture);
            if (material.HasProperty("_NnkCloudPaintTex"))
                material.SetTexture("_NnkCloudPaintTex", assets.CloudPaint != null ? assets.CloudPaint : Texture2D.blackTexture);

            material.SetVector("_UdsPositionCm", ToSourceAxes(s.OffsetMeters) * 100f);
            Vector3 noise = s.NoiseScaleMeters;
            noise = new Vector3(Mathf.Max(noise.x, 100f), Mathf.Max(noise.y, 100f), Mathf.Max(noise.z, 100f));
            material.SetVector("_UdsNoiseScaleCm", ToSourceAxes(noise) * 100f);

            float internalDensity = s.GetEffectiveInternalDensity();
            float layer2Density = s.GetEffectiveLayer2InternalDensity();
            float effMacro = s.GetEffectiveMacroVariation();
            float effSimplified = s.GetEffectiveSimplifiedLerp();

            material.SetVector("_UdsShape", new Vector4(
                internalDensity,
                Mathf.Max(s.FormationScale, 100f) * 100f,
                Mathf.Clamp(s.ZFormationShift, -1f, 1f),
                Mathf.Clamp(s.FormationMipLevel, 0f, 4f)));
            material.SetVector("_UdsMacro", new Vector4(
                Mathf.Max(s.MacroScale, 0.01f),
                effMacro,
                effSimplified,
                Mathf.Clamp(s.DetailReferenceFov, 10f, 120f) * Mathf.Deg2Rad));
            material.SetVector("_UdsFloor", new Vector4(
                Mathf.Clamp01(s.FloorClear),
                Mathf.Clamp(s.FloorCloudy, 0f, 1.2f),
                Mathf.Clamp(s.ErosionPower, 1f, 4f),
                Mathf.Clamp01(s.MinimumErosion)));
            material.SetVector("_UdsErosion", new Vector4(
                Mathf.Clamp(s.Erosion, 0f, 3f),
                Mathf.Clamp01(s.HighFrequency),
                Mathf.Clamp01(s.HighFrequencyDistortion),
                Mathf.Clamp(s.HighFrequencyOctaves, 0f, 3f)));
            material.SetVector("_UdsDistance", new Vector4(
                Mathf.Max(s.HighFrequencyDistance, 1000f) * 100f,
                Mathf.Max(s.CloseFadeOffset, 0f) * 100f,
                Mathf.Max(s.CloseFadeDistance, 1f) * 100f,
                1f + Mathf.Clamp01(s.TopCohesion)));
            material.SetVector("_UdsFormation", new Vector4(
                s.FormationPhase,
                Mathf.Clamp(s.FormationSpeed, 0f, 3f),
                Mathf.Clamp(s.ExtinctionScale, 0f, 30f),
                assets.IsV11CleanRoom ? 1f : 0f));

            if (material.HasProperty("_NnkLayerParams"))
            {
                material.SetVector("_NnkLayerParams", new Vector4(
                    s.TwoLayers ? 1f : 0f,
                    Mathf.Clamp(s.LayerGapRatio, 1f, 1.8f),
                    layer2Density,
                    Mathf.Clamp(s.Layer2ExtinctionScale, 0.05f, 2f)));
                material.SetVector("_NnkLayer2Scale", new Vector4(
                    Mathf.Max(s.Layer2XYScale.x, 0.05f),
                    Mathf.Max(s.Layer2XYScale.y, 0.05f),
                    Mathf.Clamp(s.Layer2MipOffset, 0f, 4f),
                    Mathf.Clamp01(s.ToweringIntensity)));
                bool paintActive = s.UseCloudPaint && assets.CloudPaint != null;
                material.SetVector("_NnkDetailExtra", new Vector4(
                    Mathf.Clamp(s.BottomCurlIntensity, 0f, 0.5f),
                    Mathf.Clamp(s.OvercastTurbulence, 0f, 1.5f),
                    Mathf.Clamp01(s.FloorVariationShade),
                    paintActive ? 1f : 0f));
                material.SetVector("_NnkCloudPaintMapping", new Vector4(
                    s.CloudPaintCenterXZ.x,
                    s.CloudPaintCenterXZ.y,
                    Mathf.Clamp(s.CloudPaintWorldSize, 6000f, 160000f),
                    Mathf.Clamp01(s.CloudPaintOpacity)));
                material.SetVector("_NnkCbGeo", new Vector4(
                    Mathf.Clamp01(s.CbCoverage),
                    Mathf.Clamp01(s.CbAnvil),
                    Mathf.Clamp(s.CbHeight, 2500f, 10500f),
                    Mathf.Clamp(s.CbScale, 28000f, 100000f)));
                material.SetVector("_NnkCbLook", new Vector4(
                    Mathf.Clamp(s.CbWindSkew, 0f, 8000f),
                    Mathf.Clamp01(s.CbBottomOcclusion),
                    Mathf.Clamp(s.CbDensity, 0.3f, 2.5f),
                    0f));
                Vector2 windDir = new Vector2(profile.Wind.x, profile.Wind.y);
                windDir = windDir.sqrMagnitude > 1e-4f ? windDir.normalized : Vector2.right;
                material.SetVector("_NnkCbOffset", new Vector4(
                    s.CbOffsetXZ.x, s.CbOffsetXZ.y, windDir.x, windDir.y));
            }
            if (material.HasProperty("_NnkPrecision"))
            {
                material.SetVector("_NnkPrecision", new Vector4(
                    Mathf.Clamp(s.BottomSmoothHeight, 0.02f, 0.35f),
                    Mathf.Clamp01(s.EdgeCrispness),
                    Mathf.Clamp(s.NearDetailStrength, 0f, 1.2f),
                    Mathf.Clamp01(s.WispyEdgeAmount)));
            }
            if (material.HasProperty("_NnkPhiFwdParams"))
            {
                material.SetVector("_NnkPhiFwdParams", new Vector4(
                    Mathf.Clamp(s.PhiFwdIntensity, 0f, 3f),
                    Mathf.Clamp(s.PhiFwdMSBuildScale, 0.05f, 1.5f),
                    Mathf.Clamp01(s.PhiFwdBoundaryConfidence),
                    Mathf.Clamp(s.PhiFwdCompress, 0f, 3f)));
            }
            if (material.HasProperty("_NnkPhiFwdOptics"))
            {
                material.SetVector("_NnkPhiFwdOptics", new Vector4(
                    Mathf.Clamp(s.PhiFwdDepthBias, -0.1f, 0.2f),
                    Mathf.Clamp(s.PhiFwdDepthPow, 0.2f, 3f),
                    Mathf.Clamp(s.ScatterEdgeODScale, 0.01f, 1f),
                    Mathf.Clamp(s.ScatterEdgeCurvePow, 0.2f, 2f)));
            }
            if (material.HasProperty("_NnkScParams"))
            {
                material.SetVector("_NnkScParams", new Vector4(
                    (float)s.MainCloudMode,
                    Mathf.Clamp01(s.ScHybridAmount),
                    Mathf.Clamp(s.ScShapeScale, 2000f, 12000f),
                    0f));
            }
            if (material.HasProperty("_NnkScLayers"))
            {
                material.SetVector("_NnkScLayers", new Vector4(
                    Mathf.Clamp(s.ScLayerWeights.x, 0f, 2f),
                    Mathf.Clamp(s.ScLayerWeights.y, 0f, 2f),
                    Mathf.Clamp(s.ScLayerWeights.z, 0f, 2f),
                    0f));
            }
            if (material.HasProperty("_NnkAiryStyle"))
            {
                material.SetVector("_NnkAiryStyle", new Vector4(
                    Mathf.Clamp01(s.SoftRimWidth),
                    Mathf.Clamp(s.BackdropTranslucency, 0f, 1.5f),
                    Mathf.Clamp01(s.SkyBlueShadowTint),
                    Mathf.Clamp01(s.BillowPlumpness)));
            }
            if (material.HasProperty("_NnkClusterStyle"))
            {
                material.SetVector("_NnkClusterStyle", new Vector4(
                    Mathf.Clamp01(s.ClusterGrouping),
                    Mathf.Clamp(s.ClusterScaleMeters, 12000f, 60000f),
                    Mathf.Clamp01(s.CoreSolidness),
                    0f));
            }
            if (material.HasProperty("_NnkSpecialtyClouds"))
            {
                material.SetVector("_NnkSpecialtyClouds", new Vector4(
                    Mathf.Clamp01(s.CbMammatus),
                    Mathf.Clamp01(s.CongestusTurrets),
                    Mathf.Clamp01(s.NimboPannus),
                    0f));
            }

            material.SetOverrideTag(AssetTag, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(assets)));
        }

        public static void Capture(CloudSkyProfile profile, Material material)
        {
            if (!IsEnabled(material)) return;
            profile.UdsCloudAssets = AssetDatabase.LoadAssetAtPath<CloudSkyUdsClouds>(
                AssetDatabase.GUIDToAssetPath(material.GetTag(AssetTag, false, "")));
            if (profile.UdsCloudAssets == null)
                profile.UdsCloudAssets = NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
            Vector4 shape = material.GetVector("_UdsShape"), macro = material.GetVector("_UdsMacro");
            Vector4 floor = material.GetVector("_UdsFloor"), erosion = material.GetVector("_UdsErosion");
            Vector4 distance = material.GetVector("_UdsDistance"), formation = material.GetVector("_UdsFormation");
            var settings = new CloudSkyUdsSettings
            {
                UseV11CoverageSlider = formation.w > 0.5f,
                CloudDensity = shape.x,
                CloudCoverage = Mathf.Clamp(Mathf.Max(shape.x, 0f) / 1.15f * (10f / 3f), 0f, 10f),
                FormationScale = shape.y * 0.01f,
                ZFormationShift = shape.z,
                FormationMipLevel = shape.w,
                OffsetMeters = ToSourceAxes(material.GetVector("_UdsPositionCm")) * 0.01f,
                NoiseScaleMeters = ToSourceAxes(material.GetVector("_UdsNoiseScaleCm")) * 0.01f,
                MacroScale = macro.x,
                MacroVariation = macro.y,
                Simplified = macro.z,
                DetailReferenceFov = macro.w * Mathf.Rad2Deg,
                FloorClear = floor.x,
                FloorCloudy = floor.y,
                ErosionPower = floor.z,
                MinimumErosion = floor.w,
                Erosion = erosion.x,
                HighFrequency = erosion.y,
                HighFrequencyDistortion = erosion.z,
                HighFrequencyOctaves = erosion.w,
                HighFrequencyDistance = distance.x * 0.01f,
                CloseFadeOffset = distance.y * 0.01f,
                CloseFadeDistance = distance.z * 0.01f,
                TopCohesion = distance.w >= 0.5f ? Mathf.Clamp01(distance.w - 1f) : 0.68f,
                FormationPhase = formation.x,
                FormationSpeed = formation.y,
                ExtinctionScale = formation.z
            };
            if (material.HasProperty("_NnkLayerParams"))
            {
                Vector4 lp = material.GetVector("_NnkLayerParams");
                Vector4 l2 = material.GetVector("_NnkLayer2Scale");
                Vector4 de = material.GetVector("_NnkDetailExtra");
                Vector4 pm = material.GetVector("_NnkCloudPaintMapping");
                Vector4 cg = material.GetVector("_NnkCbGeo");
                Vector4 cl = material.GetVector("_NnkCbLook");
                Vector4 co = material.GetVector("_NnkCbOffset");
                settings.TwoLayers = lp.x > 0.5f;
                settings.LayerGapRatio = lp.y > 0.5f ? lp.y : 1.18f;
                settings.Layer2ExtinctionScale = lp.w > 0.01f ? lp.w : 0.45f;
                settings.Layer2XYScale = new Vector2(l2.x > 0.01f ? l2.x : 0.6f, l2.y > 0.01f ? l2.y : 1.4f);
                settings.Layer2MipOffset = l2.z;
                settings.ToweringIntensity = l2.w;
                settings.BottomCurlIntensity = de.x;
                settings.OvercastTurbulence = de.y;
                settings.FloorVariationShade = de.z;
                settings.UseCloudPaint = de.w > 0.5f;
                settings.CloudPaintCenterXZ = new Vector2(pm.x, pm.y);
                settings.CloudPaintWorldSize = pm.z > 1000f ? Mathf.Clamp(pm.z, 6000f, 160000f) : 80000f;
                settings.CloudPaintOpacity = pm.w;
                settings.CbCoverage = cg.x;
                settings.CbAnvil = cg.y;
                settings.CbHeight = cg.z > 1000f ? cg.z : 7600f;
                settings.CbScale = cg.w > 10000f ? cg.w : 90000f;
                settings.CbWindSkew = cl.x;
                settings.CbBottomOcclusion = cl.y;
                settings.CbDensity = cl.z > 0.1f ? cl.z : 1.35f;
                settings.CbOffsetXZ = new Vector2(co.x, co.y);
            }
            if (material.HasProperty("_NnkPrecision"))
            {
                Vector4 pr = material.GetVector("_NnkPrecision");
                settings.BottomSmoothHeight = pr.x > 0.01f ? pr.x : 0.14f;
                settings.EdgeCrispness = pr.y;
                settings.NearDetailStrength = pr.z;
                settings.WispyEdgeAmount = pr.w;
            }
            if (material.HasProperty("_NnkPhiFwdParams"))
            {
                Vector4 pf = material.GetVector("_NnkPhiFwdParams");
                settings.PhiFwdIntensity = pf.x;
                settings.PhiFwdMSBuildScale = pf.y > 0.01f ? pf.y : 0.28f;
                settings.PhiFwdBoundaryConfidence = pf.z;
                settings.PhiFwdCompress = pf.w;
            }
            if (material.HasProperty("_NnkPhiFwdOptics"))
            {
                Vector4 po = material.GetVector("_NnkPhiFwdOptics");
                settings.PhiFwdDepthBias = po.x;
                settings.PhiFwdDepthPow = po.y > 0.05f ? po.y : 1.15f;
                settings.ScatterEdgeODScale = po.z > 0.005f ? po.z : 0.14f;
                settings.ScatterEdgeCurvePow = po.w > 0.05f ? po.w : 0.65f;
            }
            if (material.HasProperty("_NnkScParams"))
            {
                Vector4 sp = material.GetVector("_NnkScParams");
                int modeIdx = Mathf.Clamp(Mathf.RoundToInt(sp.x), 0, 2);
                settings.MainCloudMode = (NnkMainCloudMode)modeIdx;
                settings.ScHybridAmount = Mathf.Clamp01(sp.y);
                settings.ScShapeScale = sp.z >= 1000f ? Mathf.Clamp(sp.z, 2000f, 12000f) : 6000f;
            }
            if (material.HasProperty("_NnkScLayers"))
            {
                Vector4 sl = material.GetVector("_NnkScLayers");
                settings.ScLayerWeights = new Vector3(
                    Mathf.Clamp(sl.x, 0f, 2f),
                    Mathf.Clamp(sl.y, 0f, 2f),
                    Mathf.Clamp(sl.z, 0f, 2f));
            }
            if (material.HasProperty("_NnkAiryStyle"))
            {
                Vector4 airy = material.GetVector("_NnkAiryStyle");
                settings.SoftRimWidth = Mathf.Clamp01(airy.x);
                settings.BackdropTranslucency = Mathf.Clamp(airy.y, 0f, 1.5f);
                settings.SkyBlueShadowTint = Mathf.Clamp01(airy.z);
                settings.BillowPlumpness = Mathf.Clamp01(airy.w);
            }
            if (material.HasProperty("_NnkClusterStyle"))
            {
                Vector4 clst = material.GetVector("_NnkClusterStyle");
                settings.ClusterGrouping = Mathf.Clamp01(clst.x);
                settings.ClusterScaleMeters = clst.y >= 1000f ? Mathf.Clamp(clst.y, 12000f, 60000f) : 28000f;
                settings.CoreSolidness = Mathf.Clamp01(clst.z);
            }
            if (material.HasProperty("_NnkSpecialtyClouds"))
            {
                Vector4 spec = material.GetVector("_NnkSpecialtyClouds");
                settings.CbMammatus = Mathf.Clamp01(spec.x);
                settings.CongestusTurrets = Mathf.Clamp01(spec.y);
                settings.NimboPannus = Mathf.Clamp01(spec.z);
            }
            profile.UdsSettings = settings;
        }

        public static List<Texture> FreezeTextures(Material material)
        {
            var result = new List<Texture>();
            if (!IsEnabled(material)) return result;
            try
            {
                foreach (string name in TextureProperties)
                {
                    if (!material.HasProperty(name)) continue;
                    Texture src = material.GetTexture(name);
                    if (src == null) continue;
                    Texture copy = Instantiate(src);
                    copy.hideFlags = HideFlags.HideAndDontSave;
                    result.Add(copy);
                    material.SetTexture(name, copy);
                }
                return result;
            }
            catch
            {
                foreach (Texture texture in result) DestroyImmediate(texture);
                throw;
            }
        }

        public static readonly string[] TextureProperties = {
            "_UdsFormationTex", "_UdsCellsTex", "_NnkScShapeTex", "_UdsProfileTex",
            "_NnkOvercastTurbTex", "_NnkSupercellCurlTex", "_NnkCloudPaintTex"
        };

        private static Vector3 ToSourceAxes(Vector3 value) => new Vector3(value.x, value.z, value.y);
    }
}
