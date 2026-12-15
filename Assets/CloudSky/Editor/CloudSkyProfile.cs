using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CloudSky.Editor
{
    public enum CloudSkySunMode
    {
        Manual,
        Clock,
        UnifiedClock,
        Astronomical
    }

    public enum CloudSkyAtmosphereModel
    {
        LegacyRgb,
        SpectralMultipleScattering
    }

    public enum CloudSkyCloudShape
    {
        FairWeatherCumulus = 6,
        Stratus = 7,
        Stratocumulus = 8,
        Nimbostratus = 9,
        ToweringCumulus = 10,
        Cumulonimbus = 11,
        DefaultCloudField = 12,
        UdsNative = 13
    }

    public enum CloudSkyDiffusionModel
    {
        LegacyOpticalDepth,
        SourceIntegral,
        SpatialScattering
    }

    public enum CloudSkyHighCloudShape
    {
        Cirrus = 4,
        Altocumulus = 5,
        Altostratus = 6,
        Noctilucent = 7
    }

    public enum CloudSkyGalaxyMapMode
    {
        EsoGalacticPanorama = 0,
        NasaSvs2020CleanHdr = 1
    }

    public sealed class CloudSkyProfile : ScriptableObject
    {
        internal const int UdsCloudMask = 1 << 7;
        internal const int ProceduralCloudMask = UdsCloudMask - 1;
        private const string AuroraArtStateTag = "CloudSkyAuroraArtInitialized";
        public const int CurrentVersion = 7;

        [SerializeField, HideInInspector] private int version = CurrentVersion;
        [SerializeField, HideInInspector] private Material sourceMaterial;
        [SerializeField, HideInInspector] private Material materialSnapshot;
        [SerializeField, HideInInspector] private Vector3 capturedSeedOffset;
        [SerializeField, HideInInspector] private string capturedCloudFamilyProfileData;
        [SerializeField, HideInInspector] private int capturedCloudFamilyShape;
        [NonSerialized] private Texture2D cloudFamilyProfileCache;
        [NonSerialized] private string cloudFamilyProfileSignature;
        [NonSerialized] private int transientCacheOwner;

        public CloudSkySunMode SunMode = CloudSkySunMode.UnifiedClock;
        [Range(0f, 24f)] public float SolarTimeHours = 12f;
        public float ManualSunAzimuthDegrees = 30f;
        [Tooltip("0 度为起始地平线，90 度为头顶，180 度为另一侧地平线；负角保留给暮光。")]
        [Range(-90f, 180f)] public float ManualSunElevationDegrees = 45f;
        public float ClockHeadingDegrees;
        [Range(1f, 90f)] public float ClockMaximumElevationDegrees = 65f;
        public int CalendarYear = 2026;
        public int CalendarMonth = 7;
        public int CalendarDay = 15;
        [Range(-12f, 14f)] public float UtcOffsetHours = 9f;
        [Range(-90f, 90f)] public float Latitude = 35f;
        [Range(-180f, 180f)] public float Longitude = 135f;
        [Range(0f, 360f)] public float WorldNorthDegrees;
        [Tooltip("0 / 1 为新月，0.25 为上弦，0.5 为满月，0.75 为下弦；日月升落时间随月相一起变化。")]
        [Range(0f, 1f)] public float MoonCycle = 0.5f;
        public double AnimationTimeSeconds;
        [Range(0f, 1f)] public float WeatherProgress;
        public int WeatherPresetIndex = -1;
        public int Seed;

        [Range(0f, 1f)] public float Coverage = 0.58f;
        [Min(0f)] public float CloudBase = 1800f;
        [Min(1f)] public float CloudThickness = 2000f;
        [Range(0.1f, 5f)] public float Density = 2f;
        [HideInInspector, Range(0f, 1f)] public float CloudType = 0.82f;
        [Range(0f, 1.5f)] public float ShapeErosion = 1.15f;
        [Range(0f, 0.6f)] public float HeightShear = 0.18f;
        [Min(100f)] public float BaseScale = 3200f;
        [Min(25f)] public float DetailScale = 1000f;
        [Range(0f, 1f)] public float DetailStrength = 0.65f;
        [Min(1000f)] public float WeatherWorldSize = 14000f;
        public Vector4 Wind = new Vector4(0.8f, 0.6f, 12f, 1f);

        public CloudSkyCloudShape CloudShape = CloudSkyCloudShape.DefaultCloudField;
        [HideInInspector] public int CloudShapeMask = -1;
        public CloudSkyUdsClouds UdsCloudAssets;
        public CloudSkyUdsSettings UdsSettings = new CloudSkyUdsSettings();
        internal const string AnvilKeyword = "_CLOUDSKY_ANVIL";
        private const string AnvilVolumePath = "Assets/CloudSky/Profiles/UdsNative/AnvilSigma.asset";
        public bool AnvilEnabled;
        public Vector2 AnvilPosition = new Vector2(6750f, -6900f);
        [Min(0f)] public float AnvilBase = 600f;
        [Range(0.25f, 3f)] public float AnvilScale = 1f;
        [Range(0.1f, 4f)] public float AnvilDensity = 1f;
        public bool AnvilScatterEnabled;
        [Range(2, 36)] public int AnvilScatterCount = 9;
        [Range(10000f, 150000f)] public float AnvilScatterWidth = 48000f;
        [Range(0, 9999)] public int AnvilScatterSeed = 17;
        public bool ReferenceCloudsEnabled;
        public CloudSkyReferenceClouds ReferenceCloudAssets;
        public Texture2D ReferenceCloudMap;
        public bool ReferenceBackgroundClouds = true;
        public int ReferencePresetIndex;
        public int CloudCompositionIndex = -1;
        public CloudSkyReferenceSettings ReferenceSettings = new CloudSkyReferenceSettings();
        public CloudSkyCloudFamilyProfile CloudFamilyProfile;
        public bool CloudBodyEnabled;
        public CloudSkyCloudBody CloudBody;
        public Vector3 CloudBodyCenter = new Vector3(0f, 3000f, 8000f);
        [Range(0f, 360f)] public float CloudBodyRotation;
        [Range(0f, 4f)] public float CloudBodyDensity = 1f;
        [Tooltip("只细化晴天积云的边缘，0 保留已确认的原始形状。")]
        [Range(0f, 1f)] public float FairWeatherRefinement;
        [Range(0f, 1f)] public float CloudDetailCarving;
        [Tooltip("打散默认云群、层积云和塔状云的表面细节，0 保留原样，不移动云群布局。")]
        [Range(0f, 1f)] public float CloudDetailWarp;
        [Tooltip("在默认云群、层积云和塔状云内部形成中等大小的凹槽，0 保留原样；关闭表面细节时仍生效。")]
        [Range(0f, 1f)] public float CloudMediumRecess;
        [Tooltip("连接相邻云区，让默认云群或层状云更成片，不改变主体噪声周期。")]
        [Range(0f, 1f)] public float LayerConnectivity = 0.65f;
        [Tooltip("层状云的大范围起伏，0 更平整。")]
        [Range(0f, 1f)] public float LayerUndulation = 0.4f;
        [Tooltip("云底在不同位置的高度变化。")]
        [Range(0f, 1f)] public float CloudBaseVariation = 0.3f;
        [Tooltip("雨层云下方的破碎低云量。")]
        [Range(0f, 1f)] public float ScudAmount = 0.2f;
        [Tooltip("高耸云单体的横向宽度，相对于单体间距。")]
        [Range(0.1f, 1f)] public float TowerSpread = 0.45f;
        [Tooltip("控制云顶能向上发展到云层厚度的多少，云底高度保持不变。")]
        [Range(0f, 1f)] public float CloudDevelopment = 0.85f;
        [Tooltip("减少云底附近的三维噪声，让云底更平，保留天气图中的水平云群分布。")]
        [Range(0f, 1f)] public float BottomFlattening = 0.75f;
        [Tooltip("云底从透明到有密度的过渡高度，占单个云柱高度的比例。")]
        [Range(0.005f, 0.3f)] public float BaseSoftness = 0.055f;
        [Tooltip("层状与普通积云控制云顶消失的过渡高度；浓积云与积雨云控制圆瓣和云帽边界的柔和程度。")]
        [Range(0.02f, 0.5f)] public float TopSoftness = 0.18f;
        [Tooltip("只拉伸噪声的竖向形状，不改变云底和云层高度范围。")]
        [Range(0.25f, 4f)] public float VerticalStretch = 1f;
        [Tooltip("在连续骨架和圆形云瓣之间混合；不改变细节噪声周期。")]
        [Range(0f, 1f)] public float BillowStrength = 0.75f;
        [Tooltip("晴天积云、层积云和塔状云的中层云瓣周期，独立于云群主形和细节尺度。")]
        [Min(100f)] public float BillowScale = 3200f;
        [Tooltip("积云、层积云和塔状云边缘从透明到浓密的宽度，越小边界越清楚。")]
        [Range(0.02f, 0.3f)] public float CloudEdgeWidth = 0.083333f;
        [Tooltip("用沿风向拉长的侵蚀形成纤丝与破碎边缘，不在晴空处生成新云。")]
        [Range(0f, 1f)] public float WispyStrength = 0.2f;
        [Tooltip("用较低频噪声扭曲云瓣与纤丝的采样位置，打散规则重复。")]
        [Range(0f, 1f)] public float Turbulence = 0.18f;
        [Tooltip("控制不同云团之间的云顶高度差异。层状与普通积云按天气图变化，浓积云与积雨云按每个单体固定的随机高度变化。")]
        [Range(0f, 1f)] public float WeatherVariation = 0.4f;
        [Tooltip("控制层积云细胞图案的周期，或浓积云、积雨云单体之间的间距。与天气图周期和云瓣噪声周期分别调整。")]
        [Min(500f)] public float CellScale = 5000f;
        [Tooltip("积雨云开始向四周展开的位置，占云柱高度的比例。")]
        [Range(0.45f, 0.9f)] public float AnvilHeight = 0.72f;
        [Tooltip("积雨云上部相对下部的展开程度。")]
        [Range(0f, 1f)] public float AnvilSpread = 0.65f;

        [ColorUsage(false, true)] public Color SunColor = new Color(1f, 0.98f, 0.95f);
        [Range(0f, 60f)] public float SunIntensity = 14f;
        [Range(0.1f, 2f)] public float SunAngularRadius = 0.27f;
        public bool MoonEnabled;
        [Range(-90f, 180f)] public float MoonElevation = 35f;
        [Range(0f, 360f)] public float MoonAzimuth = 200f;
        public Texture2D MoonAlbedo;
        [ColorUsage(false, true)] public Color MoonColor = new Color(1f, 0.97f, 0.92f);
        [Tooltip("满月时照亮空气和云层的基准能量，不依赖太阳能量。实际照明会随月相衰减。")]
        [Range(0f, 5f)] public float MoonIntensity = 0.08f;
        [Tooltip("月面自身的显示亮度，与照云的月光强度分开。")]
        [Range(0f, 60f)] public float MoonDiskIntensity = 8f;
        [Range(0.1f, 5f)] public float MoonAngularRadius = 0.259f;
        [Range(0f, 360f)] public float MoonRotation;
        public bool MoonPhaseFromSun = true;
        [Tooltip("美术覆盖：0 度为满月，90 度为弦月，180 度为新月。")]
        [Range(0f, 180f)] public float MoonPhaseAngle;
        public bool StarsEnabled;
        public bool RealStars;
        public Texture2D RealStarData;
        [Range(0f, 7.5f)] public float StarLimitMagnitude = 6.5f;
        [Range(0f, 4f)] public float StarIntensity = 1f;
        [Range(0f, 2f)] public float StarDensity = 1f;
        [Tooltip("星点的角度宽度；调整尺寸保持总能量，烘焙分辨率会影响细节。")]
        [Range(0.008f, 0.08f)] public float StarSize = 0.025f;
        [Tooltip("大气湍流与地平线折射色散闪烁强度（Kasten & Young 1989）：头顶微弱白光闪烁，贴近地平线呈现真实七彩色散闪烁。")]
        [Range(0f, 0.6f)] public float StarScintillation = 0.15f;
        [Range(0, 1000000)] public int StarSeed = 731;
        [Tooltip("星空与银河共同的天球旋转，X / Y / Z 单位为度；不改变日月轨迹。")]
        public Vector3 StarRotation;
        [Tooltip("按当前方向的天空背景亮度柔和压低星光，是可关闭的美术可见度控制。")]
        public bool StarsAutomaticVisibility = true;
        public bool GalaxyEnabled;
        public bool ObservedGalaxy = true;
        public CloudSkyGalaxyMapMode GalaxyMapMode = CloudSkyGalaxyMapMode.NasaSvs2020CleanHdr;
        public Texture2D GalaxyPanorama;
        [Range(0f, 2f)] public float GalaxySaturation = 0.8f;
        [Range(0.5f, 2f)] public float GalaxyContrast = 1f;
        [Range(0f, 4f)] public float GalaxyIntensity = 1f;
        [Range(3f, 25f)] public float GalaxyWidth = 9f;
        [Range(0f, 3f)] public float GalaxyDust = 1f;
        [Range(0f, 1f)] public float GalaxyDetail = 0.7f;
        [Tooltip("观测银河上的微弱程序化纹理，不改变真实尘带和星座位置。")]
        [Range(0f, 1f)] public float GalaxyFineDetail;
        public bool NightAtmosphere;
        [Range(0f, 3f)] public float NightAdaptation = 1f;
        [Range(0f, 0.02f)] public float AirglowIntensity = 0.0025f;
        [ColorUsage(false, true)] public Color AirglowColor = new Color(0.32f, 0.55f, 0.50f);
        public bool AuroraEnabled;
        public bool AuroraContinuous = true;
        public bool AuroraCoherent = true;
        [Tooltip("0 关闭极光；4 保留基础光幕构图；4–10 逐渐增加环绕天空的光幕。")]
        [Range(0f, 10f)] public float AuroraDensity = 4f;
        [Range(0f, 1f)] public float AuroraRayLength = 0.7f;
        [Range(0f, 1f)] public float AuroraGlow = 0.3f;
        [Range(0f, 2f)] public float AuroraFlow = 1f;
        [Range(0f, 1f)] public float AuroraCompanions = 0.5f;
        [Tooltip("柔化细束和发光边缘，保持主弧线；0 保留原有细节。")]
        [Range(0f, 1f)] public float AuroraSoftness;
        [Tooltip("每增加一层保留的伴生亮度比例；数值越大，远层越明显。")]
        [Range(0f, 1f)] public float AuroraCompanionPersistence = 0.5f;
        [Tooltip("独立环绕天空的伴生光幕；0 保留原来的局部光幕。")]
        [Range(0, 12)] public int AuroraSkyLayers;
        [Range(0f, 1f)] public float AuroraSkyStrength = 0.6f;
        [Range(0f, 1f)] public float AuroraSkySpread = 0.8f;
        [Tooltip("伴生幕沿长弧传播的小褶皱，不切断整体形状。")]
        [Range(0f, 1f)] public float AuroraSkyRipple = 0.4f;
        [Range(0f, 1f)] public float AuroraCoverage = 0.8f;
        public float AuroraExtent = 700000f;
        [Range(1, 8)] public int AuroraLayers = 1;
        [Range(0f, 1f)] public float AuroraColorLayers;
        [ColorUsage(false, true)] public Color AuroraMiddleColor = new Color(0.08f, 0.8f, 0.72f);
        public bool AuroraUseGradient;
        [Tooltip("色标控制颜色；透明度色标控制该高度的发光强度。")]
        [GradientUsage(true)] public Gradient AuroraGradient = CloudSkyAuroraGradient.Default();
        [Tooltip("X 为渐变起点，Y 为终点；0 是极光底部，1 是顶部。")]
        public Vector2 AuroraGradientRange = new Vector2(0.04f, 0.72f);
        [Range(0f, 1f)] public float AuroraBody;
        [Range(0f, 1f)] public float AuroraHeightWarp;
        [Range(0f, 1f)] public float AuroraLayerSpread;
        [NonSerialized] private Texture2D auroraRampCache;
        [NonSerialized] private string auroraRampSignature;
        [Range(0f, 5f)] public float AuroraIntensity = 0.4f;
        [Range(0f, 360f)] public float AuroraHeading;
        public float AuroraDistance = 120000f;
        public float AuroraBase = 100000f;
        public float AuroraHeight = 140000f;
        public float AuroraWidth = 3000f;
        public float AuroraScale = 150000f;
        [Range(0f, 1f)] public float AuroraCurl = 0.7f;
        [Range(0f, 1f)] public float AuroraDetail = 0.7f;
        [Range(0f, 2f)] public float AuroraSpeed = 0.3f;
        public bool AuroraArtControls;
        [HideInInspector] public bool AuroraArtInitialized;
        public double AuroraMotionOriginSeconds;
        public Vector4 AuroraMotionPhase;
        [Tooltip("X 大幕、Y 褶皱、Z 细束、W 亮度，均为整体速度的倍数。")]
        public Vector4 AuroraMotionRates = Vector4.one;
        [Range(0f, 2f)] public float AuroraSwayAmount = 1f;
        [Range(0f, 2f)] public float AuroraFoldAmount = 1f;
        [Range(0f, 1f)] public float AuroraBreathStrength;
        [Tooltip("最快的呼吸周期。降低整体或亮度速度可以放慢，但加速不会突破此周期。")]
        [Range(2f, 60f)] public float AuroraBreathPeriod = 10f;
        [Range(0.05f, 1f)] public float AuroraBreathFloor = 0.35f;
        [Range(0f, 3f)] public float AuroraRimGain = 1f;
        [Range(0f, 3f)] public float AuroraBodyGain = 1f;
        [Range(0f, 3f)] public float AuroraTailGain = 1f;
        [Range(0.3f, 2f)] public float AuroraTailLength = 1f;
        [Range(0.03f, 0.4f)] public float AuroraRimHeight = 0.09f;
        [Range(0.3f, 3f)] public float AuroraRimWidth = 1f;
        [Range(0.1f, 0.7f)] public float AuroraBodyHeight = 0.27f;
        [Range(0.3f, 2f)] public float AuroraBodySpread = 1f;
        [Range(0.3f, 3f)] public float AuroraMainWidth = 1f;
        [Range(0.3f, 3f)] public float AuroraCompanionWidth = 1f;
        [Range(0f, 1f)] public float AuroraMainSoftness;
        [Range(0f, 1f)] public float AuroraCompanionSoftness;
        [Tooltip("在各层原有方向基础上增加的偏转幅度；主幕保留构图方向。")]
        [Range(0f, 90f)] public float AuroraDirectionSpread;
        [Tooltip("各层细束倾斜的差异，保留向上延伸的光幕结构。")]
        [Range(0f, 1f)] public float AuroraTiltVariation;
        [Range(0f, 1f)] public float AuroraFadeStrength;
        [Tooltip("随机亮区变化的最快时间尺度；亮度速度较低时会更慢。")]
        [Range(6f, 120f)] public float AuroraFadePeriod = 18f;
        [Tooltip("沿光幕的渐隐范围，单位米。较大时连续的亮区更长。")]
        [Range(50000f, 1000000f)] public float AuroraFadeLength = 300000f;
        [Range(0f, 1f)] public float AuroraFadeFloor = 0.12f;
        [Range(0, 1000)] public int AuroraSeed = 27;
        [Range(24, 192)] public int AuroraSamples = 96;
        [Range(1, 4)] public int AuroraCurtains = 2;
        public float AuroraSpacing = 45000f;
        [Range(0f, 1f)] public float AuroraBreakup = 0.75f;
        [ColorUsage(false, true)] public Color AuroraLowerColor = new Color(0.12f, 1f, 0.4f);
        [ColorUsage(false, true)] public Color AuroraUpperColor = new Color(0.75f, 0.14f, 0.28f);
        [Range(0.1f, 12f)] public float Exposure = 0.75f;
        [Tooltip("日落、晚霞与蓝调时刻的物理晨昏照度自动曝光补偿强度；0 为纯手动曝光，推荐 0.80。")]
        [Range(0f, 1f)] public float TwilightAutoExposure = 0.80f;
        [Tooltip("蓝调时刻清澈通透度（修正 430nm 紫移并模拟相机 4400K 冷色温与人眼暗视觉青蓝通透感）；白天无影响。")]
        [Range(0f, 1f)] public float TwilightBlueClarity = 0.55f;
        public bool DayNightExposure;
        [Range(0.1f, 4f)] public float NightExposure = 2.2f;
        public bool ToneMap = true;
        public float AtmosphereAltitude = 200f;
        public Color GroundColor = new Color(0.12f, 0.14f, 0.16f);
        public CloudSkyAtmosphereModel AtmosphereModel = CloudSkyAtmosphereModel.SpectralMultipleScattering;
        [Tooltip("空气分子数量，主要控制蓝天的散射强度。")]
        [Range(0f, 10f)] public float AirDensity = 1f;
        [Tooltip("空气中水滴与尘粒的数量，主要控制太阳周围的雾白和朦胧。")]
        [Range(0f, 10f)] public float AerosolDensity = 1f;
        [Tooltip("高空臭氧的吸收量，影响日落到暮光期间的蓝调。")]
        [Range(0f, 10f)] public float OzoneDensity = 1f;
        [Tooltip("气溶胶指数标高（千米）：0.55 为清透高原贴地薄霾，0.80 为标准晴空对流层，1.60+ 为海边湿润夏霭。")]
        [Range(0.35f, 3.0f)] public float AerosolScaleHeightKm = 0.80f;
        [Tooltip("气溶胶单次散射反照率（SSA）：0.98+ 为洁净水汽雾白，0.85~0.92 为含碳尘吸收的城市灰霾。")]
        [Range(0.75f, 0.999f)] public float AerosolSingleScatteringAlbedo = 0.972f;
        [Tooltip("太阳光球波长临边昏暗（中心亮白、边缘暖金）、逐像素垂直差异消光（上金黄下绯红）与地平线蒙气差折射扁日强度。")]
        [Range(0f, 1f)] public float SolarPhysicalOptics = 1f;
        [Tooltip("远景 3D 山体/建筑的晴空 4 波段光谱瑞利/气溶胶空气透视强度（0 关闭，零运行时开销；1 为真实物理距离透视）。")]
        [Range(0f, 2f)] public float SceneAerialPerspective = 0f;
        [Tooltip("勾选后固化 VRChat 实时材质时开启逐像素 IGN 蓝噪抖动动态光谱大气，支持用 Animator 旋转太阳实现 24 小时真实日出日落天色流转。")]
        public bool VrchatDynamicSky = false;

        public Color CloudTint = new Color(0.98f, 0.99f, 1f);
        [Range(0.0001f, 0.02f)] public float Extinction = 0.002f;
        [Range(0f, 0.9f)] public float ForwardScattering = 0.6f;
        [Range(0f, 0.7f)] public float BackwardScattering = 0.2f;
        [Range(0f, 0.9f)] public float MultipleScattering = 0.45f;
        public bool InternalDiffusion = true;
        public CloudSkyDiffusionModel DiffusionModel;
        [Range(0f, 1f)]
        [Tooltip("仅用于高质量空间散射。加强厚云内的云瓣和沟槽，在完整画质评图和烘焙时生效。")]
        public float CloudCoreDetail;
        [Range(1f, 500f)] public float DiffusionReferenceLength = 100f;
        [Range(0f, 1f)] public float DiffusionHigherOrders = .25f;
        [Range(0f, 3f)] public float DiffuseIntensity = 0.6f;
        [Range(0f, 4f)] public float AmbientIntensity = 0.4f;
        [Tooltip("只调整太阳对云的照明，不改变天空和太阳圆盘的亮度。")]
        [Range(0f, 8f)] public float SunCloudIntensity = 1f;
        [Tooltip("只调整月光对云的照明，不改变月面和大气亮度；仍受月相与地球遮挡影响。")]
        [Range(0f, 12f)] public float MoonCloudIntensity = 3f;
        [Tooltip("调整星空与银河对夜云的环境染色照明强度，不改变星空与银河本身的显示亮度。")]
        [Range(0f, 8f)] public float StarCloudIntensity = 1.35f;
        [Tooltip("从上方照亮夜云的柔和环境光，随太阳升起淡出。")]
        [Range(0f, 0.1f)] public float NightCloudAmbient = 0.012f;
        [ColorUsage(false, true)] public Color NightCloudTopColor = new Color(0.32f, 0.42f, 0.65f);
        [Tooltip("夜间从地面方向照向云底的美术补光；0 关闭。")]
        [Range(0f, 0.1f)] public float CloudLightPollution;
        [ColorUsage(false, true)] public Color NightCloudBottomColor = new Color(1f, 0.65f, 0.38f);
        [Tooltip("调整极光对云的照明，不改变极光本身的亮度。")]
        [Range(0f, 8f)] public float AuroraCloudIntensity = 1f;
        [Tooltip("调整气辉对云的照明，不改变气辉本身的亮度。")]
        [Range(0f, 8f)] public float AirglowCloudIntensity = 1f;
        [Range(0f, 1f)] public float PowderStrength = 0.35f;
        [Range(0f, 4f)] public float AerialPerspective = 1f;
        [Range(0f, 1f)] public float CloudLightShafts;
        public bool RainbowEnabled;
        public bool SecondaryRainbowEnabled;
        [Range(0f, 2f)] public float RainbowIntensity = 0.55f;
        [Range(0f, 2f)] public float SecondaryRainbowIntensity = 0.24f;
        [Range(0.4f, 2f)] public float RainbowWidth = 1f;
        [Range(-180f, 180f)] public float RainbowAzimuthOffset;
        [Range(-90f, 90f)] public float RainbowElevationOffset;
        [Range(-180f, 180f)] public float RainbowRotation;
        [Range(15f, 360f)] public float RainbowArcLength = 360f;
        public bool SecondaryRainbowOwnPose;
        [Range(-180f, 180f)] public float SecondaryRainbowAzimuthOffset;
        [Range(-90f, 90f)] public float SecondaryRainbowElevationOffset;
        [Range(-180f, 180f)] public float SecondaryRainbowRotation;
        [Range(15f, 360f)] public float SecondaryRainbowArcLength = 360f;
        public bool MeteorShowerEnabled;
        [Range(5f, 90f)] public float MeteorRadiantElevation = 45f;
        [Range(0f, 360f)] public float MeteorRadiantAzimuth = 45f;
        [Range(0.05f, 8f)] public float MeteorRate = 1.2f;
        [Range(0f, 6f)] public float MeteorBrightness = 1.8f;
        [Range(0f, 1f)] public float MeteorFireballRatio = 0.22f;

        // Atmospheric Storm Lightning, Distant Sky Virga, Exponential/Valley Height Fog & Sky Optics
        // (Near-field Rain & Snow live in standalone CloudRain & CloudSnow packages)
        public bool LightningEnabled;
        [Range(0f, 4f)] public float LightningIntensity = 1.65f;
        [Range(0.05f, 2.5f)] public float LightningFrequency = 0.42f;
        [Range(0f, 1f)] public float LightningBoltAmount = 0.65f;
        [Range(1200f, 9000f)] public float LightningRadiusMeters = 3800f;
        [ColorUsage(false, true)] public Color LightningColor = new Color(0.76f, 0.85f, 1.00f);
        // Independent weather signals. Legacy profiles default to dry even under heavy cloud cover.
        [Range(0f, 1f)] public float RainIntensity;
        [Range(0f, 1f)] public float SnowIntensity;
        [Range(0f, 1f)] public float VirgaIntensity;
        [Range(0f, 1.5f)] public float PrecipWindTilt = 0.45f;

        [Tooltip("屏幕空间深度法线重建 3D 落雷对场景建筑、地面与物体的照亮强度（0 关闭，1 为物理推荐值，无需修改场景材质）。")]
        [Range(0f, 2.5f)] public float LightningSceneBounce = 1.0f;

        [Tooltip("低空指数体积高度雾与山谷云海雾浓度（0 关闭，开启后与场景深度、阳光前向散射及闪电体积照亮全自动融合）。")]
        [Range(0f, 1.5f)] public float HeightFogDensity;
        [Range(15f, 600f)] public float HeightFogFalloff = 85f;
        [Range(-200f, 1500f)] public float HeightFogBaseAltitude;
        [Range(0f, 1f)] public float HeightFogValleyBillow = 0.65f;
        public Color HeightFogTint = new Color(0.86f, 0.92f, 1.00f);
        [Range(2f, 50f)] public float HeightFogMaxDistanceKm = 24f;

        [HideInInspector] public bool WeatherCycleEnabled;
        [HideInInspector] public float WeatherCyclePeriodMinutes = 12f;
        [HideInInspector] public float WeatherCycleManualPhase = -0.01f;
        [HideInInspector] public int WeatherCycleMode;

        [Tooltip("太阳雨 / 雨后初晴自动双彩虹耦合强度：当远景存在雨幡且太阳仰角在 0.5°~40° 时，自动在暗色雨云前方浮现主虹与副霓。")]
        [Range(0f, 2f)] public float RainbowAutoCoupling;
        [Tooltip("夜晚月亮穿过卷云/高积云/高层云时，自动呈现彩色衍射月华光环与 22° 六方冰晶月晕环。")]
        public bool LunarOpticsEnabled;
        [Range(0f, 2f)] public float LunarCoronaIntensity = 1.0f;
        [Range(0f, 2f)] public float LunarHalo22Intensity = 0.85f;
        [Range(0.5f, 2f)] public float LunarCoronaRadiusScale = 1.0f;

        [Tooltip("9.5km 对流层顶民航客机双涡凝结尾迹（航迹云）：头部纤细锐利，随风切逐渐展宽羽化为高空卷云丝。")]
        [Range(0f, 2f)] public float ContrailIntensity;
        [Range(1, 4)] public int ContrailCount = 2;
        [Range(0f, 1f)] public float ContrailSpread = 0.55f;
        [Range(0f, 360f)] public float ContrailHeading = 42f;

        [Tooltip("暖金沙尘霾 / 浮尘气溶胶浓度。")]
        [Range(0f, 1.5f)] public float DustHazeIntensity;
        public float WeatherGroundLevelY = -3f;
        public bool LensFlareEnabled;
        [Range(0f, 2f)] public float LensFlareIntensity = 0.45f;
        [Range(0.5f, 2f)] public float LensFlareSize = 1f;
        [Range(0f, 2f)] public float LensFlareGlow = 0.85f;
        [Range(0f, 2f)] public float LensFlareGhosts = 0.75f;
        [Range(0f, 2f)] public float LensFlareRing = 0.4f;
        [Range(0f, 2f)] public float LensFlareStreak = 0.45f;
        [Range(0f, 2f)] public float LensFlareStar = 0.55f;
        [Range(0f, 1f)] public float LensFlareColorSplit = 0.35f;
        [Range(0.5f, 2.5f)] public float LensFlareGhostSpacing = 1f;
        [Range(-180f, 180f)] public float LensFlareRotation;
        [HideInInspector] public int IceHaloMask;
        [HideInInspector] public float[] IceHaloStrengths = CloudSkyIceHalos.DefaultStrengths();
        [HideInInspector] public bool IceHaloFreeElevation;

        public bool HighClouds;
        [Range(0f, 1f)] public float HighCloudCoverage = 0.22f;
        [Min(1f)] public float HighCloudAltitude = 6500f;
        [Tooltip("0 完全透明；提高后云丝遮光更强。实际透光也受云层厚度和观看角度影响。")]
        [Range(0f, 1f)] public float HighCloudOpacity = 0.1f;
        public CloudSkyHighCloudShape HighCloudShape = CloudSkyHighCloudShape.Cirrus;
        [HideInInspector] public int HighCloudShapeMask = -1;
        [Tooltip("高空云图案的重复周期，与低云的天气图周期分开。")]
        [Min(1000f)] public float HighCloudScale = 16000f;
        [Tooltip("高云条带的朝向，不改变太阳和低云的朝向。")]
        [Range(0f, 360f)] public float HighCloudRotation;
        [Tooltip("增加高云内部的细碎结构，卷云使用拉长的纤丝，高积云使用细胞。")]
        [Range(0f, 1f)] public float HighCloudDetail = 0.5f;
        [Range(100f, 4000f)] public float HighCloudThickness = 700f;
        [Range(0f, 1f)] public float HighCloudFibers = 0.6f;
        [Range(0f, 1f)] public float HighCloudCurl = 0.45f;
        [Range(0f, 1f)] public float HighCloudWindShear = 0.35f;
        [Range(1, 32)] public int HighCloudLayers = 20;
        [Tooltip("沿云丝方向拉长纤维；0 使用基础宽高比。")]
        [Range(0f, 1f)] public float HighCloudFiberElongation;
        [Tooltip("柔化高云覆盖边缘与纤维断口；0 较清晰，1 的过渡更宽、更柔和。")]
        [Range(0f, 1f)] public float HighCloudSoftness;
        [Tooltip("让纵向采样层产生额外平面错位，增加薄云纵深；0 不增加这部分错位。")]
        [Range(0f, 1f)] public float HighCloudLayerScatter;
        [Tooltip("0 完全沿用低云风，1 完全使用下面的独立高云风。")]
        [Range(0f, 1f)] public float HighCloudIndependentWind;
        [Tooltip("独立高云风向，0 度沿世界 X 轴。")]
        [Range(0f, 360f)] public float HighCloudWindDirection;
        [Tooltip("独立高云风速（米/秒）。")]
        [Range(0f, 80f)] public float HighCloudWindSpeed;
        [ColorUsage(false, true)] public Color HighCloudTint = Color.white;
        [Tooltip("高云对太阳和月亮直接受光的响应倍率；1 为默认受光。")]
        [Range(0f, 2f)] public float HighCloudLightResponse = 1f;
        [Tooltip("额外淡化地平线附近的高云，避免薄云丝在远处形成硬带；0 保留物理大气融合。")]
        [Range(0f, 1f)] public float HighCloudHorizonFade;
        [Tooltip("高积云专属体积密度倍率：1 为默认透光丝绒棉絮质感，调低呈薄纱轻絮，调高呈浓密晚霞云洲。")]
        [Range(0.2f, 3f)] public float AltocumulusDensity = 1.0f;
        [Tooltip("高积云云洲连绵抱团度：0.5 为默认连绵棉絮云洲；向左拉开蓝天间隙变成轻盈碎絮，向右融合成大片云被。")]
        [Range(0f, 1f)] public float AltocumulusCohesion = 0.50f;
        [Tooltip("高积云内部棉絮起伏对比度：0 偏平顺柔雾，1 为默认立体棉团，增大强化蓬松层次。")]
        [Range(0f, 1.5f)] public float AltocumulusBillowContrast = 1.0f;
        [Tooltip("高积云顺风波纹舒展比：1 为默认自然舒展，减小偏圆润朵絮，增大拉长成顺风波状高积云带。")]
        [Range(0.5f, 2.5f)] public float AltocumulusElongation = 1.0f;
        [Tooltip("高积云云腹银蓝自阴影立体度：0 偏纯亮逆光透射，1 为默认珍珠银蓝明暗，增大加深云底体积厚度感。")]
        [Range(0f, 2f)] public float AltocumulusSelfShadow = 1.0f;
        [Tooltip("可选线性、平铺灰度云图；留空时使用对应云种的程序形状。")]
        public Texture2D HighCloudTexture;

        [Range(16, 512)] public int ViewSamples = 128;
        [Range(2, 64)] public int SunSamples = 8;
        [Range(4, 32)] public int SkySteps = 12;
        [Range(4, 64)] public int AtmosphereSamples = 40;
        public float MaxCloudDistance = 70000f;
        [Range(0f, 1f)] public float MirrorQuality = 0.45f;

        internal int EffectiveAtmosphereSamples => Mathf.Clamp(AtmosphereSamples, 4, 64);
        public int Version { get { return version; } }
        public Material SourceMaterial { get { return sourceMaterial; } }
        public Material MaterialSnapshot { get { return materialSnapshot; } }
        public bool HasMaterialSnapshot { get { return materialSnapshot != null; } }
        public bool UsesUnifiedTime { get { return SunMode == CloudSkySunMode.UnifiedClock
            || SunMode == CloudSkySunMode.Astronomical; } }
        public bool UsesAstronomicalTime { get { return SunMode == CloudSkySunMode.Astronomical; } }
        public static int CloudShapeBit(CloudSkyCloudShape shape) => 1 << ((int)ResolveCloudShape(shape) - 6);
        public static int HighCloudShapeBit(CloudSkyHighCloudShape shape) =>
            IsSupportedHighCloudShape(shape) ? 1 << ((int)shape - 4) : 0;
        public int EnabledCloudShapes => CloudShapeMask < 0 ? CloudShapeBit(CloudShape)
            : CloudShapeMask & (UdsCloudMask | ProceduralCloudMask);
        public int EnabledHighCloudShapes => HighCloudShapeMask < 0
            ? (HighClouds ? HighCloudShapeBit(HighCloudShape) : 0) : HighCloudShapeMask & 15;
        public bool HasMixedCloudShapes => (EnabledCloudShapes & (EnabledCloudShapes - 1)) != 0;
        public CloudSkyCloudShape EffectiveCloudShape
        {
            get
            {
                int enabled = EnabledCloudShapes;
                var preferred = ResolveCloudShape(CloudShape);
                if (enabled == 0 || (enabled & CloudShapeBit(preferred)) != 0)
                    return preferred;
                for (int shape = 6; shape <= 13; shape++)
                    if ((enabled & (1 << (shape - 6))) != 0) return (CloudSkyCloudShape)shape;
                return preferred;
            }
        }
        public float EffectiveHighCloudAltitude
        {
            get
            {
                if (CloudBodyEnabled && CloudBody != null)
                {
                    float yaw = CloudBodyRotation * Mathf.Deg2Rad;
                    return Mathf.Max(HighCloudAltitude, CloudSkyCloudBodyMaterial.MaximumAltitude(
                        CloudBodyCenter, CloudBody.SizeMeters,
                        new Vector4(Mathf.Cos(yaw), Mathf.Sin(yaw), 0f, 0f)) + 100f);
                }
                int selection = EnabledCloudShapes;
                bool hasUds = (selection & UdsCloudMask) != 0
                    && UdsSettings != null && UdsSettings.HasActiveClouds();
                bool hasVolumeSource = ReferenceCloudsEnabled && ReferenceCloudAssets != null
                    && ReferenceCloudAssets.IsComplete;
                float coverage = (selection & ~UdsCloudMask) != 0 || hasVolumeSource ? Coverage : 0f;
                if (hasUds)
                    coverage = 1f;
                if (hasUds && UdsSettings != null && UdsSettings.CbCoverage > 0.002f)
                {
                    float cbTop = Mathf.Max(0f, CloudBase) + Mathf.Max(2000f, UdsSettings.CbHeight);
                    return Mathf.Max(HighCloudAltitude, cbTop + 100f);
                }
                if (AnvilEnabled)
                {
                    float top = Mathf.Max(0f, AnvilBase) + 5280f * Mathf.Clamp(AnvilScale, 0.25f, 3f);
                    float altitude = Mathf.Max(HighCloudAltitude, top + 100f);
                    return GetEffectiveHighCloudAltitude(altitude, CloudBase, CloudThickness, hasUds ? 1f : 0f);
                }
                return GetEffectiveHighCloudAltitude(HighCloudAltitude, CloudBase, CloudThickness, coverage);
            }
        }

        public static float GetEffectiveHighCloudAltitude(float requestedAltitude,
            float cloudBase, float cloudThickness, float coverage)
        {
            float altitude = Mathf.Max(1f, requestedAltitude);
            return coverage > 0.00001f
                ? Mathf.Max(altitude, Mathf.Max(0f, cloudBase) + Mathf.Max(1f, cloudThickness) + 100f)
                : altitude;
        }

        public static CloudSkyCloudShape ResolveCloudShape(CloudSkyCloudShape shape)
        {
            switch (shape)
            {
                case CloudSkyCloudShape.FairWeatherCumulus:
                case CloudSkyCloudShape.Stratus:
                case CloudSkyCloudShape.Stratocumulus:
                case CloudSkyCloudShape.Nimbostratus:
                case CloudSkyCloudShape.ToweringCumulus:
                case CloudSkyCloudShape.Cumulonimbus:
                case CloudSkyCloudShape.DefaultCloudField:
                case CloudSkyCloudShape.UdsNative:
                    return shape;
                default:
                    return CloudSkyCloudShape.FairWeatherCumulus;
            }
        }

        public static bool IsSupportedHighCloudShape(CloudSkyHighCloudShape shape)
        {
            return shape == CloudSkyHighCloudShape.Cirrus
                || shape == CloudSkyHighCloudShape.Altocumulus
                || shape == CloudSkyHighCloudShape.Altostratus
                || shape == CloudSkyHighCloudShape.Noctilucent;
        }

        public void ClearCapturedCloudFamilySource()
        {
            capturedCloudFamilyProfileData = "";
            capturedCloudFamilyShape = 0;
        }

        public void EnableAuroraArtControls(double timeSeconds)
        {
            AuroraArtControls = true;
            if (AuroraArtInitialized) return;
            AuroraArtInitialized = true;
            AuroraMotionOriginSeconds = Math.Max(0d, timeSeconds);
            AuroraMotionPhase = Vector4.one * (float)(AuroraMotionOriginSeconds * AuroraSpeed * 0.12);
            AuroraMotionRates = Vector4.one;
            AuroraSwayAmount = AuroraFoldAmount = 1f;
            AuroraMainSoftness = AuroraCompanionSoftness = AuroraSoftness;
        }

        public void RebaseAuroraMotion(double timeSeconds, Vector4 previousRates, float previousSpeed)
        {
            if (!AuroraArtControls) return;
            double next = Math.Max(0d, timeSeconds);
            // Match CSNightAuroraMotion's float arithmetic before storing the phase.
            var velocity = new Vector4(
                Mathf.Clamp(previousRates.x, 0f, 8f),
                Mathf.Clamp(previousRates.y, 0f, 8f),
                Mathf.Clamp(previousRates.z, 0f, 8f),
                Mathf.Clamp(previousRates.w, 0f, 8f)) * Mathf.Clamp(previousSpeed, 0f, 2f);
            velocity.x *= 24f;
            velocity.y *= 3f;
            velocity.w = Mathf.Min(velocity.w, 1f);
            float elapsed = (float)next - (float)AuroraMotionOriginSeconds;
            AuroraMotionPhase += velocity * (elapsed * 0.12f);
            AuroraMotionOriginSeconds = next;
        }

        public static CloudSkyProfile CreateFromMaterial(Material source, string assetPath)
        {
            ValidateSource(source);
            ValidateNewAssetPath(assetPath);
            var profile = CreateInstance<CloudSkyProfile>();
            profile.name = Path.GetFileNameWithoutExtension(assetPath);
            profile.CaptureFromMaterial(source);
            profile.AuroraContinuous = true;
            profile.AuroraCoherent = true;
            try
            {
                CloudSkyBuilder.EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
                AssetDatabase.CreateAsset(profile, assetPath);
                profile.AttachSnapshot();
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
                return profile;
            }
            catch
            {
                if (!EditorUtility.IsPersistent(profile))
                {
                    if (profile.materialSnapshot != null)
                        DestroyImmediate(profile.materialSnapshot);
                    DestroyImmediate(profile);
                }
                throw;
            }
        }

        public CloudSkyProfile DuplicateToAsset(string assetPath)
        {
            if (materialSnapshot == null)
                throw new InvalidOperationException("This CloudSky profile has no captured material.");
            ValidateNewAssetPath(assetPath);
            var duplicate = Instantiate(this);
            duplicate.name = Path.GetFileNameWithoutExtension(assetPath);
            duplicate.materialSnapshot = new Material(materialSnapshot)
            {
                name = duplicate.name + " Material Snapshot",
                hideFlags = HideFlags.HideInHierarchy
            };
            ClearNightCloudLightingCache(duplicate.materialSnapshot);
            CloudSkyCloudFamilyProfile.ClearMaterial(duplicate.materialSnapshot);
            try
            {
                CloudSkyBuilder.EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
                AssetDatabase.CreateAsset(duplicate, assetPath);
                duplicate.AttachSnapshot();
                EditorUtility.SetDirty(duplicate);
                AssetDatabase.SaveAssets();
                return duplicate;
            }
            catch
            {
                if (!EditorUtility.IsPersistent(duplicate))
                {
                    DestroyImmediate(duplicate.materialSnapshot);
                    DestroyImmediate(duplicate);
                }
                throw;
            }
        }

        public void CaptureFromMaterial(Material source)
        {
            ValidateSource(source);
            if (source == materialSnapshot)
                throw new ArgumentException("Capture a source material, not the profile's owned snapshot.", nameof(source));
            CloudSkyCloudBodyMaterial.ValidateCapture(source);

            sourceMaterial = source;
            if (materialSnapshot == null)
            {
                materialSnapshot = new Material(source)
                {
                    name = name + " Material Snapshot",
                    hideFlags = HideFlags.HideInHierarchy
                };
                AttachSnapshot();
            }
            else
            {
                materialSnapshot.shader = source.shader;
                materialSnapshot.CopyPropertiesFromMaterial(source);
            }
            ClearNightCloudLightingCache(materialSnapshot);
            CloudSkyCloudFamilyProfile.ClearMaterial(materialSnapshot);

            Vector4 stored = source.GetVector("_SunDirection");
            Vector3 direction = new Vector3(stored.x, stored.y, stored.z);
            direction = direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector3.up;
            SunMode = CloudSkySunMode.Manual;
            ManualSunAzimuthDegrees = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            ManualSunElevationDegrees = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            ClockMaximumElevationDegrees = Mathf.Clamp(
                Mathf.Max(65f, Mathf.Abs(ManualSunElevationDegrees)), 1f, 90f);
            float maximumElevation = ClockMaximumElevationDegrees * Mathf.Deg2Rad;
            float orbitAngle = Mathf.PI - Mathf.Asin(Mathf.Clamp(
                direction.y / Mathf.Sin(maximumElevation), -1f, 1f));
            SolarTimeHours = Mathf.Repeat(6f + orbitAngle * Mathf.Rad2Deg / 15f, 24f);
            float orbitAzimuth = Mathf.Atan2(Mathf.Cos(orbitAngle),
                Mathf.Sin(orbitAngle) * Mathf.Cos(maximumElevation)) * Mathf.Rad2Deg;
            ClockHeadingDegrees = Mathf.DeltaAngle(0f, ManualSunAzimuthDegrees - orbitAzimuth);
            AnimationTimeSeconds = Math.Max(0d, source.GetFloat("_CloudTime"));
            WeatherProgress = 0f;
            WeatherPresetIndex = -1;
            Seed = 0;
            capturedSeedOffset = (Vector3)source.GetVector("_CloudSeedOffset");

            Coverage = source.GetFloat("_Coverage");
            CloudBase = source.GetFloat("_CloudBase");
            CloudThickness = source.GetFloat("_CloudThickness");
            Density = source.GetFloat("_Density");
            CloudType = source.GetFloat("_CloudType");
            ShapeErosion = source.GetFloat("_ShapeErosion");
            HeightShear = source.GetFloat("_HeightShear");
            BaseScale = source.GetFloat("_BaseScale");
            DetailScale = source.GetFloat("_DetailScale");
            DetailStrength = source.GetFloat("_DetailStrength");
            WeatherWorldSize = source.GetFloat("_WeatherWorldSize");
            Wind = source.GetVector("_Wind");
            CloudShape = ResolveCloudShape((CloudSkyCloudShape)Mathf.RoundToInt(source.GetFloat("_CloudShape")));
            CloudShapeMask = source.HasProperty("_CloudShapeMask") ? Mathf.RoundToInt(source.GetFloat("_CloudShapeMask")) : -1;
            CloudSkyCloudBodyMaterial.Capture(this, source);
            CloudSkyReferenceClouds.Capture(this, source);
            CloudSkyUdsClouds.Capture(this, source);
            AnvilEnabled = source.HasProperty("_AnvilDensity") && source.GetFloat("_AnvilDensity") > 0f;
            if (AnvilEnabled)
            {
                Vector4 volumeMin = source.GetVector("_AnvilVolumeMin");
                AnvilScale = source.GetVector("_AnvilVolumeSize").x / 11150f;
                AnvilPosition = new Vector2(volumeMin.x, volumeMin.z) + Vector2.one * (5575f * AnvilScale);
                AnvilBase = volumeMin.y + 80f * AnvilScale;
                AnvilDensity = source.GetFloat("_AnvilDensity");
            }
            Vector4 scatter = source.HasProperty("_AnvilScatter")
                ? source.GetVector("_AnvilScatter") : new Vector4(48000f, 0f, 17f, 0f);
            AnvilScatterEnabled = scatter.y > 1f;
            AnvilScatterWidth = scatter.x > 0f ? scatter.x : 48000f;
            AnvilScatterCount = AnvilScatterEnabled ? Mathf.RoundToInt(scatter.y) : 9;
            AnvilScatterSeed = Mathf.RoundToInt(scatter.z);
            CloudFamilyProfile = CloudSkyCloudFamilyProfile.FindSourceAsset(source);
            capturedCloudFamilyProfileData = source.GetTag(CloudSkyCloudFamilyProfile.DataTag, false, "");
            if (!CloudSkyCloudFamilyProfile.HasValidData(capturedCloudFamilyProfileData))
                capturedCloudFamilyProfileData = "";
            if (CloudFamilyProfile != null && !string.IsNullOrEmpty(capturedCloudFamilyProfileData)
                && CloudSkyCloudFamilyProfile.Encode(CloudFamilyProfile) != capturedCloudFamilyProfileData)
                CloudFamilyProfile = null;
            capturedCloudFamilyShape = (int)CloudShape;
            FairWeatherRefinement = source.HasProperty("_FairWeatherRefinement")
                ? source.GetFloat("_FairWeatherRefinement") : 0f;
            CloudDetailCarving = source.HasProperty("_CloudDetailCarving")
                ? source.GetFloat("_CloudDetailCarving") : 0f;
            CloudDetailWarp = source.HasProperty("_CloudDetailWarp")
                ? source.GetFloat("_CloudDetailWarp") : 0f;
            CloudMediumRecess = source.HasProperty("_CloudMediumRecess")
                ? source.GetFloat("_CloudMediumRecess") : 0f;
            LayerConnectivity = source.HasProperty("_LayerConnectivity")
                ? source.GetFloat("_LayerConnectivity") : 0.65f;
            LayerUndulation = source.HasProperty("_LayerUndulation")
                ? source.GetFloat("_LayerUndulation") : 0.4f;
            CloudBaseVariation = source.HasProperty("_CloudBaseVariation")
                ? source.GetFloat("_CloudBaseVariation") : 0.3f;
            ScudAmount = source.HasProperty("_ScudAmount")
                ? source.GetFloat("_ScudAmount") : 0.2f;
            TowerSpread = source.HasProperty("_TowerSpread")
                ? source.GetFloat("_TowerSpread") : 0.45f;
            CloudDevelopment = source.GetFloat("_CloudDevelopment");
            BottomFlattening = source.GetFloat("_BottomFlattening");
            BaseSoftness = source.GetFloat("_BaseSoftness");
            TopSoftness = source.GetFloat("_TopSoftness");
            VerticalStretch = source.GetFloat("_VerticalStretch");
            BillowStrength = source.GetFloat("_BillowStrength");
            BillowScale = source.GetFloat("_BillowScale");
            CloudEdgeWidth = source.GetFloat("_CloudEdgeWidth");
            WispyStrength = source.GetFloat("_WispyStrength");
            Turbulence = source.GetFloat("_Turbulence");
            WeatherVariation = source.GetFloat("_WeatherVariation");
            CellScale = source.GetFloat("_CellScale");
            AnvilHeight = source.GetFloat("_AnvilHeight");
            AnvilSpread = source.GetFloat("_AnvilSpread");
            SunColor = source.GetColor("_SunColor");
            SunIntensity = source.GetFloat("_SunIntensity");
            SunAngularRadius = source.GetFloat("_SunAngularRadius");
            MoonEnabled = source.HasProperty("_MoonEnabled") && source.GetFloat("_MoonEnabled") > 0.5f;
            if (source.HasProperty("_MoonDirection"))
            {
                Vector4 storedMoon = source.GetVector("_MoonDirection");
                Vector3 moon = new Vector3(storedMoon.x, storedMoon.y, storedMoon.z);
                moon = moon.sqrMagnitude > 1e-8f ? moon.normalized : Vector3.up;
                MoonAzimuth = Mathf.Repeat(Mathf.Atan2(moon.x, moon.z) * Mathf.Rad2Deg, 360f);
                MoonElevation = Mathf.Asin(Mathf.Clamp(moon.y, -1f, 1f)) * Mathf.Rad2Deg;
                MoonAlbedo = source.GetTexture("_MoonAlbedoTex") as Texture2D;
                MoonColor = source.GetColor("_MoonColor");
                MoonIntensity = source.GetFloat("_MoonIntensity");
                MoonDiskIntensity = source.GetFloat("_MoonDiskIntensity");
                MoonAngularRadius = source.GetFloat("_MoonAngularRadius");
                MoonRotation = source.GetFloat("_MoonRotation");
                MoonPhaseFromSun = source.GetFloat("_MoonPhaseFromSun") > 0.5f;
                MoonPhaseAngle = source.GetFloat("_MoonPhaseAngle");
            }
            if (source.HasProperty("_StarsEnabled"))
            {
                StarsEnabled = source.GetFloat("_StarsEnabled") > 0.5f;
                StarIntensity = source.GetFloat("_StarIntensity");
                StarDensity = source.GetFloat("_StarDensity");
                StarSize = source.GetFloat("_StarSize");
                StarScintillation = source.HasProperty("_StarScintillation") ? source.GetFloat("_StarScintillation") : 0.15f;
                StarSeed = Mathf.RoundToInt(source.GetFloat("_StarSeed"));
                StarRotation = source.GetVector("_StarRotation");
                StarsAutomaticVisibility = source.GetFloat("_StarsAutomaticVisibility") > 0.5f;
                GalaxyEnabled = source.GetFloat("_GalaxyEnabled") > 0.5f;
                GalaxyIntensity = source.GetFloat("_GalaxyIntensity");
                GalaxyWidth = source.GetFloat("_GalaxyWidth");
                GalaxyDust = source.GetFloat("_GalaxyDust");
                GalaxyDetail = source.GetFloat("_GalaxyDetail");
            }
            if (source.HasProperty("_StarSource"))
            {
                RealStars = source.GetFloat("_StarSource") > 0.5f;
                RealStarData = source.GetTexture("_RealStarData") as Texture2D;
                StarLimitMagnitude = source.GetFloat("_StarLimitMagnitude");
                float galSrc = source.GetFloat("_GalaxySource");
                ObservedGalaxy = true;
                GalaxyMapMode = galSrc > 1.5f
                    ? CloudSkyGalaxyMapMode.NasaSvs2020CleanHdr
                    : CloudSkyGalaxyMapMode.EsoGalacticPanorama;
                if (GalaxyMapMode == CloudSkyGalaxyMapMode.EsoGalacticPanorama)
                    GalaxyPanorama = source.GetTexture("_ObservedGalaxyTex") as Texture2D;
                GalaxySaturation = source.GetFloat("_GalaxySaturation");
                GalaxyContrast = source.GetFloat("_GalaxyContrast");
                if (source.GetFloat("_CelestialMode") == (float)CloudSkySunMode.Astronomical)
                {
                    Vector4 date = source.GetVector("_CelestialDate");
                    Vector4 observer = source.GetVector("_CelestialObserver");
                    CalendarYear = Mathf.RoundToInt(date.x);
                    CalendarMonth = Mathf.RoundToInt(date.y);
                    CalendarDay = Mathf.RoundToInt(date.z);
                    SolarTimeHours = date.w;
                    Latitude = observer.x; Longitude = observer.y;
                    UtcOffsetHours = observer.z; WorldNorthDegrees = observer.w;
                    SunMode = CloudSkySunMode.Astronomical;
                    Vector4 exposure = source.GetVector("_CelestialExposure");
                    Exposure = exposure.x; NightExposure = exposure.y;
                    DayNightExposure = exposure.z > 0.5f;
                }
            }
            CaptureNightSettings(source);
            Exposure = source.GetFloat("_Exposure");
            TwilightAutoExposure = source.HasProperty("_TwilightAutoExposure")
                ? source.GetFloat("_TwilightAutoExposure") : 0.80f;
            TwilightBlueClarity = source.HasProperty("_TwilightBlueClarity")
                ? source.GetFloat("_TwilightBlueClarity") : 0.55f;
            if (UsesAstronomicalTime)
                Exposure = source.GetVector("_CelestialExposure").x;
            ToneMap = source.GetFloat("_ToneMap") > 0.5f;
            AtmosphereAltitude = source.GetFloat("_AtmosphereAltitude");
            GroundColor = source.GetColor("_GroundColor");
            AtmosphereModel = (CloudSkyAtmosphereModel)Mathf.RoundToInt(source.GetFloat("_AtmosphereModel"));
            AirDensity = source.GetFloat("_AirDensity");
            AerosolDensity = source.GetFloat("_AerosolDensity");
            OzoneDensity = source.GetFloat("_OzoneDensity");
            if (source.HasProperty("_AtmosphereParams"))
            {
                Vector4 ap = source.GetVector("_AtmosphereParams");
                AerosolScaleHeightKm = ap.x > 0.05f ? ap.x : 0.80f;
                AerosolSingleScatteringAlbedo = ap.y > 0.05f ? ap.y : 0.972f;
                SolarPhysicalOptics = Mathf.Clamp01(ap.z);
                SceneAerialPerspective = Mathf.Clamp(ap.w, 0f, 2f);
            }
            VrchatDynamicSky = source.HasProperty("_DynamicAtmosphere") && source.GetFloat("_DynamicAtmosphere") > 0.5f;
            CloudTint = source.GetColor("_CloudTint");
            Extinction = source.GetFloat("_Extinction");
            ForwardScattering = source.GetFloat("_ForwardScattering");
            BackwardScattering = source.GetFloat("_BackwardScattering");
            MultipleScattering = source.GetFloat("_MultipleScattering");
            InternalDiffusion = source.GetFloat("_DiffuseField") > 0.5f;
            DiffusionModel = source.HasProperty("_DiffusionModel")
                ? (CloudSkyDiffusionModel)Mathf.RoundToInt(source.GetFloat("_DiffusionModel")) : 0;
            CloudCoreDetail = source.HasProperty("_CloudCoreDetail") ? source.GetFloat("_CloudCoreDetail") : 0f;
            DiffusionReferenceLength = source.HasProperty("_DiffusionReferenceLength")
                ? source.GetFloat("_DiffusionReferenceLength") : 100f;
            DiffusionHigherOrders = source.HasProperty("_DiffusionHigherOrders")
                ? source.GetFloat("_DiffusionHigherOrders") : .25f;
            DiffuseIntensity = source.GetFloat("_DiffuseIntensity");
            AmbientIntensity = source.GetFloat("_AmbientIntensity");
            SunCloudIntensity = source.HasProperty("_SunCloudIntensity")
                ? source.GetFloat("_SunCloudIntensity") : 1f;
            MoonCloudIntensity = source.HasProperty("_MoonCloudIntensity")
                ? source.GetFloat("_MoonCloudIntensity") : 3f;
            StarCloudIntensity = source.HasProperty("_StarCloudIntensity")
                ? source.GetFloat("_StarCloudIntensity") : 1.35f;
            NightCloudAmbient = source.HasProperty("_NightCloudAmbient")
                ? source.GetFloat("_NightCloudAmbient") : 0.012f;
            NightCloudTopColor = source.HasProperty("_NightCloudTopColor")
                ? source.GetColor("_NightCloudTopColor") : new Color(0.32f, 0.42f, 0.65f);
            CloudLightPollution = source.HasProperty("_CloudLightPollution")
                ? source.GetFloat("_CloudLightPollution") : 0f;
            NightCloudBottomColor = source.HasProperty("_NightCloudBottomColor")
                ? source.GetColor("_NightCloudBottomColor") : new Color(1f, 0.65f, 0.38f);
            AuroraCloudIntensity = source.HasProperty("_AuroraCloudIntensity")
                ? source.GetFloat("_AuroraCloudIntensity") : 1f;
            AirglowCloudIntensity = source.HasProperty("_AirglowCloudIntensity")
                ? source.GetFloat("_AirglowCloudIntensity") : 1f;
            PowderStrength = source.GetFloat("_PowderStrength");
            AerialPerspective = source.GetFloat("_AerialPerspective");
            CloudLightShafts = source.HasProperty("_CloudLightShafts") ? source.GetFloat("_CloudLightShafts") : 0f;
            Vector4 precip = source.HasProperty("_WeatherPrecip")
                ? source.GetVector("_WeatherPrecip") : new Vector4(0f, 0f, 0f, 0.45f);
            RainIntensity = Mathf.Clamp01(precip.x);
            SnowIntensity = Mathf.Clamp01(precip.y);
            VirgaIntensity = precip.z;
            PrecipWindTilt = precip.w;
            if (source.HasProperty("_Rainbow"))
            {
                Vector4 rainbow = source.GetVector("_Rainbow");
                Vector4 meteor = source.GetVector("_Meteor");
                Vector4 radiant = source.GetVector("_MeteorRadiant");
                Vector4 flare = source.GetVector("_LensFlare");
                int bowFlags = Mathf.RoundToInt(rainbow.w);
                RainbowEnabled = (bowFlags & 1) != 0;
                SecondaryRainbowEnabled = (bowFlags & 2) != 0;
                RainbowIntensity = rainbow.x;
                SecondaryRainbowIntensity = rainbow.y;
                RainbowWidth = rainbow.z;
                SecondaryRainbowOwnPose = (bowFlags & 4) != 0;
                Vector4 pose = source.GetVector("_RainbowPose");
                RainbowAzimuthOffset = pose.x;
                RainbowElevationOffset = pose.y;
                RainbowRotation = pose.z;
                RainbowArcLength = pose.w;
                Vector4 secondaryPose = source.GetVector("_SecondaryBowPose");
                SecondaryRainbowAzimuthOffset = secondaryPose.x;
                SecondaryRainbowElevationOffset = secondaryPose.y;
                SecondaryRainbowRotation = secondaryPose.z;
                SecondaryRainbowArcLength = secondaryPose.w;
                MeteorShowerEnabled = meteor.w > 0.5f;
                MeteorRate = meteor.x;
                MeteorBrightness = meteor.y;
                MeteorFireballRatio = meteor.z;
                MeteorRadiantElevation = radiant.x;
                MeteorRadiantAzimuth = radiant.y;
                if (source.HasProperty("_StormLightning"))
                {
                    Vector4 stLight = source.GetVector("_StormLightning");
                    LightningEnabled = stLight.x > 0.001f;
                    if (LightningEnabled) LightningIntensity = stLight.x;
                    LightningFrequency = stLight.y > 0f ? stLight.y : 0.42f;
                    LightningBoltAmount = stLight.z;
                    LightningRadiusMeters = stLight.w > 100f ? stLight.w : 3800f;
                }
                if (source.HasProperty("_StormLightningColor"))
                    LightningColor = source.GetColor("_StormLightningColor");
                LightningSceneBounce = source.HasProperty("_StormSceneBounce")
                    ? Mathf.Clamp(source.GetFloat("_StormSceneBounce"), 0f, 2.5f) : 1.0f;
                if (source.HasProperty("_WeatherHeightFog"))
                {
                    Vector4 whf = source.GetVector("_WeatherHeightFog");
                    HeightFogDensity = Mathf.Clamp(whf.x, 0f, 1.5f);
                    HeightFogFalloff = whf.y > 1f ? Mathf.Clamp(whf.y, 15f, 600f) : 85f;
                    HeightFogBaseAltitude = Mathf.Clamp(whf.z, -200f, 1500f);
                    HeightFogValleyBillow = Mathf.Clamp01(whf.w);
                }
                if (source.HasProperty("_WeatherFogTint"))
                    HeightFogTint = source.GetColor("_WeatherFogTint");
                if (source.HasProperty("_WeatherSpecialAtmos"))
                {
                    Vector4 wsa = source.GetVector("_WeatherSpecialAtmos");
                    DustHazeIntensity = Mathf.Clamp(wsa.y, 0f, 1.5f);
                    HeightFogMaxDistanceKm = wsa.z > 0.5f ? Mathf.Clamp(wsa.z, 2f, 50f) : 24f;
                    WeatherGroundLevelY = Mathf.Abs(wsa.w) > 0.0001f || wsa.z > 0.5f ? wsa.w : -3f;
                }
                WeatherCycleEnabled = false;
                WeatherCyclePeriodMinutes = 12f;
                WeatherCycleManualPhase = -0.01f;
                WeatherCycleMode = 0;
                RainbowAutoCoupling = source.HasProperty("_RainbowAutoCoupling")
                    ? Mathf.Clamp(source.GetFloat("_RainbowAutoCoupling"), 0f, 2f) : 0f;
                if (source.HasProperty("_LunarOptics"))
                {
                    Vector4 lo = source.GetVector("_LunarOptics");
                    LunarOpticsEnabled = lo.w > 0.5f;
                    LunarCoronaIntensity = lo.z > 0.1f ? Mathf.Clamp(lo.x, 0f, 2f) : 1.0f;
                    LunarHalo22Intensity = lo.z > 0.1f ? Mathf.Clamp(lo.y, 0f, 2f) : 0.85f;
                    LunarCoronaRadiusScale = lo.z > 0.1f ? Mathf.Clamp(lo.z, 0.5f, 2f) : 1.0f;
                }
                if (source.HasProperty("_ContrailParams"))
                {
                    Vector4 cp = source.GetVector("_ContrailParams");
                    ContrailIntensity = Mathf.Clamp(cp.x, 0f, 2f);
                    ContrailCount = cp.y >= 1f ? Mathf.Clamp(Mathf.RoundToInt(cp.y), 1, 4) : 2;
                    ContrailSpread = cp.y >= 1f ? Mathf.Clamp01(cp.z) : 0.55f;
                    ContrailHeading = cp.y >= 1f ? Mathf.Repeat(cp.w, 360f) : 42f;
                }
                LensFlareEnabled = flare.z > 0.5f;
                LensFlareIntensity = flare.x;
                LensFlareSize = flare.y;
                Vector4 flareLook = source.GetVector("_LensFlareLook");
                LensFlareGlow = flareLook.x;
                LensFlareGhosts = flareLook.y;
                LensFlareRing = flareLook.z;
                LensFlareStreak = flareLook.w;
                Vector4 flareDetail = source.GetVector("_LensFlareDetail");
                LensFlareStar = flareDetail.x;
                LensFlareColorSplit = flareDetail.y;
                LensFlareGhostSpacing = flareDetail.z;
                LensFlareRotation = flareDetail.w;
            }
            CloudSkyIceHalos.Capture(source, out IceHaloMask, out IceHaloStrengths, out IceHaloFreeElevation);
            HighClouds = source.GetFloat("_HighClouds") > 0.5f && !ReferenceBackgroundClouds;
            HighCloudCoverage = source.GetFloat("_HighCloudCoverage");
            HighCloudAltitude = source.GetFloat("_HighCloudAltitude");
            HighCloudOpacity = source.GetFloat("_HighCloudOpacity");
            HighCloudShape = (CloudSkyHighCloudShape)Mathf.RoundToInt(source.GetFloat("_HighCloudShape"));
            HighCloudShapeMask = source.HasProperty("_HighCloudShapeMask")
                ? Mathf.RoundToInt(source.GetFloat("_HighCloudShapeMask")) : -1;
            HighClouds = HighCloudShapeMask >= 0 ? EnabledHighCloudShapes != 0
                : HighClouds && IsSupportedHighCloudShape(HighCloudShape);
            HighCloudScale = source.GetFloat("_HighCloudScale");
            HighCloudRotation = source.GetFloat("_HighCloudRotation");
            HighCloudDetail = source.GetFloat("_HighCloudDetail");
            HighCloudThickness = source.HasProperty("_HighCloudThickness")
                ? source.GetFloat("_HighCloudThickness") : 700f;
            HighCloudFibers = source.HasProperty("_HighCloudFibers")
                ? source.GetFloat("_HighCloudFibers") : 0.6f;
            HighCloudCurl = source.HasProperty("_HighCloudCurl")
                ? source.GetFloat("_HighCloudCurl") : 0.45f;
            HighCloudWindShear = source.HasProperty("_HighCloudWindShear")
                ? source.GetFloat("_HighCloudWindShear") : 0.35f;
            HighCloudLayers = source.HasProperty("_HighCloudLayers")
                ? Mathf.RoundToInt(source.GetFloat("_HighCloudLayers")) : 20;
            HighCloudFiberElongation = source.HasProperty("_HighCloudFiberElongation")
                ? source.GetFloat("_HighCloudFiberElongation") : 0f;
            HighCloudSoftness = source.HasProperty("_HighCloudSoftness")
                ? source.GetFloat("_HighCloudSoftness") : 0f;
            HighCloudLayerScatter = source.HasProperty("_HighCloudLayerScatter")
                ? source.GetFloat("_HighCloudLayerScatter") : 0f;
            HighCloudIndependentWind = source.HasProperty("_HighCloudIndependentWind")
                ? source.GetFloat("_HighCloudIndependentWind") : 0f;
            HighCloudWindDirection = source.HasProperty("_HighCloudWindDirection")
                ? source.GetFloat("_HighCloudWindDirection") : 0f;
            HighCloudWindSpeed = source.HasProperty("_HighCloudWindSpeed")
                ? source.GetFloat("_HighCloudWindSpeed") : 0f;
            HighCloudTint = source.HasProperty("_HighCloudTint")
                ? source.GetColor("_HighCloudTint") : Color.white;
            HighCloudLightResponse = source.HasProperty("_HighCloudLightResponse")
                ? source.GetFloat("_HighCloudLightResponse") : 1f;
            HighCloudHorizonFade = source.HasProperty("_HighCloudHorizonFade")
                ? source.GetFloat("_HighCloudHorizonFade") : 0f;
            Vector4 acParams = source.HasProperty("_HighCloudAcParams")
                ? source.GetVector("_HighCloudAcParams") : new Vector4(1f, 0.5f, 1f, 1f);
            bool hasValidAcParams = acParams.x > 0.001f;
            if (!hasValidAcParams)
                acParams = new Vector4(1f, 0.5f, 1f, 1f);
            AltocumulusDensity = Mathf.Clamp(acParams.x, 0.2f, 3f);
            AltocumulusCohesion = Mathf.Clamp01(acParams.y);
            AltocumulusBillowContrast = Mathf.Clamp(acParams.z, 0f, 1.5f);
            AltocumulusElongation = Mathf.Clamp(acParams.w, 0.5f, 2.5f);
            AltocumulusSelfShadow = hasValidAcParams && source.HasProperty("_HighCloudAcShadow")
                ? Mathf.Clamp(source.GetFloat("_HighCloudAcShadow"), 0f, 2f) : 1f;
            HighCloudTexture = source.HasProperty("_HighCloudTex")
                ? source.GetTexture("_HighCloudTex") as Texture2D : null;
            ViewSamples = Mathf.RoundToInt(source.GetFloat("_ViewSteps"));
            SunSamples = Mathf.RoundToInt(source.GetFloat("_LightSteps"));
            SkySteps = Mathf.RoundToInt(source.GetFloat("_SkySteps"));
            MaxCloudDistance = source.GetFloat("_MaxCloudDistance");
            MirrorQuality = source.GetFloat("_MirrorQuality");
            materialSnapshot.SetFloat("_CloudShape", (int)CloudShape);
            CloudSkyBuilder.SetFeature(materialSnapshot, "_HighClouds", "_CLOUDSKY_HIGH",
                EnabledHighCloudShapes != 0 || ContrailIntensity > 0.005f || CloudSkyReferenceClouds.HasBackground(source));
            version = CurrentVersion;
            EditorUtility.SetDirty(this);
            EditorUtility.SetDirty(materialSnapshot);
        }

        public Vector3 GetSunDirection()
        {
            if (UsesAstronomicalTime)
                return CloudSkyCelestialClock.Evaluate(this).Sun;
            if (SunMode == CloudSkySunMode.Manual)
            {
                float azimuth = ManualSunAzimuthDegrees * Mathf.Deg2Rad;
                float elevation = Mathf.Clamp(ManualSunElevationDegrees, -90f, 180f) * Mathf.Deg2Rad;
                float horizontal = Mathf.Cos(elevation);
                return new Vector3(Mathf.Sin(azimuth) * horizontal, Mathf.Sin(elevation),
                    Mathf.Cos(azimuth) * horizontal).normalized;
            }

            return GetClockDirection(SolarTimeHours);
        }

        private Vector3 GetClockDirection(float hours)
        {
            // The shared artistic orbit is periodic; it is not a geographical ephemeris.
            float angle = (Mathf.Repeat(hours, 24f) - 6f) * 15f * Mathf.Deg2Rad;
            float maximumElevation = Mathf.Clamp(ClockMaximumElevationDegrees, 1f, 90f) * Mathf.Deg2Rad;
            Vector3 orbit = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * Mathf.Sin(maximumElevation),
                Mathf.Sin(angle) * Mathf.Cos(maximumElevation));
            return Quaternion.AngleAxis(ClockHeadingDegrees, Vector3.up) * orbit;
        }

        public void EnableUnifiedTime()
        {
            if (UsesUnifiedTime)
                return;

            Vector3 sun = GetSunDirection();
            Vector3 moon = GetMoonDirection();
            Vector3 lunarSun = GetMoonSunDirection();
            float phase = Mathf.Acos(Mathf.Clamp(Vector3.Dot(-moon, lunarSun), -1f, 1f));
            float baseCycle = 0.5f - phase / (2f * Mathf.PI);
            float previousMoonRotation = GetEffectiveMoonRotation();
            bool preserveMoon = MoonEnabled && moon.y > 0f && (SunIntensity <= 0f || sun.y < -0.06f);
            bool fitOrbit = SunMode == CloudSkySunMode.Manual;
            if (fitOrbit)
            {
                Vector3 anchor = preserveMoon ? moon : sun;
                float elevation = Mathf.Asin(Mathf.Clamp(anchor.y, -1f, 1f)) * Mathf.Rad2Deg;
                ClockMaximumElevationDegrees = Mathf.Clamp(
                    Mathf.Max(ClockMaximumElevationDegrees, Mathf.Abs(elevation)), 1f, 90f);
                float maximum = ClockMaximumElevationDegrees * Mathf.Deg2Rad;
                float angle = Mathf.PI - Mathf.Asin(Mathf.Clamp(anchor.y / Mathf.Sin(maximum), -1f, 1f));
                float azimuth = Mathf.Atan2(anchor.x, anchor.z) * Mathf.Rad2Deg;
                float orbitAzimuth = Mathf.Atan2(Mathf.Cos(angle),
                    Mathf.Sin(angle) * Mathf.Cos(maximum)) * Mathf.Rad2Deg;
                ClockHeadingDegrees = Mathf.DeltaAngle(0f, azimuth - orbitAzimuth);
                SolarTimeHours = Mathf.Repeat(6f + angle * Mathf.Rad2Deg / 15f, 24f);
            }
            MoonCycle = Vector3.Dot(Vector3.Cross(lunarSun, moon), GetClockOrbitNormal()) > 0f
                ? 1f - baseCycle : baseCycle;
            if (preserveMoon && fitOrbit)
                SolarTimeHours = Mathf.Repeat(SolarTimeHours + 24f * MoonCycle, 24f);
            if (preserveMoon)
            {
                NightExposure = Exposure;
                Exposure = 0.75f;
            }
            // Inspection-only night presets may have deliberately disabled their solar source.
            if (SunIntensity <= 0f)
                SunIntensity = 14f;
            if (MoonAlbedo == null)
                MoonAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/CloudSky/Textures/Celestial/lroc_color_poles_1k.jpg");
            MoonEnabled = true;
            DayNightExposure = true;
            SunMode = CloudSkySunMode.UnifiedClock;
            MoonRotation = Mathf.Repeat(previousMoonRotation - GetMoonOrbitRotation(), 360f);
        }

        private Vector3 GetClockOrbitNormal()
        {
            float maximum = Mathf.Clamp(ClockMaximumElevationDegrees, 1f, 90f) * Mathf.Deg2Rad;
            return Quaternion.AngleAxis(ClockHeadingDegrees, Vector3.up)
                * new Vector3(0f, -Mathf.Cos(maximum), Mathf.Sin(maximum));
        }

        private float GetMoonOrbitRotation()
        {
            Vector3 moon = GetMoonDirection();
            Vector3 referenceUp = Mathf.Abs(moon.y) < 0.999f ? Vector3.up : Vector3.forward;
            Vector3 currentRight = Vector3.Cross(referenceUp, moon).normalized;
            Vector3 stableRight = Vector3.Cross(GetClockOrbitNormal(), moon).normalized;
            return Vector3.SignedAngle(currentRight, stableRight, moon);
        }

        internal float GetEffectiveMoonRotation()
        {
            if (UsesAstronomicalTime)
                return Mathf.Repeat(CloudSkyCelestialClock.MoonRotation(this), 360f);
            // Match the shader's local basis while carrying lunar north smoothly through the zenith.
            return Mathf.Repeat(MoonRotation + (UsesUnifiedTime ? GetMoonOrbitRotation() : 0f), 360f);
        }

        public float GetDisplayExposure()
        {
            float dayExposure = Mathf.Clamp(Exposure, 0.1f, 12f);
            if (!UsesUnifiedTime || !DayNightExposure)
                return dayExposure;
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                Mathf.Sin(-8f * Mathf.Deg2Rad), Mathf.Sin(6f * Mathf.Deg2Rad), GetSunDirection().y));
            return Mathf.Lerp(Mathf.Clamp(NightExposure, 0.1f, 4f), dayExposure, day);
        }

        public float GetEffectiveDisplayExposure()
        {
            float baseExp = GetDisplayExposure();
            float autoStrength = Mathf.Clamp01(TwilightAutoExposure);
            if (autoStrength <= 0.0001f)
                return baseExp;
            float sunY = GetSunDirection().y;
            float tDusk = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.025f, 0.108f, sunY));
            float tBlue = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.100f, -0.008f, sunY));
            float stops = (tDusk * 1.05f + tBlue * (1.15f + Mathf.Clamp01(TwilightBlueClarity) * 0.45f)) * autoStrength;
            bool nightActive = MoonEnabled || StarsEnabled || GalaxyEnabled || NightAtmosphere || AuroraEnabled;
            if (nightActive)
            {
                float deepNight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.175f, -0.095f, sunY));
                float nightTarget = Mathf.Max(stops * 0.92f, 2.25f * autoStrength);
                stops = Mathf.Lerp(stops, nightTarget, deepNight);
            }
            return baseExp * Mathf.Pow(2f, stops);
        }

        public Vector3 GetSeedOffset()
        {
            if (Seed == 0)
                return capturedSeedOffset;
            uint seed = unchecked((uint)Seed);
            float scale = EffectiveCloudShape == CloudSkyCloudShape.UdsNative
                ? Mathf.Max((UdsSettings ?? new CloudSkyUdsSettings()).FormationScale, 100f)
                : Mathf.Max(WeatherWorldSize, 1000f);
            return capturedSeedOffset + new Vector3((HashToUnit(seed ^ 0xA341316Cu) - 0.5f) * scale, 0f,
                (HashToUnit(seed ^ 0xC8013EA4u) - 0.5f) * scale);
        }

        public Vector3 GetMoonDirection()
        {
            if (UsesAstronomicalTime)
                return CloudSkyCelestialClock.Evaluate(this).Moon;
            if (UsesUnifiedTime)
                return GetClockDirection(SolarTimeHours - 24f * Mathf.Repeat(MoonCycle, 1f));
            float azimuth = MoonAzimuth * Mathf.Deg2Rad;
            float elevation = Mathf.Clamp(MoonElevation, -90f, 180f) * Mathf.Deg2Rad;
            float horizontal = Mathf.Cos(elevation);
            return new Vector3(Mathf.Sin(azimuth) * horizontal, Mathf.Sin(elevation),
                Mathf.Cos(azimuth) * horizontal).normalized;
        }

        public Vector3 GetMoonSunDirection()
        {
            return EvaluateMoonSunDirection(GetMoonDirection(), GetSunDirection(),
                UsesUnifiedTime || MoonPhaseFromSun, MoonPhaseAngle);
        }

        internal static Vector3 EvaluateMoonSunDirection(Vector3 moon, Vector3 sun, bool fromSun, float phaseAngle)
        {
            if (fromSun)
                return sun;
            Vector3 tangent = Vector3.Cross(Vector3.up, moon);
            if (tangent.sqrMagnitude < 1e-6f)
                tangent = Vector3.Cross(Vector3.forward, moon);
            float phase = Mathf.Clamp(phaseAngle, 0f, 180f) * Mathf.Deg2Rad;
            return (-moon * Mathf.Cos(phase) + tangent.normalized * Mathf.Sin(phase)).normalized;
        }

        public float GetMoonPhaseBrightness()
        {
            return EvaluateMoonPhaseBrightness(GetMoonDirection(), GetMoonSunDirection());
        }

        internal static float EvaluateMoonPhaseBrightness(Vector3 moon, Vector3 moonSun)
        {
            double cosine = Math.Max(-1d, Math.Min(1d,
                Vector3.Dot(-moon, moonSun)));
            double phase = Math.Acos(cosine);
            if (phase <= 1e-6d)
                return 1f;
            if (phase >= Math.PI - 1e-6d)
                return 0f;
            // Jensen et al. 2001, Eq. 5: integrated Lommel-Seeliger phase response.
            double value = 1d - Math.Sin(phase * 0.5d) * Math.Tan(phase * 0.5d)
                * Math.Log(1d / Math.Tan(phase * 0.25d));
            return Mathf.Clamp01((float)value);
        }

        public void ApplyCloudPreset(CloudSkyCloudShape shape)
        {
            CloudCompositionIndex = -1;
            WeatherPresetIndex = -1;
            ReferenceCloudsEnabled = false;
            CloudShape = ResolveCloudShape(shape);
            CloudShapeMask = -1;
            CloudFamilyProfile = null;
            ClearCapturedCloudFamilySource();
            FairWeatherRefinement = 0f;
            CloudDetailCarving = 0f;
            CloudDetailWarp = 0f;
            CloudMediumRecess = 0f;
            CloudDevelopment = 0.85f;
            BottomFlattening = 0.75f;
            BaseSoftness = 0.055f;
            TopSoftness = 0.18f;
            VerticalStretch = 1f;
            BillowStrength = 0.75f;
            WispyStrength = 0.2f;
            Turbulence = 0.18f;
            WeatherVariation = 0.4f;
            CellScale = 5000f;
            BillowScale = 1600f;
            CloudEdgeWidth = 0.04f;
            AnvilHeight = 0.72f;
            AnvilSpread = 0.65f;
            LayerConnectivity = 0.65f;
            LayerUndulation = 0.4f;
            CloudBaseVariation = 0.3f;
            ScudAmount = 0.2f;
            TowerSpread = 0.45f;
            switch (CloudShape)
            {
                case CloudSkyCloudShape.Stratus:
                    Coverage = 0.91f; CloudBase = 900f; CloudThickness = 950f;
                    Density = 1.5f; BaseScale = 10000f; DetailScale = 1300f;
                    ShapeErosion = 0.2f; DetailStrength = 0.18f;
                    BottomFlattening = 0.92f; TopSoftness = 0.32f;
                    BillowStrength = 0.15f; WispyStrength = 0.08f;
                    WeatherVariation = 0.18f; HeightShear = 0.08f;
                    LayerConnectivity = 0.88f; LayerUndulation = 0.3f;
                    CloudBaseVariation = 0.2f; Turbulence = 0.14f;
                    break;
                case CloudSkyCloudShape.Stratocumulus:
                    Coverage = 0.66f; CloudBase = 1400f; CloudThickness = 1500f;
                    Density = 1.6f; BaseScale = 4300f; DetailScale = 700f;
                    ShapeErosion = 0.55f; DetailStrength = 0.42f;
                    BottomFlattening = 0.45f; BillowStrength = 0.48f; VerticalStretch = 0.8f;
                    BillowScale = 1900f; CloudEdgeWidth = 0.09f;
                    WispyStrength = 0.12f; WeatherVariation = 0.72f;
                    HeightShear = 0.1f; CellScale = 5500f;
                    LayerConnectivity = 0.68f; LayerUndulation = 0.82f;
                    CloudBaseVariation = 0.5f; Turbulence = 0.42f;
                    break;
                case CloudSkyCloudShape.Nimbostratus:
                    Coverage = 0.96f; CloudBase = 700f; CloudThickness = 3600f;
                    Density = 2.6f; BaseScale = 14000f; DetailScale = 1000f;
                    ShapeErosion = 0.3f; DetailStrength = 0.3f;
                    CloudDevelopment = 0.96f; BottomFlattening = 0.72f;
                    TopSoftness = 0.26f; BillowStrength = 0.3f;
                    WispyStrength = 0.2f; Turbulence = 0.24f;
                    WeatherVariation = 0.28f; HeightShear = 0.12f;
                    LayerConnectivity = 0.95f; LayerUndulation = 0.55f;
                    CloudBaseVariation = 0.42f; ScudAmount = 0.42f;
                    break;
                case CloudSkyCloudShape.FairWeatherCumulus:
                    Coverage = 0.60f; CloudBase = 1600f; CloudThickness = 2800f;
                    Density = 2.0f; BaseScale = 7000f; DetailScale = 450f;
                    ShapeErosion = 0.65f; DetailStrength = 0.62f;
                    CloudDevelopment = 0.95f; BottomFlattening = 0.72f;
                    BaseSoftness = 0.075f; TopSoftness = 0.16f;
                    VerticalStretch = 0.9f; BillowStrength = 0.85f;
                    Turbulence = 0.38f; WeatherVariation = 0.65f;
                    WispyStrength = 0.12f; HeightShear = 0.06f;
                    BillowScale = 1600f; CloudEdgeWidth = 0.04f;
                    break;
                case CloudSkyCloudShape.DefaultCloudField:
                    Coverage = 0.46f; CloudBase = 1650f; CloudThickness = 1400f;
                    Density = 1.9f; BaseScale = 7000f; DetailScale = 850f;
                    WeatherWorldSize = 42000f; ShapeErosion = 0.42f; DetailStrength = 0.36f;
                    CloudDevelopment = 0.78f; BottomFlattening = 0.72f;
                    BaseSoftness = 0.065f; TopSoftness = 0.22f;
                    VerticalStretch = 0.9f; BillowStrength = 0.52f;
                    BillowScale = 2400f; CloudEdgeWidth = 0.11f;
                    WispyStrength = 0.14f; Turbulence = 0.2f;
                    WeatherVariation = 0.55f; HeightShear = 0.08f;
                    LayerConnectivity = 0.82f; LayerUndulation = 0.48f;
                    CloudBaseVariation = 0.2f; CloudDetailCarving = 0.25f;
                    CloudDetailWarp = 0.2f; CloudMediumRecess = 0.18f;
                    CellScale = 9000f;
                    break;
                case CloudSkyCloudShape.ToweringCumulus:
                    Coverage = 0.66f; CloudBase = 1500f; CloudThickness = 6500f;
                    Density = 2.3f; BaseScale = 5200f; DetailScale = 600f;
                    ShapeErosion = 0.75f; DetailStrength = 0.55f;
                    CloudDevelopment = 1f; VerticalStretch = 1.2f;
                    BillowStrength = 0.85f; WispyStrength = 0.15f;
                    BottomFlattening = 0.6f; Turbulence = 0.28f;
                    WeatherVariation = 0.90f; HeightShear = 0.10f; CellScale = 6500f;
                    TowerSpread = 0.65f; CloudBaseVariation = 0.28f;
                    LayerConnectivity = 0.80f;
                    break;
                case CloudSkyCloudShape.Cumulonimbus:
                    Coverage = 0.70f; CloudBase = 1300f; CloudThickness = 10000f;
                    Density = 2.6f; BaseScale = 6000f; DetailScale = 600f;
                    ShapeErosion = 0.75f; DetailStrength = 0.58f;
                    CloudDevelopment = 1f; VerticalStretch = 1.35f;
                    BillowStrength = 0.75f; TopSoftness = 0.12f;
                    BottomFlattening = 0.6f; Turbulence = 0.28f; WispyStrength = 0.28f;
                    AnvilHeight = 0.65f; AnvilSpread = 0.75f;
                    WeatherVariation = 0.85f; HeightShear = 0.15f; CellScale = 8500f;
                    TowerSpread = 0.68f; CloudBaseVariation = 0.35f;
                    LayerConnectivity = 0.88f;
                    break;
            }
        }

        public void ApplyHighCloudPreset(CloudSkyHighCloudShape shape)
        {
            HighCloudShape = IsSupportedHighCloudShape(shape) ? shape : CloudSkyHighCloudShape.Cirrus;
            HighCloudShapeMask = -1;
            HighClouds = true;
            HighCloudFibers = 0.6f;
            HighCloudCurl = 0.45f;
            HighCloudWindShear = 0.35f;
            HighCloudLayers = 20;
            HighCloudFiberElongation = 0f;
            HighCloudSoftness = 0f;
            HighCloudLayerScatter = 0f;
            HighCloudIndependentWind = 0f;
            HighCloudWindDirection = 0f;
            HighCloudWindSpeed = 0f;
            HighCloudTint = Color.white;
            HighCloudLightResponse = 1f;
            HighCloudHorizonFade = 0f;
            AltocumulusDensity = 1.0f;
            AltocumulusCohesion = 0.50f;
            AltocumulusBillowContrast = 1.0f;
            AltocumulusElongation = 1.0f;
            AltocumulusSelfShadow = 1.0f;
            HighCloudTexture = null;
            switch (HighCloudShape)
            {
                case CloudSkyHighCloudShape.Altocumulus:
                    HighCloudCoverage = 0.58f; HighCloudOpacity = 0.39f;
                    HighCloudScale = 20500f; HighCloudDetail = 0.74f;
                    HighCloudAltitude = 4800f; HighCloudThickness = 260f;
                    HighCloudLayers = 30; HighCloudSoftness = 0.28f;
                    HighCloudWindShear = 0.04f; HighCloudLightResponse = 1.24f;
                    HighCloudHorizonFade = 0.22f;
                    break;
                case CloudSkyHighCloudShape.Altostratus:
                    HighCloudCoverage = 0.88f; HighCloudOpacity = 0.28f;
                    HighCloudScale = 21000f; HighCloudDetail = 0.82f;
                    HighCloudAltitude = 5400f; HighCloudThickness = 1150f;
                    HighCloudLayers = 28; HighCloudSoftness = 0.34f;
                    HighCloudWindShear = 0.48f; HighCloudLightResponse = 1.22f;
                    HighCloudHorizonFade = 0.20f;
                    break;
                case CloudSkyHighCloudShape.Noctilucent:
                    HighCloudCoverage = 0.76f; HighCloudOpacity = 0.88f;
                    HighCloudScale = 24000f; HighCloudDetail = 0.82f;
                    HighCloudAltitude = 82000f; HighCloudThickness = 1800f;
                    HighCloudLayers = 16; HighCloudSoftness = 0.28f;
                    HighCloudTint = new Color(0.86f, 0.95f, 1.00f);
                    HighCloudLightResponse = 1.35f; HighCloudHorizonFade = 0.12f;
                    break;
                default:
                    HighCloudCoverage = 0.62f; HighCloudOpacity = 0.38f;
                    HighCloudScale = 18500f; HighCloudDetail = 0.80f;
                    HighCloudAltitude = 7500f; HighCloudThickness = 860f;
                    HighCloudFibers = 0.82f; HighCloudCurl = 0.50f;
                    HighCloudWindShear = 0.54f; HighCloudLayers = 32;
                    HighCloudFiberElongation = 0.62f; HighCloudSoftness = 0.20f;
                    HighCloudLayerScatter = 0f; HighCloudIndependentWind = 1f;
                    HighCloudWindDirection = 35f; HighCloudWindSpeed = 3f;
                    HighCloudTint = new Color(0.96f, 0.98f, 1f);
                    HighCloudHorizonFade = 0.26f;
                    break;
            }
        }

        public Material CreateSnapshotMaterial(bool linearHdr = false)
        {
            if (materialSnapshot == null)
                throw new InvalidOperationException("Capture a CloudSky material before previewing or baking.");
            var material = new Material(materialSnapshot)
            {
                name = name + (linearHdr ? " HDR Snapshot" : " Preview"),
                hideFlags = HideFlags.HideAndDontSave
            };
            try
            {
                ApplyTo(material, linearHdr);
                return material;
            }
            catch
            {
                DestroyImmediate(material);
                throw;
            }
        }

        public void ApplyTo(Material material, bool linearHdr = false)
        {
            ValidateSource(material);
            EnsureTransientCacheOwner();
            ClearNightCloudLightingCache(material);
            Vector3 sunDirection = GetSunDirection();
            material.SetVector("_SunDirection", sunDirection);
            CloudSkyIceHalos.ApplyProfile(material, sunDirection, IceHaloMask, IceHaloStrengths, IceHaloFreeElevation);
            material.SetVector("_CloudSeedOffset", GetSeedOffset());
            material.SetFloat("_CloudTime", (float)Math.Max(0d, AnimationTimeSeconds));
            material.SetFloat("_Coverage", Mathf.Clamp01(Coverage));
            material.SetFloat("_CloudBase", Mathf.Max(0f, CloudBase));
            material.SetFloat("_CloudThickness", Mathf.Max(1f, CloudThickness));
            material.SetFloat("_Density", Mathf.Clamp(Density, 0.1f, 5f));
            material.SetFloat("_CloudType", Mathf.Clamp01(CloudType));
            material.SetFloat("_ShapeErosion", Mathf.Clamp(ShapeErosion, 0f, 1.5f));
            material.SetFloat("_HeightShear", Mathf.Clamp(HeightShear, 0f, 0.6f));
            material.SetFloat("_BaseScale", Mathf.Max(BaseScale, 100f));
            material.SetFloat("_DetailScale", Mathf.Max(DetailScale, 25f));
            material.SetFloat("_DetailStrength", Mathf.Clamp01(DetailStrength));
            material.SetFloat("_WeatherWorldSize", Mathf.Max(WeatherWorldSize, 1000f));
            material.SetVector("_Wind", Wind);
            material.SetFloat("_CloudShape", (int)EffectiveCloudShape);
            if (material.HasProperty("_CloudShapeMask"))
                material.SetFloat("_CloudShapeMask", CloudShapeMask < 0 ? -1 : EnabledCloudShapes);
            CloudSkyCloudBodyMaterial.Apply(this, material);
            CloudSkyReferenceClouds.Apply(this, material);
            CloudSkyUdsClouds.Apply(this, material);
            material.SetFloat("_AnvilDensity", AnvilEnabled ? Mathf.Clamp(AnvilDensity, 0.1f, 4f) : 0f);
            material.SetVector("_AnvilScatter", new Vector4(Mathf.Clamp(AnvilScatterWidth, 10000f, 150000f),
                AnvilScatterEnabled ? Mathf.Clamp(AnvilScatterCount, 2, 36) : 0f,
                Mathf.Clamp(AnvilScatterSeed, 0, 9999), 0f));
            if (AnvilEnabled)
            {
                Texture3D sigma = AssetDatabase.LoadAssetAtPath<Texture3D>(AnvilVolumePath);
                if (sigma == null)
                    throw new InvalidOperationException("找不到砧状积雨云的体积资产。");
                float scale = Mathf.Clamp(AnvilScale, 0.25f, 3f);
                material.SetTexture("_AnvilSigma", sigma);
                material.SetVector("_AnvilVolumeMin",
                    new Vector3(AnvilPosition.x - 5575f * scale, Mathf.Max(0f, AnvilBase) - 80f * scale,
                        AnvilPosition.y - 5575f * scale));
                material.SetVector("_AnvilVolumeSize", new Vector3(11150f, 5360f, 11150f) * scale);
            }
            material.SetFloat("_FairWeatherRefinement", Mathf.Clamp01(FairWeatherRefinement));
            material.SetFloat("_CloudDetailCarving", Mathf.Clamp01(CloudDetailCarving));
            material.SetFloat("_CloudDetailWarp", Mathf.Clamp01(CloudDetailWarp));
            material.SetFloat("_CloudMediumRecess", Mathf.Clamp01(CloudMediumRecess));
            material.SetFloat("_LayerConnectivity", Mathf.Clamp01(LayerConnectivity));
            material.SetFloat("_LayerUndulation", Mathf.Clamp01(LayerUndulation));
            material.SetFloat("_CloudBaseVariation", Mathf.Clamp01(CloudBaseVariation));
            material.SetFloat("_ScudAmount", Mathf.Clamp01(ScudAmount));
            material.SetFloat("_TowerSpread", Mathf.Clamp(TowerSpread, 0.1f, 1f));
            ApplyCloudFamilyProfile(material);
            material.SetFloat("_CloudDevelopment", Mathf.Clamp01(CloudDevelopment));
            material.SetFloat("_BottomFlattening", Mathf.Clamp01(BottomFlattening));
            material.SetFloat("_BaseSoftness", Mathf.Clamp(BaseSoftness, 0.005f, 0.3f));
            material.SetFloat("_TopSoftness", Mathf.Clamp(TopSoftness, 0.02f, 0.5f));
            material.SetFloat("_VerticalStretch", Mathf.Clamp(VerticalStretch, 0.25f, 4f));
            material.SetFloat("_BillowStrength", Mathf.Clamp01(BillowStrength));
            material.SetFloat("_BillowScale", Mathf.Max(100f, BillowScale));
            material.SetFloat("_CloudEdgeWidth", Mathf.Clamp(CloudEdgeWidth, 0.02f, 0.3f));
            material.SetFloat("_WispyStrength", Mathf.Clamp01(WispyStrength));
            material.SetFloat("_Turbulence", Mathf.Clamp01(Turbulence));
            material.SetFloat("_WeatherVariation", Mathf.Clamp01(WeatherVariation));
            material.SetFloat("_CellScale", Mathf.Max(500f, CellScale));
            material.SetFloat("_AnvilHeight", Mathf.Clamp(AnvilHeight, 0.45f, 0.9f));
            material.SetFloat("_AnvilSpread", Mathf.Clamp01(AnvilSpread));
            material.SetColor("_SunColor", SunColor);
            material.SetFloat("_SunIntensity", Mathf.Clamp(SunIntensity, 0f, 60f));
            material.SetFloat("_SunAngularRadius", Mathf.Clamp(SunAngularRadius, 0.1f, 2f));
            material.SetFloat("_MoonEnabled", MoonEnabled ? 1f : 0f);
            material.SetVector("_MoonDirection", GetMoonDirection());
            material.SetTexture("_MoonAlbedoTex", MoonAlbedo);
            material.SetColor("_MoonColor", MoonColor);
            material.SetFloat("_MoonIntensity", Mathf.Clamp(MoonIntensity, 0f, 5f));
            material.SetFloat("_MoonDiskIntensity", Mathf.Clamp(MoonDiskIntensity, 0f, 60f));
            material.SetFloat("_MoonAngularRadius", Mathf.Clamp(MoonAngularRadius, 0.1f, 5f));
            material.SetFloat("_MoonRotation", GetEffectiveMoonRotation());
            material.SetVector("_MoonSunDirection", GetMoonSunDirection());
            material.SetFloat("_MoonPhaseFromSun", UsesUnifiedTime || MoonPhaseFromSun ? 1f : 0f);
            material.SetFloat("_MoonPhaseAngle", Mathf.Clamp(MoonPhaseAngle, 0f, 180f));
            material.SetFloat("_MoonPhaseBrightness", GetMoonPhaseBrightness());
            material.SetFloat("_MoonSkyViewValid", 0f);
            material.SetFloat("_StarsEnabled", StarsEnabled ? 1f : 0f);
            material.SetFloat("_StarIntensity", Mathf.Clamp(StarIntensity, 0f, 4f));
            material.SetFloat("_StarDensity", Mathf.Clamp(StarDensity, 0f, 2f));
            material.SetFloat("_StarSize", Mathf.Clamp(StarSize, 0.008f, 0.08f));
            if (material.HasProperty("_StarScintillation"))
                material.SetFloat("_StarScintillation", Mathf.Clamp(StarScintillation, 0f, 0.6f));
            material.SetFloat("_StarSeed", Mathf.Clamp(StarSeed, 0, 1000000));
            material.SetVector("_StarRotation", StarRotation);
            material.SetFloat("_StarsAutomaticVisibility", StarsAutomaticVisibility ? 1f : 0f);
            material.SetFloat("_GalaxyEnabled", GalaxyEnabled ? 1f : 0f);
            float rawGalaxyIntensity = Mathf.Clamp(GalaxyIntensity, 0f, 4f);
            material.SetFloat("_GalaxyIntensity", rawGalaxyIntensity);
            material.SetFloat("_GalaxyWidth", Mathf.Clamp(GalaxyWidth, 3f, 25f));
            material.SetFloat("_GalaxyDust", Mathf.Clamp(GalaxyDust, 0f, 3f));
            material.SetFloat("_GalaxyDetail", Mathf.Clamp01(GalaxyDetail));
            ApplyNightSettings(material);
            CloudSkyRealSkyAssets.Apply(this, material);
            CloudSkyBuilder.SyncStarSettings(material);
            material.SetFloat("_Exposure", linearHdr ? 1f : GetDisplayExposure());
            if (material.HasProperty("_TwilightAutoExposure"))
                material.SetFloat("_TwilightAutoExposure", linearHdr ? 0f : Mathf.Clamp01(TwilightAutoExposure));
            if (material.HasProperty("_TwilightBlueClarity"))
                material.SetFloat("_TwilightBlueClarity", linearHdr ? 0f : Mathf.Clamp01(TwilightBlueClarity));
            material.SetFloat("_AtmosphereAltitude", Mathf.Clamp(AtmosphereAltitude, 0f, 99000f));
            material.SetColor("_GroundColor", GroundColor);
            material.SetFloat("_AtmosphereModel", (int)AtmosphereModel);
            material.SetFloat("_AirDensity", Mathf.Clamp(AirDensity, 0f, 10f));
            material.SetFloat("_AerosolDensity", Mathf.Clamp(AerosolDensity, 0f, 10f));
            material.SetFloat("_OzoneDensity", Mathf.Clamp(OzoneDensity, 0f, 10f));
            if (material.HasProperty("_AtmosphereParams"))
            {
                material.SetVector("_AtmosphereParams", new Vector4(
                    Mathf.Clamp(AerosolScaleHeightKm, 0.35f, 3.0f),
                    Mathf.Clamp(AerosolSingleScatteringAlbedo, 0.75f, 0.999f),
                    Mathf.Clamp01(SolarPhysicalOptics),
                    linearHdr ? 0f : Mathf.Clamp(SceneAerialPerspective, 0f, 2f)));
            }
            material.SetColor("_CloudTint", CloudTint);
            material.SetFloat("_Extinction", Mathf.Clamp(Extinction, 0.0001f, 0.02f));
            material.SetFloat("_ForwardScattering", Mathf.Clamp(ForwardScattering, 0f, 0.9f));
            material.SetFloat("_BackwardScattering", Mathf.Clamp(BackwardScattering, 0f, 0.7f));
            material.SetFloat("_MultipleScattering", Mathf.Clamp(MultipleScattering, 0f, 0.9f));
            material.SetFloat("_DiffuseIntensity", Mathf.Clamp(DiffuseIntensity, 0f, 3f));
            material.SetFloat("_DiffusionModel", (int)DiffusionModel);
            if (material.HasProperty("_CloudCoreDetail"))
                material.SetFloat("_CloudCoreDetail", Mathf.Clamp01(CloudCoreDetail));
            material.SetFloat("_DiffusionReferenceLength", Mathf.Clamp(DiffusionReferenceLength, 1f, 500f));
            material.SetFloat("_DiffusionHigherOrders", Mathf.Clamp01(DiffusionHigherOrders));
            material.SetFloat("_AmbientIntensity", Mathf.Clamp(AmbientIntensity, 0f, 4f));
            material.SetFloat("_SunCloudIntensity", Mathf.Clamp(SunCloudIntensity, 0f, 8f));
            material.SetFloat("_MoonCloudIntensity", Mathf.Clamp(MoonCloudIntensity, 0f, 12f));
            if (material.HasProperty("_StarCloudIntensity"))
                material.SetFloat("_StarCloudIntensity", Mathf.Clamp(StarCloudIntensity, 0f, 8f));
            material.SetFloat("_NightCloudAmbient", Mathf.Clamp(NightCloudAmbient, 0f, 0.1f));
            material.SetColor("_NightCloudTopColor", NightCloudTopColor);
            material.SetFloat("_CloudLightPollution", Mathf.Clamp(CloudLightPollution, 0f, 0.1f));
            material.SetColor("_NightCloudBottomColor", NightCloudBottomColor);
            material.SetFloat("_AuroraCloudIntensity", Mathf.Clamp(AuroraCloudIntensity, 0f, 8f));
            material.SetFloat("_AirglowCloudIntensity", Mathf.Clamp(AirglowCloudIntensity, 0f, 8f));
            material.SetFloat("_PowderStrength", Mathf.Clamp01(PowderStrength));
            material.SetFloat("_AerialPerspective", Mathf.Clamp(AerialPerspective, 0f, 4f));
            material.SetFloat("_CloudLightShafts", Mathf.Clamp01(CloudLightShafts));
            material.SetVector("_Rainbow", new Vector4(Mathf.Clamp(RainbowIntensity, 0f, 2f),
                Mathf.Clamp(SecondaryRainbowIntensity, 0f, 2f), Mathf.Clamp(RainbowWidth, 0.4f, 2f),
                (RainbowEnabled ? 1 : 0) + (SecondaryRainbowEnabled ? 2 : 0) + (SecondaryRainbowOwnPose ? 4 : 0)));
            material.SetVector("_RainbowPose", new Vector4(Mathf.Clamp(RainbowAzimuthOffset, -180f, 180f),
                Mathf.Clamp(RainbowElevationOffset, -90f, 90f), Mathf.Clamp(RainbowRotation, -180f, 180f),
                Mathf.Clamp(RainbowArcLength, 15f, 360f)));
            material.SetVector("_SecondaryBowPose", new Vector4(Mathf.Clamp(SecondaryRainbowAzimuthOffset, -180f, 180f),
                Mathf.Clamp(SecondaryRainbowElevationOffset, -90f, 90f), Mathf.Clamp(SecondaryRainbowRotation, -180f, 180f),
                Mathf.Clamp(SecondaryRainbowArcLength, 15f, 360f)));
            material.SetVector("_Meteor", new Vector4(Mathf.Clamp(MeteorRate, 0.05f, 8f),
                Mathf.Clamp(MeteorBrightness, 0f, 6f), Mathf.Clamp01(MeteorFireballRatio), MeteorShowerEnabled ? 1f : 0f));
            material.SetVector("_MeteorRadiant", new Vector4(Mathf.Clamp(MeteorRadiantElevation, 5f, 90f),
                Mathf.Repeat(MeteorRadiantAzimuth, 360f), 0f, 0f));
            if (material.HasProperty("_StormLightning"))
            {
                material.SetVector("_StormLightning", new Vector4(
                    LightningEnabled ? Mathf.Clamp(LightningIntensity, 0f, 4f) : 0f,
                    Mathf.Clamp(LightningFrequency, 0.05f, 2.5f),
                    Mathf.Clamp01(LightningBoltAmount),
                    Mathf.Clamp(LightningRadiusMeters, 1200f, 9000f)));
            }
            if (material.HasProperty("_StormLightningColor"))
                material.SetColor("_StormLightningColor", LightningColor);
            if (material.HasProperty("_WeatherPrecip"))
            {
                material.SetVector("_WeatherPrecip", new Vector4(
                    Mathf.Clamp01(RainIntensity),
                    Mathf.Clamp01(SnowIntensity),
                    Mathf.Clamp01(VirgaIntensity),
                    Mathf.Clamp(PrecipWindTilt, 0f, 1.5f)));
            }
            if (material.HasProperty("_WeatherPrecipLook"))
                material.SetVector("_WeatherPrecipLook", Vector4.one);
            if (material.HasProperty("_StormSceneBounce"))
                material.SetFloat("_StormSceneBounce", Mathf.Clamp(LightningSceneBounce, 0f, 2.5f));
            if (material.HasProperty("_WeatherHeightFog"))
            {
                material.SetVector("_WeatherHeightFog", new Vector4(
                    Mathf.Clamp(HeightFogDensity, 0f, 1.5f),
                    Mathf.Clamp(HeightFogFalloff, 15f, 600f),
                    Mathf.Clamp(HeightFogBaseAltitude, -200f, 1500f),
                    Mathf.Clamp01(HeightFogValleyBillow)));
            }
            if (material.HasProperty("_WeatherFogTint"))
                material.SetColor("_WeatherFogTint", HeightFogTint);
            if (material.HasProperty("_WeatherSpecialAtmos"))
            {
                material.SetVector("_WeatherSpecialAtmos", new Vector4(
                    0f,
                    Mathf.Clamp(DustHazeIntensity, 0f, 1.5f),
                    Mathf.Clamp(HeightFogMaxDistanceKm, 2f, 50f),
                    WeatherGroundLevelY));
            }
            if (material.HasProperty("_WeatherCycleParams"))
                material.SetVector("_WeatherCycleParams", new Vector4(0f, 720f, -1f, 0f));
            if (material.HasProperty("_RainbowAutoCoupling"))
                material.SetFloat("_RainbowAutoCoupling", Mathf.Clamp(RainbowAutoCoupling, 0f, 2f));
            if (material.HasProperty("_LunarOptics"))
            {
                material.SetVector("_LunarOptics", new Vector4(
                    Mathf.Clamp(LunarCoronaIntensity, 0f, 2f),
                    Mathf.Clamp(LunarHalo22Intensity, 0f, 2f),
                    Mathf.Clamp(LunarCoronaRadiusScale, 0.5f, 2f),
                    LunarOpticsEnabled ? 1f : 0f));
            }
            if (material.HasProperty("_ContrailParams"))
            {
                material.SetVector("_ContrailParams", new Vector4(
                    Mathf.Clamp(ContrailIntensity, 0f, 2f),
                    Mathf.Clamp(ContrailCount, 1, 4),
                    Mathf.Clamp01(ContrailSpread),
                    Mathf.Repeat(ContrailHeading, 360f)));
            }
            material.SetVector("_LensFlare", new Vector4(Mathf.Clamp(LensFlareIntensity, 0f, 2f),
                Mathf.Clamp(LensFlareSize, 0.5f, 2f), LensFlareEnabled ? 1f : 0f, 0f));
            material.SetVector("_LensFlareLook", new Vector4(Mathf.Clamp(LensFlareGlow, 0f, 2f),
                Mathf.Clamp(LensFlareGhosts, 0f, 2f), Mathf.Clamp(LensFlareRing, 0f, 2f),
                Mathf.Clamp(LensFlareStreak, 0f, 2f)));
            material.SetVector("_LensFlareDetail", new Vector4(Mathf.Clamp(LensFlareStar, 0f, 2f),
                Mathf.Clamp01(LensFlareColorSplit), Mathf.Clamp(LensFlareGhostSpacing, 0.5f, 2.5f),
                Mathf.Clamp(LensFlareRotation, -180f, 180f)));
            material.SetFloat("_HighCloudCoverage", Mathf.Clamp01(HighCloudCoverage));
            material.SetFloat("_HighCloudAltitude", Mathf.Max(1f, HighCloudAltitude));
            material.SetFloat("_HighCloudOpacity", Mathf.Clamp01(HighCloudOpacity));
            material.SetFloat("_HighCloudShape", (int)HighCloudShape);
            if (material.HasProperty("_HighCloudShapeMask"))
                material.SetFloat("_HighCloudShapeMask", HighCloudShapeMask < 0 ? -1 : EnabledHighCloudShapes);
            material.SetFloat("_HighCloudScale", Mathf.Max(1000f, HighCloudScale));
            material.SetFloat("_HighCloudRotation", Mathf.Repeat(HighCloudRotation, 360f));
            material.SetFloat("_HighCloudDetail", Mathf.Clamp01(HighCloudDetail));
            material.SetFloat("_HighCloudThickness", Mathf.Clamp(HighCloudThickness, 100f, 4000f));
            material.SetFloat("_HighCloudFibers", Mathf.Clamp01(HighCloudFibers));
            material.SetFloat("_HighCloudCurl", Mathf.Clamp01(HighCloudCurl));
            material.SetFloat("_HighCloudWindShear", Mathf.Clamp01(HighCloudWindShear));
            material.SetFloat("_HighCloudLayers", Mathf.Clamp(HighCloudLayers, 1, 32));
            material.SetFloat("_HighCloudFiberElongation", Mathf.Clamp01(HighCloudFiberElongation));
            material.SetFloat("_HighCloudSoftness", Mathf.Clamp01(HighCloudSoftness));
            material.SetFloat("_HighCloudLayerScatter", Mathf.Clamp01(HighCloudLayerScatter));
            material.SetFloat("_HighCloudIndependentWind", Mathf.Clamp01(HighCloudIndependentWind));
            material.SetFloat("_HighCloudWindDirection", Mathf.Repeat(HighCloudWindDirection, 360f));
            material.SetFloat("_HighCloudWindSpeed", Mathf.Clamp(HighCloudWindSpeed, 0f, 80f));
            material.SetColor("_HighCloudTint", HighCloudTint);
            material.SetFloat("_HighCloudLightResponse", Mathf.Clamp(HighCloudLightResponse, 0f, 2f));
            material.SetFloat("_HighCloudHorizonFade", Mathf.Clamp01(HighCloudHorizonFade));
            if (material.HasProperty("_HighCloudAcParams"))
            {
                material.SetVector("_HighCloudAcParams", new Vector4(
                    Mathf.Clamp(AltocumulusDensity, 0.2f, 3f),
                    Mathf.Clamp01(AltocumulusCohesion),
                    Mathf.Clamp(AltocumulusBillowContrast, 0f, 1.5f),
                    Mathf.Clamp(AltocumulusElongation, 0.5f, 2.5f)));
            }
            if (material.HasProperty("_HighCloudAcShadow"))
                material.SetFloat("_HighCloudAcShadow", Mathf.Clamp(AltocumulusSelfShadow, 0f, 2f));
            var udsSources = UdsCloudAssets != null && (UdsCloudAssets.HighClouds != null || UdsCloudAssets.Cells != null)
                ? UdsCloudAssets
                : NNKCloudTextureBakerWindow.EnsureDefaultSourcesAsset();
            Texture2D highCloudAtlas = HighCloudTexture;
            float highCloudTexValid = HighCloudTexture != null ? 1f : 0f;
            if (highCloudAtlas == null && udsSources != null && udsSources.HighClouds != null)
            {
                highCloudAtlas = udsSources.HighClouds;
                highCloudTexValid = 2f;
            }
            material.SetTexture("_HighCloudTex", highCloudAtlas);
            material.SetFloat("_HighCloudTexValid", highCloudTexValid);
            if (udsSources != null && udsSources.Cells != null)
            {
                if (material.GetTexture("_UdsCellsTex") == null)
                    material.SetTexture("_UdsCellsTex", udsSources.Cells);
                Texture3D scShape = udsSources.ScShape != null ? udsSources.ScShape : udsSources.Cells;
                if (material.HasProperty("_NnkScShapeTex") && material.GetTexture("_NnkScShapeTex") == null)
                    material.SetTexture("_NnkScShapeTex", scShape);
            }
            if (material.HasProperty("_HighCloud3DTexValid"))
            {
                bool has3D = material.GetTexture("_UdsCellsTex") != null && material.GetTexture("_NnkScShapeTex") != null;
                material.SetFloat("_HighCloud3DTexValid", has3D ? 1f : 0f);
            }
            material.SetFloat("_ViewSteps", Mathf.Clamp(ViewSamples, 16, 512));
            material.SetFloat("_LightSteps", Mathf.Clamp(SunSamples, 2, 64));
            material.SetFloat("_SkySteps", Mathf.Clamp(SkySteps, 4, 32));
            material.SetFloat("_MaxCloudDistance", Mathf.Max(100f, MaxCloudDistance));
            material.SetFloat("_MirrorQuality", Mathf.Clamp01(MirrorQuality));
            float debugView = (!linearHdr && (EnabledCloudShapes & UdsCloudMask) != 0 && UdsSettings != null)
                ? Mathf.Clamp(UdsSettings.DebugViewMode, 0, 7) : 0f;
            material.SetFloat("_DebugView", debugView);
            if (AtmosphereModel == CloudSkyAtmosphereModel.SpectralMultipleScattering
                && !CloudSkyBuilder.IsSpectralTransmittanceCurrent(material))
            {
                material.SetTexture("_SpectralTransmittanceLUT", null);
                if (material.HasProperty("_SpectralMultiScatteringLUT"))
                    material.SetTexture("_SpectralMultiScatteringLUT", null);
            }
            SyncResolution(material, "_ShapeTex", "_ShapeResolution");
            SyncResolution(material, "_DetailTex", "_DetailResolution");
            CloudSkyBuilder.SetFeature(material, "_ToneMap", "_CLOUDSKY_TONEMAP", !linearHdr && ToneMap);
            material.SetFloat("_DiffuseField", InternalDiffusion ? 1f : 0f);
            material.SetFloat("_QualityScattering", DiffusionModel == CloudSkyDiffusionModel.SpatialScattering ? 1f : 0f);
            material.DisableKeyword("_CLOUDSKY_DIFFUSE");
            material.DisableKeyword("_CLOUDSKY_QUALITY_SCATTERING");
            CloudSkyBuilder.SetFeature(material, "_HighClouds", "_CLOUDSKY_HIGH",
                EnabledHighCloudShapes != 0
                || ContrailIntensity > 0.005f
                || CloudSkyReferenceClouds.HasBackground(material));
            CloudSkyBuilder.SyncCloudShapeSettings(material);

            // The captured SkyView belongs to the source sun. A caller may replace it
            // with a matching cache and disable this safe per-pixel fallback.
            CloudSkyBuilder.SetFeature(material, "_DynamicAtmosphere", "_CLOUDSKY_DYNAMIC_SKY", true);
        }

        private void ApplyCloudFamilyProfile(Material material)
        {
            CloudSkyCloudShape shape = EffectiveCloudShape;
            bool mixed = HasMixedCloudShapes;
            if (shape == CloudSkyCloudShape.FairWeatherCumulus
                || shape == CloudSkyCloudShape.DefaultCloudField || shape == CloudSkyCloudShape.UdsNative)
            {
                if (!mixed)
                {
                    CloudSkyCloudFamilyProfile.ClearMaterial(material);
                    material.SetOverrideTag(CloudSkyCloudFamilyProfile.DataTag, "");
                    material.SetOverrideTag(CloudSkyCloudFamilyProfile.AssetTag, "");
                    return;
                }
            }
            string encoded = CloudFamilyProfile != null ? CloudSkyCloudFamilyProfile.Encode(CloudFamilyProfile)
                : capturedCloudFamilyShape == (int)shape ? capturedCloudFamilyProfileData : "";
            if (!mixed && !CloudSkyCloudFamilyProfile.HasValidData(encoded))
                encoded = CloudSkyCloudFamilyProfile.EncodeForFamily(shape);
            string signature = mixed ? "mixed:" + encoded : (int)shape + ":" + encoded;
            if (cloudFamilyProfileCache == null || cloudFamilyProfileSignature != signature)
            {
                if (cloudFamilyProfileCache != null) DestroyImmediate(cloudFamilyProfileCache);
                cloudFamilyProfileCache = mixed ? CloudSkyCloudFamilyProfile.BuildMixedTexture(encoded)
                    : CloudSkyCloudFamilyProfile.BuildTexture(null, shape, encoded);
                cloudFamilyProfileSignature = signature;
            }
            material.SetTexture("_CloudFamilyProfileTex", cloudFamilyProfileCache);
            material.SetFloat("_CloudFamilyProfileValid", 1f);
            material.SetOverrideTag(CloudSkyCloudFamilyProfile.DataTag, encoded);
            string assetPath = CloudFamilyProfile != null ? AssetDatabase.GetAssetPath(CloudFamilyProfile) : "";
            material.SetOverrideTag(CloudSkyCloudFamilyProfile.AssetTag,
                string.IsNullOrEmpty(assetPath) ? "" : AssetDatabase.AssetPathToGUID(assetPath));
        }

        private void CaptureNightSettings(Material material)
        {
            if (!material.HasProperty("_NightAtmosphere")) return;
            GalaxyFineDetail = material.GetFloat("_GalaxyFineDetail");
            NightAtmosphere = material.GetFloat("_NightAtmosphere") > 0.5f;
            NightAdaptation = material.GetFloat("_NightAdaptation");
            AirglowIntensity = material.GetFloat("_AirglowIntensity");
            AirglowColor = material.GetColor("_AirglowColor");
            AuroraEnabled = material.GetFloat("_AuroraEnabled") > 0.5f;
            AuroraContinuous = material.GetFloat("_AuroraContinuous") > 0.5f;
            AuroraDensity = material.HasProperty("_AuroraDensity")
                ? Mathf.Clamp(material.GetFloat("_AuroraDensity"), 0f, 10f) : 4f;
            if (material.HasProperty("_AuroraCoherent"))
            {
                AuroraCoherent = material.GetFloat("_AuroraCoherent") > 0.5f;
                AuroraRayLength = material.GetFloat("_AuroraRayLength");
                AuroraGlow = material.GetFloat("_AuroraGlow");
                AuroraFlow = material.GetFloat("_AuroraFlow");
                AuroraCompanions = material.GetFloat("_AuroraCompanions");
            }
            if (material.HasProperty("_AuroraSoftness"))
            {
                AuroraSoftness = material.GetFloat("_AuroraSoftness");
                AuroraCompanionPersistence = material.GetFloat("_AuroraCompanionPersistence");
            }
            if (material.HasProperty("_AuroraSkyLayers"))
            {
                AuroraSkyLayers = Mathf.RoundToInt(material.GetFloat("_AuroraSkyLayers"));
                AuroraSkyStrength = material.GetFloat("_AuroraSkyStrength");
                AuroraSkySpread = material.GetFloat("_AuroraSkySpread");
                AuroraSkyRipple = material.GetFloat("_AuroraSkyRipple");
            }
            if (material.HasProperty("_AuroraArtControls"))
            {
                AuroraArtControls = material.GetFloat("_AuroraArtControls") > 0.5f;
                AuroraArtInitialized = AuroraArtControls
                    || material.GetTag(AuroraArtStateTag, false, "") == "1";
                AuroraMotionOriginSeconds = material.GetFloat("_AuroraMotionOrigin");
                AuroraMotionPhase = material.GetVector("_AuroraMotionPhase");
                AuroraMotionRates = material.GetVector("_AuroraMotionRates");
                Vector4 shape = material.GetVector("_AuroraMotionShape");
                AuroraSwayAmount = shape.x;
                AuroraFoldAmount = shape.y;
                Vector4 breath = material.GetVector("_AuroraBreath");
                AuroraBreathStrength = breath.x;
                AuroraBreathPeriod = breath.y;
                AuroraBreathFloor = breath.z;
                Vector4 emission = material.GetVector("_AuroraEmission");
                AuroraRimGain = emission.x; AuroraBodyGain = emission.y;
                AuroraTailGain = emission.z; AuroraTailLength = emission.w;
                Vector4 vertical = material.GetVector("_AuroraEmissionShape");
                AuroraRimHeight = vertical.x; AuroraRimWidth = vertical.y;
                AuroraBodyHeight = vertical.z; AuroraBodySpread = vertical.w;
                Vector4 widths = material.GetVector("_AuroraCurtainShape");
                AuroraMainWidth = widths.x; AuroraCompanionWidth = widths.y;
                AuroraMainSoftness = widths.z; AuroraCompanionSoftness = widths.w;
            }
            if (material.HasProperty("_AuroraOrientation"))
            {
                Vector4 orientation = material.GetVector("_AuroraOrientation");
                AuroraDirectionSpread = orientation.x;
                AuroraTiltVariation = orientation.y;
                Vector4 fade = material.GetVector("_AuroraFade");
                AuroraFadeStrength = fade.x; AuroraFadePeriod = fade.y;
                AuroraFadeLength = fade.z; AuroraFadeFloor = fade.w;
            }
            AuroraCoverage = material.GetFloat("_AuroraCoverage");
            AuroraExtent = material.GetFloat("_AuroraExtent");
            AuroraLayers = Mathf.Max(1, Mathf.RoundToInt(material.GetFloat("_AuroraLayers")));
            AuroraColorLayers = material.GetFloat("_AuroraColorLayers");
            AuroraMiddleColor = material.GetColor("_AuroraMiddleColor");
            AuroraUseGradient = material.GetFloat("_AuroraUseGradient") > 0.5f;
            AuroraGradient = CloudSkyAuroraGradient.Decode(material.GetTag(CloudSkyAuroraGradient.Tag, false));
            Vector4 range = material.GetVector("_AuroraGradientRange");
            AuroraGradientRange = new Vector2(range.x, range.y);
            AuroraBody = material.GetFloat("_AuroraBody");
            AuroraHeightWarp = material.GetFloat("_AuroraHeightWarp");
            AuroraLayerSpread = material.GetFloat("_AuroraLayerSpread");
            // The profile owns the editable keys, not a transient preview texture.
            materialSnapshot.SetTexture("_AuroraRampTex", null);
            AuroraIntensity = material.GetFloat("_AuroraIntensity");
            AuroraHeading = material.GetFloat("_AuroraHeading");
            AuroraDistance = material.GetFloat("_AuroraDistance");
            AuroraBase = material.GetFloat("_AuroraBase");
            AuroraHeight = material.GetFloat("_AuroraHeight");
            AuroraWidth = material.GetFloat("_AuroraWidth");
            AuroraScale = material.GetFloat("_AuroraScale");
            AuroraCurl = material.GetFloat("_AuroraCurl");
            AuroraDetail = material.GetFloat("_AuroraDetail");
            AuroraSpeed = material.GetFloat("_AuroraSpeed");
            AuroraSeed = Mathf.RoundToInt(material.GetFloat("_AuroraSeed"));
            AuroraSamples = Mathf.RoundToInt(material.GetFloat("_AuroraSamples"));
            AuroraCurtains = Mathf.RoundToInt(material.GetFloat("_AuroraCurtains"));
            AuroraSpacing = material.GetFloat("_AuroraSpacing");
            AuroraBreakup = material.GetFloat("_AuroraBreakup");
            AuroraLowerColor = material.GetColor("_AuroraLowerColor");
            AuroraUpperColor = material.GetColor("_AuroraUpperColor");
        }

        private void ApplyNightSettings(Material material)
        {
            material.SetFloat("_GalaxyFineDetail", Mathf.Clamp01(GalaxyFineDetail));
            material.SetFloat("_NightAtmosphere", NightAtmosphere ? 1f : 0f);
            material.SetFloat("_NightAdaptation", Mathf.Clamp(NightAdaptation, 0f, 3f));
            material.SetFloat("_AirglowIntensity", Mathf.Clamp(AirglowIntensity, 0f, 0.02f));
            material.SetColor("_AirglowColor", AirglowColor);
            material.SetFloat("_AuroraEnabled", AuroraEnabled ? 1f : 0f);
            material.SetFloat("_AuroraContinuous", AuroraContinuous ? 1f : 0f);
            material.SetFloat("_AuroraCoherent", AuroraCoherent ? 1f : 0f);
            material.SetFloat("_AuroraDensity", Mathf.Clamp(AuroraDensity, 0f, 10f));
            material.SetFloat("_AuroraRayLength", Mathf.Clamp01(AuroraRayLength));
            material.SetFloat("_AuroraGlow", Mathf.Clamp01(AuroraGlow));
            material.SetFloat("_AuroraFlow", Mathf.Clamp(AuroraFlow, 0f, 2f));
            material.SetFloat("_AuroraCompanions", Mathf.Clamp01(AuroraCompanions));
            material.SetFloat("_AuroraSoftness", Mathf.Clamp01(AuroraSoftness));
            material.SetFloat("_AuroraCompanionPersistence", Mathf.Clamp01(AuroraCompanionPersistence));
            material.SetFloat("_AuroraSkyLayers", Mathf.Clamp(AuroraSkyLayers, 0, 12));
            material.SetFloat("_AuroraSkyStrength", Mathf.Clamp01(AuroraSkyStrength));
            material.SetFloat("_AuroraSkySpread", Mathf.Clamp01(AuroraSkySpread));
            material.SetFloat("_AuroraSkyRipple", Mathf.Clamp01(AuroraSkyRipple));
            material.SetFloat("_AuroraArtControls", AuroraArtControls ? 1f : 0f);
            material.SetOverrideTag(AuroraArtStateTag, AuroraArtInitialized || AuroraArtControls ? "1" : "0");
            material.SetFloat("_AuroraMotionOrigin", (float)Math.Max(0d, AuroraMotionOriginSeconds));
            material.SetVector("_AuroraMotionPhase", AuroraMotionPhase);
            material.SetVector("_AuroraMotionRates", new Vector4(
                Mathf.Clamp(AuroraMotionRates.x, 0f, 8f), Mathf.Clamp(AuroraMotionRates.y, 0f, 8f),
                Mathf.Clamp(AuroraMotionRates.z, 0f, 8f), Mathf.Clamp(AuroraMotionRates.w, 0f, 8f)));
            material.SetVector("_AuroraMotionShape", new Vector4(
                Mathf.Clamp(AuroraSwayAmount, 0f, 2f), Mathf.Clamp(AuroraFoldAmount, 0f, 2f), 0f, 0f));
            material.SetVector("_AuroraBreath", new Vector4(Mathf.Clamp01(AuroraBreathStrength),
                Mathf.Clamp(AuroraBreathPeriod, 2f, 60f), Mathf.Clamp(AuroraBreathFloor, 0.05f, 1f), 0f));
            material.SetVector("_AuroraEmission", new Vector4(
                Mathf.Clamp(AuroraRimGain, 0f, 3f), Mathf.Clamp(AuroraBodyGain, 0f, 3f),
                Mathf.Clamp(AuroraTailGain, 0f, 3f), Mathf.Clamp(AuroraTailLength, 0.3f, 2f)));
            material.SetVector("_AuroraEmissionShape", new Vector4(
                Mathf.Clamp(AuroraRimHeight, 0.03f, 0.4f), Mathf.Clamp(AuroraRimWidth, 0.3f, 3f),
                Mathf.Clamp(AuroraBodyHeight, 0.1f, 0.7f), Mathf.Clamp(AuroraBodySpread, 0.3f, 2f)));
            material.SetVector("_AuroraCurtainShape", new Vector4(
                Mathf.Clamp(AuroraMainWidth, 0.3f, 3f), Mathf.Clamp(AuroraCompanionWidth, 0.3f, 3f),
                Mathf.Clamp01(AuroraMainSoftness), Mathf.Clamp01(AuroraCompanionSoftness)));
            material.SetVector("_AuroraOrientation", new Vector4(
                Mathf.Clamp(AuroraDirectionSpread, 0f, 90f), Mathf.Clamp01(AuroraTiltVariation), 0f, 0f));
            material.SetVector("_AuroraFade", new Vector4(Mathf.Clamp01(AuroraFadeStrength),
                Mathf.Clamp(AuroraFadePeriod, 6f, 120f), Mathf.Clamp(AuroraFadeLength, 50000f, 1000000f),
                Mathf.Clamp01(AuroraFadeFloor)));
            material.SetFloat("_AuroraCoverage", Mathf.Clamp01(AuroraCoverage));
            material.SetFloat("_AuroraExtent", Mathf.Clamp(AuroraExtent, 100000f, 2000000f));
            material.SetFloat("_AuroraLayers", Mathf.Clamp(AuroraLayers, 1, AuroraCoherent ? 8 : 4));
            material.SetFloat("_AuroraColorLayers", Mathf.Clamp01(AuroraColorLayers));
            material.SetColor("_AuroraMiddleColor", AuroraMiddleColor);
            material.SetFloat("_AuroraUseGradient", AuroraUseGradient ? 1f : 0f);
            float rampStart = Mathf.Clamp(AuroraGradientRange.x, 0f, 0.99f);
            material.SetVector("_AuroraGradientRange", new Vector4(rampStart,
                Mathf.Clamp(AuroraGradientRange.y, rampStart + 0.01f, 1f), 0f, 0f));
            material.SetFloat("_AuroraBody", Mathf.Clamp01(AuroraBody));
            material.SetFloat("_AuroraHeightWarp", Mathf.Clamp01(AuroraHeightWarp));
            material.SetFloat("_AuroraLayerSpread", Mathf.Clamp01(AuroraLayerSpread));
            string signature = CloudSkyAuroraGradient.Encode(AuroraGradient);
            material.SetOverrideTag(CloudSkyAuroraGradient.Tag, signature);
            if (AuroraUseGradient)
            {
                if (auroraRampCache == null || signature != auroraRampSignature)
                {
                    if (auroraRampCache != null) DestroyImmediate(auroraRampCache);
                    auroraRampCache = CloudSkyAuroraGradient.Build(AuroraGradient);
                    auroraRampSignature = signature;
                }
                material.SetTexture("_AuroraRampTex", auroraRampCache);
            }
            material.SetFloat("_AuroraIntensity", Mathf.Clamp(AuroraIntensity, 0f, 5f));
            material.SetFloat("_AuroraHeading", Mathf.Repeat(AuroraHeading, 360f));
            material.SetFloat("_AuroraDistance", Mathf.Clamp(AuroraDistance, 20000f, 500000f));
            material.SetFloat("_AuroraBase", Mathf.Clamp(AuroraBase, 80000f, 250000f));
            material.SetFloat("_AuroraHeight", Mathf.Clamp(AuroraHeight, 20000f, 300000f));
            material.SetFloat("_AuroraWidth", Mathf.Clamp(AuroraWidth, 500f, 20000f));
            material.SetFloat("_AuroraScale", Mathf.Clamp(AuroraScale, 20000f, 500000f));
            material.SetFloat("_AuroraCurl", Mathf.Clamp01(AuroraCurl));
            material.SetFloat("_AuroraDetail", Mathf.Clamp01(AuroraDetail));
            material.SetFloat("_AuroraSpeed", Mathf.Clamp(AuroraSpeed, 0f, 2f));
            material.SetFloat("_AuroraSeed", Mathf.Clamp(AuroraSeed, 0, 1000));
            material.SetFloat("_AuroraSamples", Mathf.Clamp(AuroraSamples, 24, 192));
            material.SetFloat("_AuroraCurtains", Mathf.Clamp(AuroraCurtains, 1, 4));
            material.SetFloat("_AuroraSpacing", Mathf.Clamp(AuroraSpacing, 5000f, 150000f));
            material.SetFloat("_AuroraBreakup", Mathf.Clamp01(AuroraBreakup));
            material.SetColor("_AuroraLowerColor", AuroraLowerColor);
            material.SetColor("_AuroraUpperColor", AuroraUpperColor);
        }

        private void AttachSnapshot()
        {
            if (materialSnapshot != null && EditorUtility.IsPersistent(this)
                && !EditorUtility.IsPersistent(materialSnapshot))
                AssetDatabase.AddObjectToAsset(materialSnapshot, this);
        }

        private static void ClearNightCloudLightingCache(Material material)
        {
            // Incident-light textures belong to the renderer or bake, never to a saved profile.
            if (material.HasProperty("_NightCloudLightValid"))
                material.SetFloat("_NightCloudLightValid", 0f);
            if (material.HasProperty("_NightCloudLightLUT"))
                material.SetTexture("_NightCloudLightLUT", null);
        }

        private void OnEnable()
        {
            UpgradeSerializedData();
            // Instantiate may copy managed references; each profile owns only its own preview textures.
            transientCacheOwner = GetInstanceID();
            auroraRampCache = null;
            auroraRampSignature = null;
            cloudFamilyProfileCache = null;
            cloudFamilyProfileSignature = null;
        }

        private void UpgradeSerializedData()
        {
            if (version >= CurrentVersion) return;
            if (version < 2)
            {
                HighCloudFiberElongation = 0f;
                HighCloudSoftness = 0f;
                HighCloudLayerScatter = 0f;
                HighCloudIndependentWind = 0f;
                HighCloudWindDirection = 0f;
                HighCloudWindSpeed = 0f;
                HighCloudTint = Color.white;
                HighCloudLightResponse = 1f;
                HighCloudHorizonFade = 0f;
            }
            if (version < 3)
            {
                TwilightAutoExposure = 0.80f;
            }
            if (version < 4)
            {
                TwilightBlueClarity = 0.55f;
            }
            if (version < 5)
            {
                StarScintillation = 0.15f;
                ObservedGalaxy = true;
            }
            if (version < 6)
            {
                AltocumulusDensity = 1.0f;
                AltocumulusCohesion = 0.50f;
                AltocumulusBillowContrast = 1.0f;
                AltocumulusElongation = 1.0f;
                AltocumulusSelfShadow = 1.0f;
            }
            if (version < 7)
            {
                LightningSceneBounce = 1.0f;
                HeightFogDensity = 0f;
                HeightFogFalloff = 85f;
                HeightFogBaseAltitude = 0f;
                HeightFogValleyBillow = 0.65f;
                HeightFogTint = new Color(0.86f, 0.92f, 1.00f);
                HeightFogMaxDistanceKm = 24f;
                WeatherCycleEnabled = false;
                WeatherCyclePeriodMinutes = 12f;
                WeatherCycleManualPhase = -0.01f;
                WeatherCycleMode = 0;
                RainbowAutoCoupling = 0f;
                LunarOpticsEnabled = false;
                LunarCoronaIntensity = 1.0f;
                LunarHalo22Intensity = 0.85f;
                LunarCoronaRadiusScale = 1.0f;
                ContrailIntensity = 0f;
                ContrailCount = 2;
                ContrailSpread = 0.55f;
                ContrailHeading = 42f;
                DustHazeIntensity = 0f;
                WeatherGroundLevelY = -3f;
            }
            version = CurrentVersion;
        }

        private void EnsureTransientCacheOwner()
        {
            if (transientCacheOwner == GetInstanceID()) return;
            OnEnable();
        }

        private void OnDisable()
        {
            if (transientCacheOwner == GetInstanceID())
            {
                if (auroraRampCache != null) DestroyImmediate(auroraRampCache);
                if (cloudFamilyProfileCache != null) DestroyImmediate(cloudFamilyProfileCache);
            }
            auroraRampCache = null;
            auroraRampSignature = null;
            cloudFamilyProfileCache = null;
            cloudFamilyProfileSignature = null;
            transientCacheOwner = 0;
        }

        private static void ValidateSource(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != CloudSkyBuilder.ShaderName)
                throw new ArgumentException("A CloudSky physical sky material is required.", nameof(material));
        }

        private static void ValidateNewAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/", StringComparison.Ordinal)
                || !assetPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)
                || assetPath.Contains("..") || assetPath.Contains("\\"))
                throw new ArgumentException("Use a project-relative .asset path beneath Assets.", nameof(assetPath));
            if (AssetDatabase.LoadMainAssetAtPath(assetPath) != null || File.Exists(assetPath))
                throw new IOException("The target asset already exists: " + assetPath);
        }

        private static void SyncResolution(Material material, string textureName, string resolutionName)
        {
            Texture texture = material.GetTexture(textureName);
            if (texture != null)
                material.SetFloat(resolutionName, texture.width);
        }

        private static float HashToUnit(uint value)
        {
            unchecked
            {
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
            }
            return (value & 0x00FFFFFFu) / 16777216f;
        }
    }
}
