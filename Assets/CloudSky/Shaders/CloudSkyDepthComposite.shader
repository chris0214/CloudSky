Shader "CloudSky/BIRP/Scene Cloud Depth Composite"
{
    Properties
    {
        [Header(Atmosphere)]
        [NoScaleOffset] _SkyViewLUT ("Baked Sky View", 2D) = "black" {}
        [NoScaleOffset] _AtmosphereTransmittanceLUT ("Atmosphere Transmittance", 2D) = "white" {}
        [NoScaleOffset] _AtmosphereMultipleScatteringLUT ("Atmosphere Multiple Scattering", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _SpectralTransmittanceLUT ("Spectral Transmittance", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _SpectralMultiScatteringLUT ("Spectral Multi Scattering", 2D) = "black" {}
        [Enum(LegacyRGB,0,SpectralMultipleScattering,1)] _AtmosphereModel ("Atmosphere Model", Float) = 1
        _AirDensity ("Air Density", Range(0, 10)) = 1
        _AerosolDensity ("Aerosol Density", Range(0, 10)) = 1
        _OzoneDensity ("Ozone Density", Range(0, 10)) = 1
        [HideInInspector] _AtmosphereParams ("Atmosphere ScaleHeight SSA SolarOptics SceneAP", Vector) = (0.80, 0.972, 1.0, 0.0)
        _SunDirection ("Direction to Sun", Vector) = (0.45, 0.65, 0.61, 0)
        [HDR] _SunColor ("Sun Color", Color) = (1, 0.98, 0.94, 1)
        _SunIntensity ("Solar Intensity", Range(0, 60)) = 14
        _AtmosphereAltitude ("Atmosphere Observer Altitude (m)", Float) = 200
        _GroundColor ("Ground Albedo", Color) = (0.12, 0.14, 0.16, 1)
        [HideInInspector] _BakedAtmosphereAltitude ("Baked Observer Altitude", Float) = 0
        _Exposure ("Exposure", Range(0.1, 4)) = 0.75
        _TwilightAutoExposure ("Twilight Auto Exposure", Range(0, 1)) = 0.80
        _TwilightBlueClarity ("Twilight Blue Clarity", Range(0, 1)) = 0.55
        [HideInInspector] _NightAtmosphere ("Atmospheric Night Integration", Float) = 0
        [HideInInspector] _AuroraEnabled ("Aurora Enabled", Float) = 0
        [Toggle(_CLOUDSKY_TONEMAP)] _ToneMap ("Apply Sky Tone Mapping", Float) = 1
        _SkySteps ("Dynamic Atmosphere Steps", Range(4, 32)) = 12

        [Header(Moon)]
        [ToggleUI] _MoonEnabled ("Moon Enabled", Float) = 0
        [NoScaleOffset] _MoonAlbedoTex ("Moon Surface Albedo", 2D) = "white" {}
        _MoonDirection ("Direction to Moon", Vector) = (0, 0.5735764, 0.819152, 0)
        [HideInInspector] _MoonSunDirection ("Moon Surface Solar Direction", Vector) = (0, -0.5735764, -0.819152, 0)
        [HDR] _MoonColor ("Moon Color", Color) = (1, 0.97, 0.91, 1)
        _MoonIntensity ("Full Moon Illumination", Range(0, 4)) = 0.08
        _MoonDiskIntensity ("Moon Surface Brightness", Range(0, 40)) = 8
        _MoonAngularRadius ("Moon Angular Radius", Range(0.01, 5)) = 0.259
        _MoonRotation ("Moon Surface Rotation", Range(0, 360)) = 0
        [HideInInspector] _MoonPhaseBrightness ("Moon Integrated Phase Brightness", Float) = 1
        [ToggleUI] _MoonPhaseFromSun ("Moon Phase From Sun", Float) = 1
        _MoonPhaseAngle ("Moon Phase Override", Range(0, 180)) = 0
        [HideInInspector] [NoScaleOffset] _MoonSkyViewLUT ("Moon Sky View", 2D) = "black" {}
        [HideInInspector] _MoonSkyViewValid ("Moon Sky View Valid", Float) = 0

        [Header(Cloud Shape)]
        [NoScaleOffset] _UdsFormationTex ("NNK Formation Volume 3D", 3D) = "black" {}
        [NoScaleOffset] _UdsCellsTex ("NNK Cells Volume 3D", 3D) = "black" {}
        [NoScaleOffset] _NnkScShapeTex ("NNK SC Shape Volume 3D", 3D) = "white" {}
        [NoScaleOffset] _UdsProfileTex ("NNK Cloud Profile LUT", 2D) = "black" {}
        [NoScaleOffset] _NnkOvercastTurbTex ("NNK Overcast Turbulence 2D", 2D) = "gray" {}
        [NoScaleOffset] _NnkSupercellCurlTex ("NNK Supercell Curl 2D", 2D) = "black" {}
        [NoScaleOffset] _NnkCloudPaintTex ("NNK Cloud Paint RT", 2D) = "black" {}
        [HideInInspector] _UdsPositionCm ("NNK Source Position", Vector) = (0, 0, 0, 0)
        [HideInInspector] _UdsNoiseScaleCm ("NNK Source Noise Period", Vector) = (118000, 118000, 80000, 0)
        [HideInInspector] _UdsShape ("NNK Density Period Shift Mip", Vector) = (1.311, 1200000, 0, 0)
        [HideInInspector] _UdsMacro ("NNK Macro Scale Variation Simplified FOV", Vector) = (1.30, 0.16, 0, 0.8552113)
        [HideInInspector] _UdsFloor ("NNK Floor Clear Cloudy Erosion Minimum", Vector) = (0.10, 0.80, 3, 0)
        [HideInInspector] _UdsErosion ("NNK Erosion HF Distortion Octaves", Vector) = (1.2, 0.24, 0.21, 2)
        [HideInInspector] _UdsDistance ("NNK HF Close Fade Offset Distance", Vector) = (1500000, 600, 3600, 0)
        [HideInInspector] _UdsFormation ("NNK Phase Speed Extinction V11", Vector) = (0.25, 0.7, 9.2, 1)
        [HideInInspector] _NnkLayerParams ("NNK Two Layers Parameters", Vector) = (0, 1.18, 1.11, 0.45)
        [HideInInspector] _NnkLayer2Scale ("NNK Layer 2 Scale Mip Towering", Vector) = (0.6, 1.4, 1.0, 0.62)
        [HideInInspector] _NnkDetailExtra ("NNK Curl Overcast FloorShade Paint", Vector) = (0, 0.72, 0.52, 0)
        [HideInInspector] _NnkCloudPaintMapping ("NNK Cloud Paint Mapping", Vector) = (0, 0, 30000, 1)
        [HideInInspector] _NnkCbGeo ("NNK Supercell Coverage Anvil Height Scale", Vector) = (0, 0.95, 7600, 90000)
        [HideInInspector] _NnkCbLook ("NNK Supercell Skew Occlusion Density", Vector) = (3000, 0.65, 1.35, 0)
        [HideInInspector] _NnkCbOffset ("NNK Supercell Offset And WindDir", Vector) = (6500, 23500, 1, 0)
        [HideInInspector] _NnkPrecision ("NNK Precision BottomSmooth EdgeCrisp NearDetail WispyEdge", Vector) = (0.09, 0.68, 0.68, 0.30)
        [HideInInspector] _NnkPhiFwdParams ("NNK PhiFwd Intensity MSBuild BoundaryConf Compress", Vector) = (0.62, 0.28, 0.72, 0.62)
        [HideInInspector] _NnkPhiFwdOptics ("NNK PhiFwd DepthBias DepthPow EdgeODScale EdgeCurvePow", Vector) = (0.0, 1.20, 0.14, 0.65)
        [HideInInspector] _NnkScParams ("NNK SC MainMode Hybrid ShapeScale Reserved", Vector) = (0, 0.55, 6000, 0)
        [HideInInspector] _NnkScLayers ("NNK SC Stratus Stratocumulus Cumulus Reserved", Vector) = (0.25, 0.85, 1.0, 0)
        [HideInInspector] _NnkAiryStyle ("NNK SoftRim Translucency BlueShadow Plumpness", Vector) = (0.18, 0.55, 0.28, 0.0)
        [HideInInspector] _NnkClusterStyle ("NNK Cluster Grouping Scale CoreSolidness", Vector) = (0, 28000, 0, 0)
        [HideInInspector] _NnkSpecialtyClouds ("NNK Mammatus Congestus NimboPannus Reserved", Vector) = (0, 0, 0, 0)
        [ToggleUI] _CloudBodyEnabled ("Generated Cloud Body", Float) = 0
        [NoScaleOffset] _CloudBodyTex ("Generated Density Volume", 3D) = "black" {}
        _CloudBodyCenter ("Cloud Body World Center (m)", Vector) = (0, 3000, 8000, 0)
        _CloudBodySize ("Cloud Body Full Size (m)", Vector) = (4200, 2400, 3600, 0)
        _CloudBodyDensity ("Cloud Body Density Multiplier", Range(0, 4)) = 1
        [HideInInspector] _CloudBodyYaw ("Cloud Body Yaw Cos Sin", Vector) = (1, 0, 0, 0)
        [HideInInspector] _CloudBodyResolution ("Cloud Body Texels and Last Mip", Vector) = (128, 128, 128, 0)
        [HideInInspector] _CloudBodyTopAltitude ("Cloud Body Highest Altitude (m)", Float) = 4200
        [ToggleUI] _ReferenceCloudsEnabled ("Sky Creator Cloud Shapes", Float) = 0
        [NoScaleOffset] _ReferenceCloudMap ("Reference Cloud Regions RGBA", 2D) = "black" {}
        [NoScaleOffset] _ReferenceVariationMap ("Reference Coverage Variation", 2D) = "white" {}
        [NoScaleOffset] _ReferenceTurbulenceMap ("Reference Turbulence", 2D) = "gray" {}
        [NoScaleOffset] _ReferenceHeightLayers ("Reference Layer Profiles", 2D) = "white" {}
        [NoScaleOffset] _ReferenceHeightParameters ("Reference Height Parameters", 2D) = "white" {}
        [NoScaleOffset] _ReferenceShapeTex ("Reference Shape Noise", 3D) = "white" {}
        [NoScaleOffset] _ReferenceDetailTex ("Reference Detail Noise", 3D) = "white" {}
        _ReferenceCoverage ("Stratus / Stratocumulus / Cumulus / Cumulonimbus", Vector) = (0, 0.75, 0.75, 0)
        _ReferenceCoverageVariation ("Layer Coverage Variations", Vector) = (0.5, 0.5, 0.5, 0)
        _ReferenceHeightVariation ("Layer Height Variations", Vector) = (0.5, 0.5, 0.5, 0.5)
        _ReferenceDensityHeight ("Density Bottom / Middle / Top", Vector) = (0.001, 0.05, 0.1, 0)
        _ReferenceShapeWeights ("Shape Noise Weights", Vector) = (0.5, 0.625, 0.25, 0.125)
        _ReferenceDetailWeights ("Detail Noise Weights", Vector) = (0.625, 0.25, 0.125, 0)
        _ReferenceScales ("Map / Variation / Turbulence Periods (m)", Vector) = (50000, 50000, 4000, 0)
        _ReferenceMapOffset ("Reference Map Offset UV", Vector) = (0, 0, 0, 0)
        _ReferenceAnvil ("Reference Anvil", Range(0, 1)) = 0
        _ReferenceTurbulence ("Reference Turbulence", Range(0, 1)) = 0.25
        _ReferenceWindSkew ("Reference Height Wind Skew", Range(0, 0.5)) = 0
        _ReferenceDetailStrength ("Reference Detail Erosion", Range(0, 1)) = 1
        _ReferenceStormBody ("Tower Strength / Height / Width / Crown Base", Vector) = (0, 0.9, 0.55, 0)
        _ReferenceStormRegion ("Storm Tower Center XZ / Radii (m)", Vector) = (30000, 24000, 7500, 6000)
        _ReferenceSculpt ("Structure Strength / Period / Fine Strength / Period", Vector) = (0, 1800, 0, 180)
        _ReferenceVolume ("Body Lobes / Base Relief / Period / Local Storm", Vector) = (0, 0, 2400, 0)
        _ReferenceFairWeather ("Background Coverage / Base / Thickness / Density", Vector) = (0, 1600, 5000, 1.61)
        _ReferenceFairWeatherScales ("Background Shape / Detail / Weather Period", Vector) = (7000, 450, 15000, 0)
        [HideInInspector] _ReferenceShapeResolution ("Reference Shape Resolution", Float) = 128
        [HideInInspector] _ReferenceDetailResolution ("Reference Detail Resolution", Float) = 64
        [ToggleUI] _ReferenceBackgroundEnabled ("Reference Background Clouds", Float) = 0
        [NoScaleOffset] _ReferenceBackgroundTex ("Reference Background RGB Layers", 2D) = "black" {}
        _ReferenceBackgroundLayers ("Background A / B / C / Intensity", Vector) = (0.5, 0.5, 0.5, 1)
        _ReferenceBackgroundContrast ("Reference Background Contrast", Range(0.1, 6)) = 3
        _ReferenceBackgroundRotation ("Reference Background Rotation", Range(0, 360)) = 0
        [HideInInspector] _ReferenceBackgroundScale ("Background A B C Scale", Vector) = (1, 1, 1, 0)
        [HideInInspector] _ReferenceBackgroundLayerRotation ("Background A B C Heading", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ReferenceBackgroundCoverage ("Background A B C Coverage", Vector) = (1, 1, 1, 0)
        [HideInInspector] _ReferenceBackgroundAngularSpeed ("Background A B C Degrees Per Second", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ReferenceBackgroundOptics ("Background Softness Optical Depth", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _ShapeTex ("Base Shape", 3D) = "white" {}
        [NoScaleOffset] _DetailTex ("Detail Erosion", 3D) = "white" {}
        [NoScaleOffset] _WeatherTex ("Weather", 2D) = "white" {}
        [NoScaleOffset] _CloudProfileTex ("Coverage and Height Profile", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _CloudFamilyProfileTex ("Cloud Family Height Profile", 2D) = "white" {}
        [HideInInspector] _CloudFamilyProfileValid ("Cloud Family Height Profile Valid", Float) = 0
        [HideInInspector] _ShapeResolution ("Shape Texture Resolution", Float) = 128
        [HideInInspector] _DetailResolution ("Detail Texture Resolution", Float) = 64
        _CloudBase ("Cloud Base (m)", Float) = 1800
        _CloudThickness ("Cloud Thickness (m)", Float) = 2000
        _Coverage ("Coverage", Range(0, 1)) = 0.58
        _Density ("Density", Range(0.1, 5)) = 2
        [HideInInspector] _CloudShape ("Cloud Shape Model", Float) = 12
        [HideInInspector] _CloudShapeMask ("Enabled Low Cloud Shapes", Float) = -1
        [HideInInspector][NoScaleOffset] _AnvilSigma ("Anvil Extinction Volume", 3D) = "black" {}
        [HideInInspector] _AnvilVolumeMin ("Anvil Volume Origin", Vector) = (0,0,0,0)
        [HideInInspector] _AnvilVolumeSize ("Anvil Volume Size", Vector) = (1,1,1,0)
        [HideInInspector] _AnvilDensity ("Anvil Density", Float) = 0
        [HideInInspector] _AnvilUdsEnabled ("Anvil Plus UDS", Float) = 0
        [HideInInspector] _AnvilScatter ("Anvil Field", Vector) = (48000,0,17,0)
        _CloudDevelopment ("Cloud Top Development", Range(0, 1)) = 0.85
        _BottomFlattening ("Cloud Bottom Flattening", Range(0, 1)) = 0.75
        _BaseSoftness ("Cloud Bottom Softness", Range(0.005, 0.3)) = 0.055
        _TopSoftness ("Cloud Top Softness", Range(0.02, 0.5)) = 0.18
        _VerticalStretch ("Vertical Noise Stretch", Range(0.25, 4)) = 1
        _BillowStrength ("Billowy Shape Blend", Range(0, 1)) = 0.75
        _BillowScale ("Fair Weather Billow Period (m)", Float) = 3200
        _CloudEdgeWidth ("Fair Weather Density Edge Width", Range(0.02, 0.3)) = 0.083333
        _FairWeatherRefinement ("Fair Weather Edge Refinement", Range(0, 1)) = 0
        _CloudDetailCarving ("Cloud Surface Carving", Range(0, 1)) = 0
        _CloudDetailWarp ("Cloud Detail Warp", Range(0, 1)) = 0
        _CloudMediumRecess ("Cloud Medium Recess", Range(0, 1)) = 0
        _LayerConnectivity ("Layer Connectivity", Range(0, 1)) = 0.65
        _LayerUndulation ("Layer Height Undulation", Range(0, 1)) = 0.4
        _CloudBaseVariation ("Cloud Base Height Variation", Range(0, 1)) = 0.3
        _ScudAmount ("Low Scud Amount", Range(0, 1)) = 0.2
        _TowerSpread ("Tower Width", Range(0.1, 1)) = 0.45
        _WispyStrength ("Wispy Detail Blend", Range(0, 1)) = 0.2
        _Turbulence ("Noise Domain Warp", Range(0, 1)) = 0.18
        _WeatherVariation ("Weather Height Variation", Range(0, 1)) = 0.4
        _CellScale ("Cloud Bank or Tower Spacing (m)", Float) = 5000
        _AnvilHeight ("Anvil Start Height", Range(0.45, 0.9)) = 0.72
        _AnvilSpread ("Anvil Spread", Range(0, 1)) = 0.65
        _ShapeErosion ("Large Cloud Billows", Range(0, 1.5)) = 1.15
        _HeightShear ("Cloud Height Wind Shear", Range(0, 0.6)) = 0.18
        _BaseScale ("Base Noise Period (m)", Float) = 3200
        _DetailScale ("Detail Noise Period (m)", Float) = 1000
        _DetailStrength ("Detail Erosion", Range(0, 1)) = 0.65
        _WeatherWorldSize ("Weather Period (m)", Float) = 14000
        _Wind ("Wind XZ, Speed, Vertical Detail Speed", Vector) = (0.8, 0.6, 12, 1)
        [HideInInspector] _CloudTime ("Time Override (-1 uses scene time)", Float) = -1
        [HideInInspector] _CloudSeedOffset ("Deterministic Cloud Layout Offset", Vector) = (0, 0, 0, 0)

        [Header(Cloud Light)]
        _CloudTint ("Cloud Albedo", Color) = (0.98, 0.99, 1, 1)
        _Extinction ("Extinction per Meter", Range(0.0001, 0.02)) = 0.002
        _ForwardScattering ("Forward Scattering", Range(0, 0.9)) = 0.72
        _BackwardScattering ("Backward Scattering", Range(0, 0.7)) = 0.20
        _MultipleScattering ("Multiple Scattering Contribution", Range(0, 0.9)) = 0.55
        [HideInInspector] _DiffuseIntensity ("Internal Diffusion Strength", Range(0, 3)) = 0.6
        [HideInInspector] _DiffusionModel ("Diffusion Model", Float) = 1
        [HideInInspector] _DiffusionReferenceLength ("Diffusion Reference Length (m)", Range(1, 500)) = 100
        [HideInInspector] _DiffusionHigherOrders ("Retained Directional Higher Orders", Range(0, 1)) = 0.25
        _AmbientIntensity ("Cloud Ambient Light", Range(0, 4)) = 0.75
        _SunCloudIntensity ("Sun Cloud Illumination", Range(0, 8)) = 1.25
        _MoonCloudIntensity ("Moon Cloud Illumination", Range(0, 12)) = 3
        _StarCloudIntensity ("Star and Galaxy Cloud Illumination", Range(0, 8)) = 1.35
        [HideInInspector] _StarsEnabled ("Stars Enabled", Float) = 0
        [HideInInspector] _StarIntensity ("Star Intensity", Float) = 1
        [HideInInspector] _GalaxyEnabled ("Galaxy Enabled", Float) = 0
        [HideInInspector] _GalaxyIntensity ("Galaxy Intensity", Float) = 1
        [HideInInspector] _WorldToEquatorial0 ("Equatorial X", Vector) = (0, 0, 1, 0)
        [HideInInspector] _WorldToEquatorial1 ("Equatorial Y", Vector) = (1, 0, 0, 0)
        [HideInInspector] _WorldToEquatorial2 ("Equatorial Z", Vector) = (0, 1, 0, 0)
        _NightCloudAmbient ("Night Cloud Upper Ambient", Range(0, 0.1)) = 0.012
        [HDR] _NightCloudTopColor ("Night Cloud Upper Color", Color) = (0.32, 0.42, 0.65, 1)
        _CloudLightPollution ("Night Cloud Lower Ambient", Range(0, 0.1)) = 0
        [HDR] _NightCloudBottomColor ("Night Cloud Lower Color", Color) = (1, 0.65, 0.38, 1)
        [HideInInspector] [NoScaleOffset] _NightCloudLightLUT ("Night Cloud Incident Moments", 2D) = "black" {}
        [HideInInspector] _NightCloudLightValid ("Night Cloud Incident Valid", Float) = 0
        [HideInInspector] _PowderStrength ("Legacy Powder Unused", Range(0, 1)) = 0
        _AerialPerspective ("Cloud Aerial Perspective Strength", Range(0, 4)) = 1

        [Header(High Clouds)]
        [Toggle(_CLOUDSKY_HIGH)] _HighClouds ("High Cloud Layer", Float) = 0
        _HighCloudCoverage ("High Cloud Coverage", Range(0, 1)) = 0.22
        _HighCloudAltitude ("High Cloud Altitude (m)", Float) = 6500
        _HighCloudOpacity ("High Cloud Opacity", Range(0, 1)) = 0.10
        [Enum(Cirrus,4,Altocumulus,5,Altostratus,6,Noctilucent,7)] _HighCloudShape ("High Cloud Shape", Float) = 4
        [HideInInspector] _HighCloudShapeMask ("Enabled High Cloud Shapes", Float) = -1
        _HighCloudScale ("High Cloud Period (m)", Float) = 16000
        _HighCloudRotation ("High Cloud Heading", Range(0, 360)) = 0
        _HighCloudDetail ("High Cloud Detail", Range(0, 1)) = 0.5
        _HighCloudThickness ("High Cloud Thickness (m)", Range(100, 4000)) = 700
        _HighCloudFibers ("High Cloud Fiber Contrast", Range(0, 1)) = 0.6
        _HighCloudCurl ("High Cloud Fiber Curl", Range(0, 1)) = 0.45
        _HighCloudWindShear ("High Cloud Height Wind Shear", Range(0, 1)) = 0.35
        _HighCloudLayers ("High Cloud Depth Samples", Range(1, 32)) = 20
        _HighCloudFiberElongation ("High Cloud Fiber Elongation", Range(0, 1)) = 0
        _HighCloudSoftness ("High Cloud Edge Softness", Range(0, 1)) = 0
        _HighCloudLayerScatter ("High Cloud Layer Scatter", Range(0, 1)) = 0
        _HighCloudIndependentWind ("High Cloud Independent Wind", Range(0, 1)) = 0
        _HighCloudWindDirection ("High Cloud Wind Direction", Range(0, 360)) = 0
        _HighCloudWindSpeed ("High Cloud Wind Speed (m/s)", Range(0, 80)) = 0
        [HDR] _HighCloudTint ("High Cloud Tint", Color) = (1, 1, 1, 1)
        _HighCloudLightResponse ("High Cloud Light Response", Range(0, 2)) = 1
        _HighCloudHorizonFade ("High Cloud Horizon Fade", Range(0, 1)) = 0
        [HideInInspector] _HighCloudAcParams ("Altocumulus Density Cohesion Contrast Elongation", Vector) = (1, 0.5, 1, 1)
        [HideInInspector] _HighCloudAcShadow ("Altocumulus Self Shadow", Float) = 1
        [NoScaleOffset] _HighCloudTex ("Optional Cirrus Fiber Texture", 2D) = "white" {}
        [HideInInspector] _HighCloudTexValid ("Cirrus Fiber Texture Valid", Float) = 0
        [HideInInspector] _HighCloud3DTexValid ("High Cloud 3D Volumes Valid", Float) = 0

        [Header(Quality)]
        _ViewSteps ("View Samples", Range(16, 512)) = 128
        _LightSteps ("Sun Samples", Range(2, 64)) = 8
        _MaxCloudDistance ("Maximum Cloud Distance (m)", Float) = 70000
        _MirrorQuality ("Mirror Quality (0 hides main clouds)", Range(0, 1)) = 0.45
        [HideInInspector] _StormLightning ("Storm Lightning Intensity Freq Bolt Radius", Vector) = (0, 0.38, 0.55, 3600)
        [HideInInspector] [HDR] _StormLightningColor ("Storm Lightning Color", Color) = (0.76, 0.85, 1.0, 1)
        [HideInInspector] _WeatherPrecip ("Weather Rain Snow Virga WindTilt", Vector) = (0, 0, 0, 0.45)
        [HideInInspector] _WeatherPrecipLook ("Weather DropScale FlakeScale Speed Opacity", Vector) = (1, 1, 1, 1)
        [HideInInspector] _WeatherPrecipTint ("Weather Precip Tint", Color) = (0.90, 0.95, 1.0, 1)
        [HideInInspector] _StormSceneBounce ("Lightning 3D Scene Illumination", Float) = 1.0
        [HideInInspector] _WeatherHeightFog ("HeightFog Density Falloff BaseAlt ValleyBillow", Vector) = (0, 85, 0, 0.65)
        [HideInInspector] _WeatherFogTint ("Height And Valley Fog Tint", Color) = (0.86, 0.92, 1.0, 1)
        [HideInInspector] _WeatherSpecialAtmos ("BlowingSnow DustHaze MaxFogDistKm GroundY", Vector) = (0, 0, 24, -3)
        [HideInInspector] _WeatherSurfaceParams ("Surface Wetness Puddles Ripples SnowAccum", Vector) = (0, 0.82, 1.0, 0)
        [HideInInspector] _WeatherSurfaceAuto ("Surface Auto PuddleScale Sparkle DistHaze", Vector) = (1, 18.0, 0.70, 0.00003)
        [HideInInspector] _WeatherCycleParams ("Weather Cycle Enabled PeriodSec ManualPhase Mode", Vector) = (0, 720, -1, 0)
        [HideInInspector] _RainbowAutoCoupling ("Rainbow Auto Weather Coupling", Float) = 0
        [HideInInspector] _LunarOptics ("Lunar Corona Halo22 RadiusScale Enabled", Vector) = (1.0, 0.85, 1.0, 0)
        [HideInInspector] _ContrailParams ("Jet Contrail Intensity Count Spread Heading", Vector) = (0, 2, 0.55, 42)
    }

    SubShader
    {
        // Renders after all opaque geometry & skybox (Background/Geometry) and before Transparent water/FX,
        // compositing clouds that lie closer to the camera than the opaque depth buffer (Zero C# runtime scripts).
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One SrcAlpha
            ColorMask RGB

            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ _CLOUDSKY_TONEMAP
            #pragma shader_feature_local _ _CLOUDSKY_HIGH
            #pragma shader_feature_local _ _CLOUDSKY_SC_COMPOSITION
            #pragma shader_feature_local _ _CLOUDSKY_LAYERED_CLOUDS _CLOUDSKY_STORM_CLOUDS _CLOUDSKY_DEFAULT_CLOUDS
            #pragma shader_feature_local _ _CLOUDSKY_DETAIL_WARP
            #pragma shader_feature_local _ _CLOUDSKY_MEDIUM_RECESS
            #pragma shader_feature_local _ _CLOUDSKY_CLOUD_BODY _CLOUDSKY_REFERENCE_CLOUDS _CLOUDSKY_UDS_NATIVE _CLOUDSKY_MIXED_CLOUDS _CLOUDSKY_ANVIL
            #pragma shader_feature_local _ _CLOUDSKY_REFERENCE_ART
            #include "UnityCG.cginc"

            float _AtmosphereAltitude;
            #define CLOUDSKY_AUTHORED_CLOUD_SELECTION
            #include "Includes/CloudSkyAtmosphere.cginc"
            #include "Includes/CloudSkyClouds.cginc"
            #include "Includes/CloudSkyCelestial.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _SunDirection;
            float4 _SunColor;
            float _SunIntensity;
            float _Exposure;
            float _SkySteps;
            float _NightAtmosphere;
            float _AuroraEnabled;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 rayWS : TEXCOORD1;
                float viewZ : TEXCOORD2;
                nointerpolation float3 ambientTop : TEXCOORD3;
                nointerpolation float3 ambientBottom : TEXCOORD4;
                nointerpolation float3 moonAmbientTop : TEXCOORD5;
                nointerpolation float3 moonAmbientBottom : TEXCOORD6;
                nointerpolation float3 ambientSunHorizon : TEXCOORD7;
                nointerpolation float3 moonAmbientSunHorizon : TEXCOORD8;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 worldPos;
                if (unity_OrthoParams.w > 0.5)
                {
                    float3 camRight = UNITY_MATRIX_V[0].xyz;
                    float3 camUp = UNITY_MATRIX_V[1].xyz;
                    float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                    float midZ = lerp(_ProjectionParams.y, _ProjectionParams.z, 0.5);
                    float3 lateral = camRight * (v.vertex.x * unity_OrthoParams.x * 2.2)
                                   + camUp * (v.vertex.y * unity_OrthoParams.y * 2.2);
                    worldPos = _WorldSpaceCameraPos + lateral + camFwd * (midZ + v.vertex.z * (_ProjectionParams.z - _ProjectionParams.y) * 0.5);
                    o.vertex = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
                    o.rayWS = _WorldSpaceCameraPos + lateral;
                    o.viewZ = 1.0;
                }
                else
                {
                    float minHalf = _ProjectionParams.y * 4.0;
                    float maxHalf = _ProjectionParams.z * 0.45;
                    float halfExt = clamp(_ProjectionParams.y * 8.0, minHalf, max(maxHalf, minHalf));
                    float3 localOffset = v.vertex.xyz * (2.0 * halfExt);
                    worldPos = _WorldSpaceCameraPos + localOffset;
                    o.vertex = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
                    o.rayWS = localOffset;
                    o.viewZ = -mul((float3x3)UNITY_MATRIX_V, localOffset).z;
                }
                o.screenPos = ComputeScreenPos(o.vertex);

                float3 sunDirection = normalize(_SunDirection.xyz + float3(0.0, 1e-6, 0.0));
                float heightKm = max((_AtmosphereAltitude + _WorldSpaceCameraPos.y) * 0.001, 0.003);
                float3 sunEnergy = _SunColor.rgb * _SunIntensity;
                float3 sunHorizon;
                float3 antiSunHorizon;
                CSGetHorizonSampleDirections(sunDirection, sunHorizon, antiSunHorizon);
                if (_SkyViewLUT_TexelSize.z > 4.0)
                {
                    o.ambientTop = CloudSkySampleSky(float3(0.0, 1.0, 0.0), sunDirection) * sunEnergy;
                    o.ambientSunHorizon = CloudSkySampleSky(sunHorizon, sunDirection) * sunEnergy;
                    o.ambientBottom = CloudSkySampleSky(antiSunHorizon, sunDirection) * sunEnergy;
                }
                else
                {
                    int ambSteps = (int)max(_SkySteps * 0.5, 4.0);
                    o.ambientTop = CloudSkyEvaluateAtmosphere(float3(0.0, 1.0, 0.0), sunDirection,
                        heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
                    o.ambientSunHorizon = CloudSkyEvaluateAtmosphere(sunHorizon, sunDirection,
                        heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
                    o.ambientBottom = CloudSkyEvaluateAtmosphere(antiSunHorizon, sunDirection,
                        heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
                }
                CSApplyCanopyAndStarCloudAmbient(sunDirection, sunEnergy, o.ambientTop, o.ambientSunHorizon, o.ambientBottom);
                o.moonAmbientTop = 0.0;
                o.moonAmbientSunHorizon = 0.0;
                o.moonAmbientBottom = 0.0;
                if (_MoonEnabled > 0.5)
                {
                    float3 moonDirection = normalize(_MoonDirection.xyz + float3(0.0, 1e-6, 0.0));
                    float moonNightGate = 1.0 - smoothstep(-0.105, -0.010, sunDirection.y);
                    float3 moonEnergy = _MoonColor.rgb * max(_MoonIntensity, 0.0) * max(_MoonPhaseBrightness, 0.0) * moonNightGate;
                    if (any(moonEnergy > 0.0))
                    {
                        int moonAmbSteps = (int)max(_SkySteps * 0.5, 4.0);
                        float3 moonHorizon;
                        float3 antiMoonHorizon;
                        CSGetHorizonSampleDirections(moonDirection, moonHorizon, antiMoonHorizon);
                        o.moonAmbientTop = CSMoonSky(float3(0.0, 1.0, 0.0), moonDirection,
                            heightKm, moonAmbSteps, _GroundColor.rgb) * moonEnergy;
                        o.moonAmbientSunHorizon = CSMoonSky(moonHorizon, moonDirection,
                            heightKm, moonAmbSteps, _GroundColor.rgb) * moonEnergy;
                        o.moonAmbientBottom = CSMoonSky(antiMoonHorizon, moonDirection,
                            heightKm, moonAmbSteps, _GroundColor.rgb) * moonEnergy;
                    }
                }
                return o;
            }

            float CSInterleavedGradientNoise(float2 pixelCoord)
            {
                return lerp(0.04, 0.96, frac(52.9829189 * frac(dot(pixelCoord, float2(0.06711056, 0.00583715)))));
            }

            float3 CSToneMap(float3 value)
            {
                return saturate((value * (2.51 * value + 0.03))
                                / (value * (2.43 * value + 0.59) + 0.14));
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_VRChatMirrorMode > 0.5)
                    return float4(0.0, 0.0, 0.0, 1.0);

                float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
            #if defined(UNITY_REVERSED_Z)
                // Pure sky clears to exact 0.0 in Reversed-Z; Linear01Depth >= 0.9999 catches far-plane sky without
                // misclassifying distant terrain when SceneView uses a tiny nearClip (where rawDepth < 1e-6).
                if (rawDepth <= 0.0 || rawDepth >= 1.0 || Linear01Depth(rawDepth) >= 0.9999)
                    return float4(0.0, 0.0, 0.0, 1.0);
            #else
                if (rawDepth >= 1.0 || rawDepth <= 0.0 || Linear01Depth(rawDepth) >= 0.9999)
                    return float4(0.0, 0.0, 0.0, 1.0);
            #endif

                float3 originWS = _WorldSpaceCameraPos;
                float3 direction;
                float sceneDist;
                if (unity_OrthoParams.w > 0.5)
                {
                    direction = normalize(-UNITY_MATRIX_V[2].xyz);
                    originWS = i.rayWS;
                #if defined(UNITY_REVERSED_Z)
                    float d01 = 1.0 - rawDepth;
                #else
                    float d01 = rawDepth;
                #endif
                    sceneDist = lerp(_ProjectionParams.y, _ProjectionParams.z, d01);
                }
                else
                {
                    direction = normalize(i.rayWS);
                    float eyeDepth = LinearEyeDepth(rawDepth);
                    sceneDist = eyeDepth * (length(i.rayWS) / max(i.viewZ, 1e-6));
                }

                float3 sunDirection = normalize(_SunDirection.xyz + float3(0.0, 1e-6, 0.0));
                float3 sunColor = _SunColor.rgb * _SunIntensity;
                float3 moonDirection = float3(0.0, 1.0, 0.0);
                float3 moonColor = 0.0;
                if (_MoonEnabled > 0.5)
                {
                    moonDirection = normalize(_MoonDirection.xyz + float3(0.0, 1e-6, 0.0));
                    float moonNightGate = 1.0 - smoothstep(-0.105, -0.010, sunDirection.y);
                    moonColor = _MoonColor.rgb * max(_MoonIntensity, 0.0) * max(_MoonPhaseBrightness, 0.0) * moonNightGate;
                }

                float rayFootprint = max(length(ddx(direction)), length(ddy(direction)));
                float pixelJitter = CSInterleavedGradientNoise(i.vertex.xy);
                CSCloudResult clouds = CSCloudTraceSceneWithHorizon(originWS, direction, sunDirection, sunColor,
                    i.ambientTop, i.ambientSunHorizon, i.ambientBottom, rayFootprint, pixelJitter,
                    moonDirection, moonColor, i.moonAmbientTop, i.moonAmbientSunHorizon, i.moonAmbientBottom, sceneDist);
                float4 high = CSHighCloudSceneWithHorizon(originWS, direction, sunDirection, sunColor, i.ambientTop, i.ambientSunHorizon,
                    moonDirection, moonColor, i.moonAmbientTop, i.ambientTop, sceneDist, pixelJitter);

                float totalTrans = saturate(clouds.transmittance * high.a);
                bool hasStage4Atmos = (_StormLightning.x > 0.001 || _WeatherPrecip.z > 0.004 || (_WeatherPrecip.x + _WeatherPrecip.y) > 0.01);
                if (totalTrans >= 0.9999 && !hasStage4Atmos)
                    return float4(0.0, 0.0, 0.0, 1.0);

                float highDistance = 0.0;
                bool highAirEnabled = false;
            #if defined(_CLOUDSKY_HIGH)
                if (high.a < 0.99999 && _AerialPerspective > 0.0
            #if defined(_CLOUDSKY_SC_COMPOSITION)
                    && _ReferenceBackgroundEnabled <= 0.5
            #endif
                    )
                {
                    float highStart;
                    float highEnd;
                    float highBase = CSHighCloudBase();
                    if (CSCloudLayerRangeLimited(originWS, direction, highBase,
                        highBase + max(_HighCloudThickness, 1.0), sceneDist, highStart, highEnd))
                    {
                        highDistance = (highStart + highEnd) * 0.5;
                        highAirEnabled = true;
                    }
                }
                const int airSourceCount = 4;
            #else
                const int airSourceCount = 2;
            #endif
                float3 cloudRadiance = clouds.radiance;
                bool lowAirEnabled = (clouds.transmittance < 0.9999 && clouds.meanDistance > 1.0 && _AerialPerspective > 0.0);
            #if defined(_CLOUDSKY_ANVIL)
                if (clouds.transmittance < 0.9999)
                {
                    float3 center = originWS + direction * clouds.meanDistance;
                    float3 uv = CSAnvilVolumeUV(center);
                    float edge = max(abs(uv.x - 0.5), abs(uv.z - 0.5));
                    float stormWeight = smoothstep(0.14, 0.51, uv.y) * (1.0 - smoothstep(0.41, 0.5, edge));
                    float cloudLight = dot(cloudRadiance, float3(0.2126, 0.7152, 0.0722))
                        / max(1.0 - clouds.transmittance, 0.001);
                    float peak = max(cloudLight - 0.16, 0.0);
                    float rolloff = peak / (1.0 + peak * 18.0);
                    float backlight = smoothstep(0.63, 0.85, dot(direction, sunDirection));
                    cloudRadiance *= 1.0 - stormWeight * backlight * (peak - rolloff) / max(cloudLight, 0.001);
                }
            #endif
                [loop]
                for (int airSource = 0; airSource < airSourceCount; ++airSource)
                {
                    bool highSource = airSource >= 2;
                    bool moonSource = (airSource & 1) != 0;
                    if ((highSource ? !highAirEnabled : !lowAirEnabled)
                        || (moonSource && !any(moonColor > 0.0)))
                        continue;

                    float sourceDistance = highSource ? highDistance : clouds.meanDistance;
                    float3 sourceDirection = moonSource ? moonDirection : sunDirection;
                    float3 sourceColor = moonSource ? moonColor : sunColor;
                    float sourceOpacity = highSource ? 1.0 - high.a : 1.0 - clouds.transmittance;
                    float3 airTransmittance;
                    float3 airRadiance;
                    CloudSkyEvaluateAerialPerspective(originWS, direction, sourceDirection,
                        _AtmosphereAltitude, sourceDistance, _AerialPerspective,
                        airTransmittance, airRadiance);
                    float3 scatteredLight = sourceOpacity * airRadiance * sourceColor;
                    if (highSource)
                        high.rgb = moonSource ? high.rgb + scatteredLight
                            : airTransmittance * high.rgb + scatteredLight;
                    else
                        cloudRadiance = moonSource ? cloudRadiance + scatteredLight
                            : airTransmittance * cloudRadiance + scatteredLight;
                }

            #if defined(_CLOUDSKY_UDS_NATIVE)
                float backdropTransGain = NnkGetBackdropTranslucency();
            #else
                float backdropTransGain = 0.55;
            #endif
                float rimOnlyGate = smoothstep(0.015, 0.16, clouds.transmittance);
                float backdropBleed = max(clouds.transportTransmittance - clouds.transmittance, 0.0) * rimOnlyGate * backdropTransGain;
                if (backdropBleed > 0.0001)
                {
                    float3 skyApprox = (_SkyViewLUT_TexelSize.z > 4.0)
                        ? (CloudSkySampleSky(direction, sunDirection) * sunColor)
                        : lerp(i.ambientBottom, i.ambientTop, saturate(direction.y * 1.4 + 0.2));
                    float highRimPass = smoothstep(0.16, 0.72, clouds.transmittance);
                    float3 diffuseBehind = high.rgb * highRimPass + lerp(1.0, high.a, highRimPass) * skyApprox;
                    float behindLuma = dot(diffuseBehind, float3(0.2126, 0.7152, 0.0722));
                    cloudRadiance += backdropBleed * (diffuseBehind / (1.0 + max(behindLuma - 0.90, 0.0) * 0.45));
                }

                float3 linearCloud = (_ReferenceBackgroundEnabled <= 0.5 && CSCloudAltitude(originWS) >= CSHighCloudBase())
                    ? (high.rgb + high.a * cloudRadiance)
                    : (cloudRadiance + clouds.transmittance * high.rgb);

                float3 additiveBoltRGB = 0.0;
                [branch] if (hasStage4Atmos)
                {
                #if defined(_CLOUDSKY_UDS_NATIVE)
                    float stCbCov = _NnkCbGeo.x;
                    float2 stCbOff = _NnkCbOffset.xy;
                    float stCbH = _NnkCbGeo.z;
                #else
                    float stCbCov = 0.0;
                    float2 stCbOff = float2(0.0, 0.0);
                    float stCbH = 0.0;
                #endif
                    float stTime = _CloudTime >= 0.0 ? _CloudTime : _Time.y;
                    float4 virgaBolt = CSWeatherEvaluateDistantVirgaAndBolts(
                        originWS, direction, sunDirection, sunColor, i.ambientTop, i.ambientSunHorizon, moonColor,
                        _CloudBase, _CloudThickness, stCbCov, stCbOff, stCbH,
                        clouds.transmittance, clouds.meanDistance, rayFootprint, sceneDist, stTime);
                    additiveBoltRGB = virgaBolt.rgb;
                    linearCloud = linearCloud * virgaBolt.a;
                    totalTrans = saturate(totalTrans * virgaBolt.a);
                    if (totalTrans >= 0.9999 && dot(additiveBoltRGB, float3(1.0, 1.0, 1.0)) <= 1e-5)
                        return float4(0.0, 0.0, 0.0, 1.0);
                }

                float opacity = max(1.0 - totalTrans, 1e-4);
                float nightActive = (_MoonEnabled > 0.5 || _StarsEnabled > 0.5 || _GalaxyEnabled > 0.5 || _NightAtmosphere > 0.5 || _AuroraEnabled > 0.5) ? 1.0 : 0.0;
                linearCloud = opacity * CSApplyTwilightBlueClarity(linearCloud / opacity, sunDirection.y, _TwilightBlueClarity);
                float effExposure = _Exposure * CSTwilightExposureMultiplier(sunDirection.y, _TwilightAutoExposure, nightActive);
                float3 outRGB = max(linearCloud * effExposure, 0.0);
                float3 boltOut = max(additiveBoltRGB * effExposure, 0.0);
            #if defined(_CLOUDSKY_TONEMAP)
                // Premultiplied-alpha-consistent ACES tonemapping matches CloudSky skybox seamlessly at horizon intersections.
                outRGB = (totalTrans < 0.9999 ? opacity * CSToneMap(outRGB / opacity) : 0.0) + CSToneMap(boltOut);
            #else
                outRGB += boltOut;
            #endif
            #if defined(UNITY_COLORSPACE_GAMMA)
                outRGB = LinearToGammaSpace(outRGB);
                totalTrans = LinearToGammaSpaceExact(totalTrans);
            #endif
                return float4(outRGB, totalTrans);
            }
            ENDCG
        }

        // Clipped ShadowCaster guarantees Unity BIRP populates _CameraDepthTexture automatically in VRChat
        // with zero runtime C# scripts, while rasterizing 0 shadow fragments (casts 0 real shadows).
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdataShadow
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2fShadow
            {
                float4 pos : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2fShadow vertShadow(appdataShadow v)
            {
                v2fShadow o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2fShadow, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = float4(2.0, 2.0, 2.0, 1.0);
                return o;
            }

            float4 fragShadow(v2fShadow i) : SV_Target
            {
                return 0.0;
            }
            ENDCG
        }
    }
    Fallback Off
}
