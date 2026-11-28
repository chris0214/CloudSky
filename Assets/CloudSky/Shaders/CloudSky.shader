Shader "CloudSky/BIRP/Physical Sky and Volumetric Clouds"
{
    Properties
    {
        [HideInInspector] _ResearchHaloAtlas ("Ice Halo Study Atlas", 2DArray) = "" {}
        [HideInInspector] _ResearchHaloUv ("Ice Halo Study Projection", Vector) = (0,0,0,0)
        [HideInInspector] _ResearchHaloGain ("Ice Halo Study Base Gains", Vector) = (0,0,0,0)
        [HideInInspector] _ResearchHaloRareGain ("Ice Halo Study Rare Gains", Vector) = (0,0,0,0)
        [HideInInspector] _ResearchHaloDiffuseGain ("Ice Halo Study Anthelic Gains", Vector) = (0,0,0,0)
        [HideInInspector] _IceHaloRingRotation ("Ice Halo Ring Rotation", Vector) = (1,0,0,0)
        [HideInInspector] _IceHaloSettings0 ("Ice Halo Settings 0", Vector) = (0.55,0.55,0.55,0.55)
        [HideInInspector] _IceHaloSettings1 ("Ice Halo Settings 1", Vector) = (0.55,0.55,0.55,0.55)
        [HideInInspector] _IceHaloSettings2 ("Ice Halo Settings 2", Vector) = (0.55,0.55,0.55,0)
        [HideInInspector] _CloudSkyShaftHaze ("Live Low Altitude Haze", Float) = 0
        [HideInInspector] _AnvilScatter ("Anvil Field", Vector) = (48000,0,17,0)
        [HideInInspector] _Rainbow ("Rainbow and Secondary Bow", Vector) = (0.55,0.24,1,0)
        [HideInInspector] _RainbowPose ("Rainbow Pose", Vector) = (0,0,0,360)
        [HideInInspector] _SecondaryBowPose ("Secondary Bow Pose", Vector) = (0,0,0,360)
        [HideInInspector] _Meteor ("Meteor Shower", Vector) = (0.6,1,0,0)
        [HideInInspector] _MeteorRadiant ("Meteor Radiant Coordinates", Vector) = (45,45,0,0)
        [HideInInspector] _LensFlare ("Scene Camera Lens Flare", Vector) = (0.45,1,0,0)
        [HideInInspector] _LensFlareLook ("Lens Flare Layers", Vector) = (0.85,0.75,0.4,0.45)
        [HideInInspector] _LensFlareDetail ("Lens Flare Detail", Vector) = (0.55,0.35,1,0)
        [Header(Atmosphere)]
        [NoScaleOffset] _SkyViewLUT ("Baked Sky View", 2D) = "black" {}
        [NoScaleOffset] _AtmosphereTransmittanceLUT ("Atmosphere Transmittance", 2D) = "white" {}
        [NoScaleOffset] _AtmosphereMultipleScatteringLUT ("Atmosphere Multiple Scattering", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _SpectralTransmittanceLUT ("Spectral Transmittance", 2D) = "white" {}
        [HideInInspector] [NoScaleOffset] _SpectralMultiScatteringLUT ("Spectral Multi Scattering", 2D) = "black" {}
        [Enum(LegacyRGB,0,SpectralMultipleScattering,1)] _AtmosphereModel ("Atmosphere Model", Float) = 0
        _AirDensity ("Air Density", Range(0, 10)) = 1
        _AerosolDensity ("Aerosol Density", Range(0, 10)) = 1
        _OzoneDensity ("Ozone Density", Range(0, 10)) = 1
        [HideInInspector] _AtmosphereParams ("Atmosphere ScaleHeight SSA SolarOptics SceneAP", Vector) = (0.80, 0.972, 1.0, 0.0)
        _SunDirection ("Direction to Sun", Vector) = (0.45, 0.65, 0.61, 0)
        [HDR] _SunColor ("Sun Color", Color) = (1, 0.98, 0.94, 1)
        _SunIntensity ("Solar Intensity", Range(0, 60)) = 14
        _SunAngularRadius ("Sun Angular Radius", Range(0.1, 2)) = 0.27
        _AtmosphereAltitude ("Atmosphere Observer Altitude (m)", Float) = 200
        _GroundColor ("Ground Albedo", Color) = (0.12, 0.14, 0.16, 1)
        [HideInInspector] _BakedSunElevation ("Baked Sun Elevation", Float) = 0
        [HideInInspector] _BakedAtmosphereAltitude ("Baked Observer Altitude", Float) = 0
        [HideInInspector] _BakedAtmosphereModel ("Baked Atmosphere Model", Float) = 0
        [HideInInspector] _BakedAtmosphereRevision ("Baked Atmosphere Revision", Float) = 0
        [HideInInspector] _BakedAtmosphereDensities ("Baked Atmosphere Densities", Vector) = (1, 1, 1, 0)
        [HideInInspector] _BakedAtmosphereOptics ("Baked Atmosphere Optics", Vector) = (0.80, 0.972, 1.0, 0.0)
        [HideInInspector] _BakedGroundColor ("Baked Ground Albedo", Color) = (0, 0, 0, 1)
        _Exposure ("Exposure", Range(0.1, 4)) = 0.75
        _TwilightAutoExposure ("Twilight Auto Exposure", Range(0, 1)) = 0.80
        _TwilightBlueClarity ("Twilight Blue Clarity", Range(0, 1)) = 0.55
        [Toggle(_CLOUDSKY_TONEMAP)] _ToneMap ("Apply Sky Tone Mapping", Float) = 1
        [Toggle(_CLOUDSKY_DYNAMIC_SKY)] _DynamicAtmosphere ("Evaluate Atmosphere Each Pixel", Float) = 0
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

        [Header(Stars and Milky Way)]
        [ToggleUI] _StarsEnabled ("Procedural Stars", Float) = 0
        _StarIntensity ("Star Radiance Gain", Range(0, 4)) = 1
        _StarDensity ("Star Density", Range(0, 2)) = 1
        _StarSize ("Star Angular Width (degrees)", Range(0.008, 0.08)) = 0.025
        _StarScintillation ("Star Air-Mass Scintillation", Range(0, 0.6)) = 0.15
        _StarSeed ("Star Seed", Float) = 731
        _StarRotation ("Celestial Rotation XYZ (degrees)", Vector) = (0, 0, 0, 0)
        [ToggleUI] _StarsAutomaticVisibility ("Artistic Sky Brightness Fade", Float) = 1
        [ToggleUI] _GalaxyEnabled ("Milky Way Enabled", Float) = 0
        _GalaxyIntensity ("Milky Way Radiance Gain", Range(0, 4)) = 1
        [HideInInspector] _GalaxyWidth ("Milky Way Width (degrees)", Range(3, 25)) = 9
        [HideInInspector] _GalaxyDust ("Milky Way Dust Absorption", Range(0, 3)) = 1
        [HideInInspector] _GalaxyDetail ("Milky Way Fine Structure", Range(0, 1)) = 0.7
        [ToggleUI] _StarSource ("Real HYG Stars", Float) = 0
        [NoScaleOffset] _RealStarData ("HYG Star Data", 2D) = "black" {}
        _StarLimitMagnitude ("Faintest Visible Magnitude", Range(0, 7.5)) = 6.5
        [Enum(ESO_Galactic,1,NASA_SVS2020_CleanHDR,2)] _GalaxySource ("Milky Way Panorama Source", Float) = 2
        [NoScaleOffset] _ObservedGalaxyTex ("Diffuse Milky Way Panorama", 2D) = "black" {}
        _GalaxySaturation ("Milky Way Saturation", Range(0, 2)) = 0.8
        _GalaxyContrast ("Milky Way Contrast", Range(0.5, 2)) = 1
        _GalaxyFineDetail ("Observed Galaxy Procedural Detail", Range(0, 1)) = 0
        [Header(Night Atmosphere)]
        [ToggleUI] _NightAtmosphere ("Atmospheric Night Integration", Float) = 0
        _NightAdaptation ("Night Contrast Adaptation", Range(0, 3)) = 1
        _AirglowIntensity ("Airglow Radiance", Range(0, 0.02)) = 0.0025
        [HDR] _AirglowColor ("Airglow Color", Color) = (0.32, 0.55, 0.50, 1)
        [Header(Aurora)]
        [ToggleUI] _AuroraEnabled ("Aurora Enabled", Float) = 0
        [ToggleUI] _AuroraContinuous ("Continuous Aurora Field", Float) = 1
        [ToggleUI] _AuroraCoherent ("Coherent Aurora Arcs", Float) = 1
        _AuroraDensity ("Aurora Density", Range(0, 10)) = 4
        _AuroraRayLength ("Aurora Vertical Ray Length", Range(0, 1)) = 0.7
        _AuroraGlow ("Aurora Surrounding Emission", Range(0, 1)) = 0.3
        _AuroraFlow ("Aurora Internal Flow", Range(0, 2)) = 1
        _AuroraCompanions ("Aurora Companion Strength", Range(0, 1)) = 0.5
        _AuroraSoftness ("Aurora Filament Softness", Range(0, 1)) = 0
        _AuroraCompanionPersistence ("Aurora Companion Brightness Retention", Range(0, 1)) = 0.5
        _AuroraSkyLayers ("Aurora Sky Companion Count", Range(0, 12)) = 0
        _AuroraSkyStrength ("Aurora Sky Companion Strength", Range(0, 1)) = 0.6
        _AuroraSkySpread ("Aurora Sky Companion Spread", Range(0, 1)) = 0.8
        _AuroraSkyRipple ("Aurora Sky Companion Ripples", Range(0, 1)) = 0.4
        _AuroraCoverage ("Aurora Field Coverage", Range(0, 1)) = 0.8
        _AuroraExtent ("Aurora Field Radius (m)", Float) = 700000
        _AuroraLayers ("Aurora Overlapping Layers", Range(1, 8)) = 1
        _AuroraColorLayers ("Aurora Height Color Separation", Range(0, 1)) = 0
        [HDR] _AuroraMiddleColor ("Aurora Middle Color", Color) = (0.08, 0.8, 0.72, 1)
        _AuroraIntensity ("Aurora Radiance", Range(0, 5)) = 0.4
        _AuroraHeading ("Aurora Heading", Range(0, 360)) = 0
        _AuroraDistance ("Aurora Curtain Distance (m)", Float) = 120000
        _AuroraBase ("Aurora Base Altitude (m)", Float) = 100000
        _AuroraHeight ("Aurora Vertical Extent (m)", Float) = 140000
        _AuroraWidth ("Aurora Curtain Width (m)", Float) = 3000
        _AuroraScale ("Aurora Fold Scale (m)", Float) = 150000
        _AuroraCurl ("Aurora Fold Amount", Range(0, 1)) = 0.7
        _AuroraDetail ("Aurora Filament Amount", Range(0, 1)) = 0.7
        _AuroraSpeed ("Aurora Motion Speed", Range(0, 2)) = 0.3
        [ToggleUI] _AuroraArtControls ("Aurora Independent Art Controls", Float) = 0
        _AuroraMotionOrigin ("Aurora Motion Origin", Float) = 0
        _AuroraMotionPhase ("Aurora Motion Phase", Vector) = (0, 0, 0, 0)
        _AuroraMotionRates ("Aurora Motion Rates", Vector) = (1, 1, 1, 1)
        _AuroraMotionShape ("Aurora Sway And Fold Amount", Vector) = (1, 1, 0, 0)
        _AuroraBreath ("Aurora Breath Strength Period Floor", Vector) = (0, 10, 0.35, 0)
        _AuroraEmission ("Aurora Rim Body Tail Intensity Length", Vector) = (1, 1, 1, 1)
        _AuroraEmissionShape ("Aurora Rim Height Width Body Height Width", Vector) = (0.09, 1, 0.27, 1)
        _AuroraCurtainShape ("Aurora Main Companion Width Softness", Vector) = (1, 1, 0, 0)
        _AuroraOrientation ("Aurora Heading Spread And Tilt Variation", Vector) = (0, 0, 0, 0)
        _AuroraFade ("Aurora Random Fade Strength Period Length Floor", Vector) = (0, 18, 300000, 0.12)
        [Toggle] _AuroraUseGradient ("Aurora Editable Height Gradient", Float) = 0
        [NoScaleOffset] _AuroraRampTex ("Aurora Height Gradient", 2D) = "white" {}
        _AuroraGradientRange ("Aurora Gradient Height Range", Vector) = (0.04, 0.72, 0, 0)
        _AuroraBody ("Aurora Soft Volume Body", Range(0, 1)) = 0
        _AuroraHeightWarp ("Aurora Height Bending", Range(0, 1)) = 0
        _AuroraLayerSpread ("Aurora Layer Depth Spread", Range(0, 1)) = 0
        _AuroraSeed ("Aurora Seed", Float) = 27
        _AuroraSamples ("Aurora Samples", Range(24, 192)) = 96
        _AuroraCurtains ("Aurora Curtain Count", Range(1, 4)) = 2
        _AuroraSpacing ("Aurora Curtain Spacing (m)", Float) = 45000
        _AuroraBreakup ("Aurora Activity Variation", Range(0, 1)) = 0.75
        [HDR] _AuroraLowerColor ("Aurora Lower Color", Color) = (0.12, 1, 0.4, 1)
        [HDR] _AuroraUpperColor ("Aurora Upper Color", Color) = (0.75, 0.14, 0.28, 1)
        [HideInInspector] _WorldToEquatorial0 ("Equatorial X", Vector) = (0, 0, 1, 0)
        [HideInInspector] _WorldToEquatorial1 ("Equatorial Y", Vector) = (1, 0, 0, 0)
        [HideInInspector] _WorldToEquatorial2 ("Equatorial Z", Vector) = (0, 1, 0, 0)
        [HideInInspector] _CelestialMode ("Celestial Control Mode", Float) = 0
        [HideInInspector] _CelestialDate ("Civil Date and Hour", Vector) = (2026, 7, 15, 22)
        [HideInInspector] _CelestialObserver ("Latitude Longitude UTC North", Vector) = (35, 135, 9, 0)
        [HideInInspector] _CelestialExposure ("Celestial Exposure", Vector) = (0.75, 2.2, 0, 0)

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
        [HideInInspector] _CloudType ("Stored Legacy Cloud Type", Range(0, 1)) = 0.82
        [Enum(CloudSky.Editor.CloudSkyCloudShape)] _CloudShape ("Cloud Shape Model", Float) = 12
        [HideInInspector] _CloudShapeMask ("Enabled Low Cloud Shapes", Float) = -1
        [HideInInspector][NoScaleOffset] _AnvilSigma ("Anvil Extinction Volume", 3D) = "black" {}
        [HideInInspector] _AnvilVolumeMin ("Anvil Volume Origin", Vector) = (0,0,0,0)
        [HideInInspector] _AnvilVolumeSize ("Anvil Volume Size", Vector) = (1,1,1,0)
        [HideInInspector] _AnvilDensity ("Anvil Density", Float) = 0
        [HideInInspector] _AnvilUdsEnabled ("Anvil Plus UDS", Float) = 0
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
        [HideInInspector] _DiffuseField ("Internal Diffusion", Float) = 1
        [HideInInspector] _DiffuseIntensity ("Internal Diffusion Strength", Range(0, 3)) = 0.6
        [HideInInspector] _DiffusionModel ("Diffusion Model", Float) = 1
        [HideInInspector] _QualityScattering ("Quality Scattering", Float) = 0
        [HideInInspector] _CloudCoreDetail ("Cloud Core Detail", Range(0, 1)) = 0
        [HideInInspector] _SpatialPreviewBudget ("Spatial Preview Budget", Float) = 4
        [HideInInspector] _DiffusionReferenceLength ("Diffusion Reference Length (m)", Range(1, 500)) = 100
        [HideInInspector] _DiffusionHigherOrders ("Retained Directional Higher Orders", Range(0, 1)) = 0.25
        _AmbientIntensity ("Cloud Ambient Light", Range(0, 4)) = 0.75
        _SunCloudIntensity ("Sun Cloud Illumination", Range(0, 8)) = 1.25
        _MoonCloudIntensity ("Moon Cloud Illumination", Range(0, 12)) = 3
        _StarCloudIntensity ("Star and Galaxy Cloud Illumination", Range(0, 8)) = 1.35
        _NightCloudAmbient ("Night Cloud Upper Ambient", Range(0, 0.1)) = 0.012
        [HDR] _NightCloudTopColor ("Night Cloud Upper Color", Color) = (0.32, 0.42, 0.65, 1)
        _CloudLightPollution ("Night Cloud Lower Ambient", Range(0, 0.1)) = 0
        [HDR] _NightCloudBottomColor ("Night Cloud Lower Color", Color) = (1, 0.65, 0.38, 1)
        _AuroraCloudIntensity ("Aurora Cloud Illumination", Range(0, 8)) = 1
        _AirglowCloudIntensity ("Airglow Cloud Illumination", Range(0, 8)) = 1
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
        _CloudLightShafts ("Cloud Shadows in Air", Range(0, 1)) = 0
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
        [IntRange] _DebugView ("Debug View", Range(0, 7)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ _CLOUDSKY_TONEMAP
            #pragma shader_feature_local _ _CLOUDSKY_HIGH
            #pragma shader_feature_local _ _CLOUDSKY_SC_COMPOSITION
            #pragma shader_feature_local _ _CLOUDSKY_DYNAMIC_SKY
            #pragma shader_feature_local _ _CLOUDSKY_STAR_BACKGROUND
            #pragma shader_feature_local _ _CLOUDSKY_NIGHT_EFFECTS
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
        #if defined(_CLOUDSKY_UDS_NATIVE) || defined(_CLOUDSKY_ANVIL)
            #include "Includes/CloudSkyCloudLightShafts.cginc"
            #define CS_NEAR_CLOUD_TRANSMISSION(position, sun) (1.0 - CSCloudShaftSunOcclusion(position, sun, CSCloudTime(), 16))
            #include "Includes/CloudSkyNearShafts.cginc"
        #endif
            #include "Includes/CloudSkyCelestial.cginc"
            #include "Includes/CloudSkyResearchHalos.cginc"
            #include "Includes/CloudSkyWeatherOptics.cginc"
        #if defined(_CLOUDSKY_STAR_BACKGROUND)
            #include "Includes/CloudSkyStars.cginc"
        #endif
        #if defined(_CLOUDSKY_NIGHT_EFFECTS)
            #include "Includes/CloudSkyNight.cginc"
        #endif

            float4 _SunDirection;
            float4 _SunColor;
            float _SunIntensity;
            float _SunAngularRadius;
            float _Exposure;
            float _SkySteps;
            float _DebugView;
            float4 _LunarOptics;
        #if defined(_CLOUDSKY_STAR_BACKGROUND)
            float _StarsAutomaticVisibility;
        #endif

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 direction : TEXCOORD0;
                nointerpolation float3 ambientTop : TEXCOORD1;
                nointerpolation float3 ambientBottom : TEXCOORD2;
                nointerpolation float3 moonAmbientTop : TEXCOORD3;
                nointerpolation float3 moonAmbientBottom : TEXCOORD4;
                nointerpolation float3 ambientSunHorizon : TEXCOORD5;
                nointerpolation float3 moonAmbientSunHorizon : TEXCOORD6;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.direction = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);

                // Precompute view-direction-independent 3-direction sky ambient (Zenith + Solar Horizon + Antisolar Horizon)
                // once per skybox vertex instead of per pixel.
                float3 sunDirection = normalize(_SunDirection.xyz + float3(0.0, 1e-6, 0.0));
                float heightKm = max((_AtmosphereAltitude + _WorldSpaceCameraPos.y) * 0.001, 0.003);
                float3 sunEnergy = _SunColor.rgb * _SunIntensity;
                float3 sunHorizon;
                float3 antiSunHorizon;
                CSGetHorizonSampleDirections(sunDirection, sunHorizon, antiSunHorizon);
            #if defined(_CLOUDSKY_DYNAMIC_SKY)
                int ambSteps = (int)max(_SkySteps * 0.5, 4.0);
                o.ambientTop = CloudSkyEvaluateAtmosphere(float3(0.0, 1.0, 0.0), sunDirection,
                                   heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
                o.ambientSunHorizon = CloudSkyEvaluateAtmosphere(sunHorizon, sunDirection,
                                          heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
                o.ambientBottom = CloudSkyEvaluateAtmosphere(antiSunHorizon, sunDirection,
                                      heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
            #else
                o.ambientTop = CloudSkySampleSky(float3(0.0, 1.0, 0.0), sunDirection) * sunEnergy;
                o.ambientSunHorizon = CloudSkySampleSky(sunHorizon, sunDirection) * sunEnergy;
                o.ambientBottom = CloudSkySampleSky(antiSunHorizon, sunDirection) * sunEnergy;
            #endif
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
                // High-frequency blue-noise-like screen-space dithering (Jimenez 2014).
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
                float3 direction = normalize(i.direction);
                float3 sunDirection = normalize(_SunDirection.xyz + float3(0.0, 1e-6, 0.0));
                float3 originWS = _WorldSpaceCameraPos;
                float heightKm = max((_AtmosphereAltitude + originWS.y) * 0.001, 0.003);
                float3 sunColor = _SunColor.rgb * _SunIntensity;

            #if defined(USING_STEREO_MATRICES)
                float2 stereoAngCoord = floor(float2(atan2(direction.x, direction.z), asin(clamp(direction.y, -1.0, 1.0))) * 1024.0);
                float pixelJitter = CSInterleavedGradientNoise(stereoAngCoord);
            #else
                float pixelJitter = CSInterleavedGradientNoise(i.vertex.xy);
            #endif
            #if defined(_CLOUDSKY_DYNAMIC_SKY)
                float3 sky = CloudSkyEvaluateAtmosphereJittered(direction, sunDirection, heightKm,
                                                       (int)_SkySteps, _GroundColor.rgb, pixelJitter);
            #else
                float3 sky = CloudSkySampleSky(direction, sunDirection);
            #endif
                sky *= sunColor;
                float3 ambientTop = i.ambientTop;
                float3 ambientBottom = i.ambientBottom;

                float rayFootprint = max(length(ddx(direction)), length(ddy(direction)));
                float sunCosine = dot(direction, sunDirection);
                float3 celestialDisks = CSEvaluatePhysicalSolarDisk(direction, sunDirection, sunColor,
                                                                    _SunAngularRadius, heightKm, rayFootprint);

                float3 moonDirection = float3(0.0, 1.0, 0.0);
                float3 moonColor = 0.0;
                float3 moonAmbientTop = i.moonAmbientTop;
                float3 moonAmbientBottom = i.moonAmbientBottom;
                if (_MoonEnabled > 0.5)
                {
                    moonDirection = normalize(_MoonDirection.xyz + float3(0.0, 1e-6, 0.0));
                    float moonNightGate = 1.0 - smoothstep(-0.105, -0.010, sunDirection.y);
                    moonColor = _MoonColor.rgb * max(_MoonIntensity, 0.0) * max(_MoonPhaseBrightness, 0.0) * moonNightGate;
                    if (any(moonColor > 0.0))
                    {
                        int moonSamples = (int)max(_SkySteps, 4.0);
                        sky += CSMoonSky(direction, moonDirection, heightKm, moonSamples,
                                         _GroundColor.rgb) * moonColor;
                    }
                    celestialDisks += CSMoonDisk(direction, moonDirection, heightKm);
                }

                float3 haloSolarScale = max(sunColor, 0.0) * (0.28 * smoothstep(-0.02, 0.05, sunDirection.y));
                sky += CSResearchHaloRadiance(direction, sunDirection) * haloSolarScale;
                sky += CSRainbowOptics(direction, sunDirection, sunColor, heightKm, rayFootprint);
                CSCloudResult clouds = CSCloudTraceWithHorizon(originWS, direction, sunDirection, sunColor,
                                                     ambientTop, i.ambientSunHorizon, ambientBottom, rayFootprint,
                                                     pixelJitter, moonDirection, moonColor,
                                                     moonAmbientTop, i.moonAmbientSunHorizon, moonAmbientBottom);
                float4 high = CSHighCloudSceneWithHorizon(originWS, direction, sunDirection, sunColor, ambientTop, i.ambientSunHorizon,
                                         moonDirection, moonColor, moonAmbientTop, sky, 1e20, pixelJitter);
                // Capture pure diffuse atmosphere sky before pinpoint stars/galaxy so Delta-Eddington forward-peak
                // cloud rim transmission passes true local twilight/blue-sky/afterglow color without bleeding pinpoint stars!
                float3 skyDiffuseBackdrop = sky;
                bool bgVisible = (clouds.transmittance * high.a) > 0.002;
                float animOrMeteorTime = _CloudTime >= 0.0 ? _CloudTime : _Time.y;
            #if defined(_CLOUDSKY_NIGHT_EFFECTS)
                float3 airglow = CSNightAirglow(heightKm, direction);
                sky += airglow;
                skyDiffuseBackdrop += airglow;
                float nightBackground = max(dot(sky, float3(0.2126, 0.7152, 0.0722)), 0.0);
                float3 aurora = 0.0;
                [branch] if (bgVisible)
                {
                    float auroraVisibility = rcp(1.0 + 500.0 * nightBackground);
                    aurora = CSNightAurora(heightKm, direction, rayFootprint, animOrMeteorTime)
                        * auroraVisibility;
                    nightBackground += dot(aurora, float3(0.2126, 0.7152, 0.0722));
                }
            #endif
                [branch] if (bgVisible)
                {
                    float sharedMoonOcc = _MoonEnabled > 0.5
                        ? CSMoonOcclusion(direction, moonDirection, rayFootprint) : 0.0;
                #if defined(_CLOUDSKY_STAR_BACKGROUND)
                    if (_StarsEnabled > 0.5 || _GalaxyEnabled > 0.5)
                    {
                        float stellarBackground = 0.0;
                    #if defined(_CLOUDSKY_NIGHT_EFFECTS)
                        if (_NightAtmosphere > 0.5 && _StarsAutomaticVisibility > 0.5)
                            stellarBackground = nightBackground * _NightAdaptation;
                    #endif
                        float3 stars = CSStarsRadiance(direction, rayFootprint, stellarBackground);
                        float3 galaxy = CSGalaxyRadiance(direction, rayFootprint);
                        float starVis = 1.0;
                        float galVis = 1.0;
                        if (_StarsAutomaticVisibility > 0.5)
                        {
                            // Bright 1st-2nd mag stars emerge in deep Blue Hour (<-2.8 deg), while diffuse Milky Way
                            // requires darker nautical/astronomical twilight (<-6.5 deg -> -11.2 deg) and dark sky floor!
                            float skyBrightness = max(dot(sky, float3(0.2126, 0.7152, 0.0722)), 0.0);
                            float starLumVis = rcp(1.0 + 1050.0 * skyBrightness);
                            starLumVis *= starLumVis;
                            float starTwilightGate = 1.0 - smoothstep(-0.095, -0.048, sunDirection.y);
                            starVis = starLumVis * starTwilightGate;

                            float galLumVis = rcp(1.0 + 6500.0 * skyBrightness);
                            galLumVis *= galLumVis;
                            float galTwilightGate = 1.0 - smoothstep(-0.195, -0.112, sunDirection.y);
                            galVis = galLumVis * galTwilightGate;
                        }
                    #if defined(_CLOUDSKY_NIGHT_EFFECTS)
                        if (_NightAtmosphere > 0.5)
                        {
                            float galaxyNightAdapt = rcp(1.0 + 2500.0 * stellarBackground);
                            sky += (stars * starVis + galaxy * (galVis * galaxyNightAdapt))
                                * CSNightFullTransmission(heightKm, direction.y) * (1.0 - sharedMoonOcc);
                        }
                        else
                    #endif
                        {
                            sky += (stars * starVis + galaxy * galVis) * CloudSkySunTransmittance(heightKm, direction.y)
                                  * (1.0 - sharedMoonOcc);
                        }
                    }
                #endif
                #if defined(_CLOUDSKY_NIGHT_EFFECTS)
                    sky += aurora;
                #endif
                    sky += CSMeteorShowerOptics(direction, sunDirection, heightKm, rayFootprint, animOrMeteorTime)
                        * CloudSkySunTransmittance(heightKm, direction.y) * (1.0 - sharedMoonOcc);
                }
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
                        highBase + max(_HighCloudThickness, 1.0), 1e20, highStart, highEnd))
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
                // Share the atmosphere integration without expanding it for each layer and light (fast fxc [loop] path).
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
                float diskTransLow = saturate((clouds.transmittance - 0.002) / 0.998);
                diskTransLow = diskTransLow * diskTransLow * sqrt(diskTransLow);
                float highTau = -log(max(saturate(high.a), 1e-4));
                float diskTransHigh = exp(-highTau * 2.8);
                float3 behindLowClouds = high.rgb + high.a * sky;
                float highRimPass = smoothstep(0.16, 0.72, clouds.transmittance);
                float3 diffuseBehindLowClouds = (_ReferenceBackgroundEnabled <= 0.5 && CSCloudAltitude(originWS) >= CSHighCloudBase())
                    ? skyDiffuseBackdrop
                    : (high.rgb * highRimPass + lerp(1.0, high.a, highRimPass) * skyDiffuseBackdrop);
                float behindLuma = dot(diffuseBehindLowClouds, float3(0.2126, 0.7152, 0.0722));
                float3 compressedBehind = diffuseBehindLowClouds / (1.0 + max(behindLuma - 0.90, 0.0) * 0.45);
            #if defined(_CLOUDSKY_UDS_NATIVE)
                float backdropTransGain = NnkGetBackdropTranslucency();
            #else
                float backdropTransGain = 0.55;
            #endif
                float rimOnlyGate = smoothstep(0.015, 0.16, clouds.transmittance);
                float backdropBleed = max(clouds.transportTransmittance - clouds.transmittance, 0.0) * rimOnlyGate * backdropTransGain;
                cloudRadiance += backdropBleed * compressedBehind;
                float3 color;
                if (_ReferenceBackgroundEnabled <= 0.5 && CSCloudAltitude(originWS) >= CSHighCloudBase())
                    color = high.rgb + high.a * (cloudRadiance + clouds.transmittance * sky);
                else
                    color = cloudRadiance + clouds.transmittance * behindLowClouds;
                color += celestialDisks * (diskTransLow * diskTransHigh);
                // Physical "Watery Sun" frosted-glass multiple forward-scattering corona through translucent high clouds
                if (highTau > 0.01 && diskTransLow > 0.005)
                {
                    float sunAngleSq = max(2.0 - 2.0 * sunCosine, 0.0);
                    float sigIn = lerp(0.009, 0.022, saturate(highTau * 0.45));
                    float sigOut = lerp(0.034, 0.082, saturate(highTau * 0.45));
                    float waterySun = (exp(-0.5 * sunAngleSq / (sigIn * sigIn)) * 1.45
                                     + exp(-0.5 * sunAngleSq / (sigOut * sigOut)) * 0.20)
                                    * (1.0 - diskTransHigh) * exp(-highTau * 0.48) * diskTransLow
                                    * smoothstep(-0.015, 0.015, direction.y);
                    color += sunColor * CloudSkySunTransmittance(heightKm, sunDirection.y) * waterySun;
                }

                // Nighttime Chromatic Diffraction Lunar Corona (月华) & 22° Hexagonal Ice-Crystal Lunar Halo (22° 冰晶月晕)
                // C-infinity continuous veilGate across highTau = 0 (ZERO black cookie-cutter cutouts at Cirrus edges!)
                [branch] if (_MoonEnabled > 0.5 && _LunarOptics.w > 0.5 && any(moonColor > 0.0) && diskTransLow > 0.01 && direction.y > -0.015)
                {
                    float moonCos = clamp(dot(direction, moonDirection), -1.0, 1.0);
                    float moonDeg = degrees(acos(moonCos));
                    float veilGate = (0.30 + 0.78 * smoothstep(0.0, 0.11, highTau)) * exp(-highTau * 0.52);
                    float horizMoonGate = smoothstep(-0.015, 0.035, direction.y);
                    float3 moonFlux = _MoonColor.rgb * max(_MoonDiskIntensity * 0.055, max(_MoonIntensity, 0.02) * 2.1)
                                    * max(_MoonPhaseBrightness, 0.15)
                                    * CloudSkySunTransmittance(heightKm, max(moonDirection.y, 0.02))
                                    * (1.0 - smoothstep(-0.12, -0.01, sunDirection.y));

                    float rScale = clamp(_LunarOptics.z, 0.5, 2.5);
                    float3 lunarAdd = 0.0;
                    if (_LunarOptics.x > 0.005 && moonDeg < 9.5 * rScale)
                    {
                        float uCor = moonDeg / (1.55 * rScale);
                        float3 innerAureole = float3(1.00, 0.95, 0.84) * exp(-0.5 * uCor * uCor) * 0.34;
                        float duR = (uCor - 1.85) / 0.54;
                        float duG = (uCor - 1.55) / 0.48;
                        float duB = (uCor - 1.28) / 0.44;
                        float rRing = exp(-0.5 * duR * duR);
                        float gRing = exp(-0.5 * duG * duG);
                        float bRing = exp(-0.5 * duB * duB);
                        float3 diffFringe = float3(rRing * 1.08, gRing * 0.94, bRing * 1.12) * 0.16;
                        lunarAdd += (innerAureole + diffFringe) * _LunarOptics.x;
                    }
                    if (_LunarOptics.y > 0.005 && moonDeg > 19.2 && moonDeg < 29.0)
                    {
                        float dH = moonDeg - 21.85;
                        float innerSharp = smoothstep(-0.85, 0.30, dH);
                        float outerTail  = exp(-max(dH, 0.0) * 0.62);
                        float ring22 = innerSharp * outerTail;
                        float3 haloTint = lerp(float3(1.06, 0.94, 0.85), float3(0.82, 0.91, 1.06), smoothstep(-0.2, 1.0, dH));
                        lunarAdd += haloTint * (ring22 * _LunarOptics.y * 0.17);
                    }
                    color += moonFlux * lunarAdd * (veilGate * diskTransLow * horizMoonGate);
                }

                // Foreground Sunshower & Post-Storm Automatic Double Rainbow (shimmers in front of receding storm clouds!)
                [branch] if (_RainbowAutoCoupling > 0.002)
                {
                    color += CSForegroundRainRainbowOptics(direction, sunDirection, sunColor, heightKm, rayFootprint, clouds.transmittance, animOrMeteorTime);
                }

                [branch] if (_StormLightning.x > 0.001 || _WeatherPrecip.z > 0.004 || (_WeatherPrecip.x + _WeatherPrecip.y) > 0.01)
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
                    float4 virgaBolt = CSWeatherEvaluateDistantVirgaAndBolts(
                        originWS, direction, sunDirection, sunColor, ambientTop, i.ambientSunHorizon, moonColor,
                        _CloudBase, _CloudThickness, stCbCov, stCbOff, stCbH,
                        clouds.transmittance, clouds.meanDistance, rayFootprint, 1e20, animOrMeteorTime);
                    color = color * virgaBolt.a + virgaBolt.rgb;
                }

            #if defined(_CLOUDSKY_UDS_NATIVE) || defined(_CLOUDSKY_ANVIL)
                [branch] if (_CloudLightShafts > 0.0 && _AtmosphereModel > 0.5 && any(sunColor > 0.0))
                    color = max(color - sunColor * CSCloudShaftRadianceLoss(originWS, direction,
                        sunDirection, clouds, highDistance, highAirEnabled ? high.a : 1.0), 0.0);
                [branch] if (_CloudSkyShaftHaze > 0.0 && _AtmosphereModel > 0.5 && any(sunColor > 0.0))
                {
                    float surface;
                    float3 haze = CSNearShafts(originWS, direction, sunDirection, CSNearShaftRangeKm,
                        float2(clouds.meanDistance, highDistance) * 0.001,
                        float2(clouds.transmittance, highAirEnabled ? high.a : 1.0), surface);
                    color = color * surface + haze * sunColor;
                }
            #endif
                if (_DebugView > 0.5 && _DebugView < 1.5)
                    return float4((1.0 - clouds.transmittance).xxx, 1.0);
                if (_DebugView >= 1.5 && _DebugView < 2.5)
                    return float4(clouds.iterations / max(_ViewSteps, 1.0),
                                  1.0 - clouds.transmittance, 0.0, 1.0);
                if (_DebugView >= 2.5 && _DebugView < 3.5)
                    return float4((1.0 - high.a).xxx, 1.0);
                if (_DebugView >= 3.5 && _DebugView < 4.5)
                {
                    float r = clouds.debugInfo.x;
                    float3 heat = lerp(float3(0.06, 0.10, 0.18), float3(0.15, 0.85, 1.0), saturate(r * 1.4));
                    heat = lerp(heat, float3(1.0, 0.90, 0.20), saturate((r - 0.45) * 2.0));
                    return float4(heat, 1.0);
                }
                if (_DebugView >= 4.5 && _DebugView < 5.5)
                {
                    float hAvg = clouds.debugInfo.y;
                    float3 hCol = lerp(float3(0.10, 0.30, 0.95), float3(0.20, 0.90, 0.40), saturate(hAvg * 2.0));
                    hCol = lerp(hCol, float3(1.0, 0.35, 0.10), saturate((hAvg - 0.5) * 2.0));
                    return float4(lerp(float3(0.05, 0.08, 0.14), hCol, 1.0 - clouds.transmittance), 1.0);
                }
                if (_DebugView >= 5.5 && _DebugView < 6.5)
                {
                    float dNorm = saturate(clouds.debugInfo.z / 3.0);
                    float3 dCol = lerp(float3(0.05, 0.08, 0.15), float3(0.20, 0.70, 1.0), saturate(dNorm * 2.0));
                    dCol = lerp(dCol, float3(1.0, 0.25, 0.40), saturate((dNorm - 0.5) * 2.0));
                    return float4(dCol, 1.0);
                }
                if (_DebugView >= 6.5)
                {
                    float cb = clouds.debugInfo.w;
                    float3 cbCol = lerp(float3(0.05, 0.08, 0.15), float3(0.55, 0.18, 0.88), saturate(cb * 1.8));
                    cbCol = lerp(cbCol, float3(1.0, 0.70, 0.18), saturate((cb - 0.40) * 2.2));
                    cbCol = lerp(cbCol, float3(0.75, 0.96, 1.0), saturate(clouds.debugAnvil * 2.0));
                    return float4(cbCol, 1.0);
                }

                float nightActive = (_MoonEnabled > 0.5 || _StarsEnabled > 0.5 || _GalaxyEnabled > 0.5) ? 1.0 : 0.0;
            #if defined(_CLOUDSKY_NIGHT_EFFECTS)
                if (_NightAtmosphere > 0.5 || _AuroraEnabled > 0.5)
                    nightActive = 1.0;
            #endif
                color = CSApplyTwilightBlueClarity(color, sunDirection.y, _TwilightBlueClarity);
                float effExposure = _Exposure * CSTwilightExposureMultiplier(sunDirection.y, _TwilightAutoExposure, nightActive);
                color = max(color * effExposure, 0.0);
            #if defined(_CLOUDSKY_TONEMAP)
                color = CSToneMap(color);
            #endif
            #if defined(UNITY_COLORSPACE_GAMMA)
                color = LinearToGammaSpace(color);
            #endif
                return float4(color, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "CloudSky.Editor.CloudSkyMaterialEditor"
}
