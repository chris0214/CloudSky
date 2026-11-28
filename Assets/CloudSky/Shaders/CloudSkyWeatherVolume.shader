Shader "CloudSky/BIRP/World Space 3D Weather Volume"
{
    Properties
    {
        [Header(Atmosphere And Lighting Sync)]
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
        _Exposure ("Exposure", Range(0.1, 12)) = 0.78
        _TwilightAutoExposure ("Twilight Auto Exposure", Range(0, 1)) = 0.80
        _TwilightBlueClarity ("Twilight Blue Clarity", Range(0, 1)) = 0.55
        [Toggle(_CLOUDSKY_TONEMAP)] _ToneMap ("Apply Sky Tone Mapping", Float) = 1
        _SkySteps ("Dynamic Atmosphere Steps", Range(4, 32)) = 12

        [Header(Moon And Night Sync)]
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
        [HideInInspector] _StarsEnabled ("Stars Enabled", Float) = 0
        [HideInInspector] _GalaxyEnabled ("Galaxy Enabled", Float) = 0
        [HideInInspector] _NightAtmosphere ("Night Atmosphere", Float) = 0
        [HideInInspector] _AuroraEnabled ("Aurora Enabled", Float) = 0

        [Header(Cloud And Storm Coupling)]
        _CloudBase ("Cloud Base (m)", Float) = 650
        _CloudThickness ("Cloud Thickness (m)", Float) = 1100
        _Wind ("Wind XZ, Speed, Vertical Detail Speed", Vector) = (0.8, 0.6, 12, 1)
        [HideInInspector] _CloudTime ("Time Override (-1 uses scene time)", Float) = -1
        [HideInInspector] _NnkCbGeo ("NNK Supercell Geo", Vector) = (0, 0.95, 7600, 90000)
        [HideInInspector] _NnkCbOffset ("NNK Supercell Offset", Vector) = (6500, 23500, 1, 0)

        [Header(Atmospheric Height Fog And Storm Lightning Bounce)]
        _StormLightning ("Storm Lightning Intensity Freq Bolt Radius", Vector) = (0, 0.38, 0.55, 3600)
        [HDR] _StormLightningColor ("Storm Lightning Color", Color) = (0.76, 0.85, 1.0, 1)
        _StormSceneBounce ("Lightning 3D Scene Illumination", Range(0, 2.5)) = 1.0
        _WeatherHeightFog ("HeightFog Density / Falloff / BaseAlt / ValleyBillow", Vector) = (0, 85, 0, 0.65)
        _WeatherFogTint ("Height And Valley Fog Tint", Color) = (0.86, 0.92, 1.0, 1)
        _WeatherSpecialAtmos ("Reserved / DustHaze / MaxFogDistKm / GroundY", Vector) = (0, 0, 24, -3)
        _WeatherCycleParams ("Weather Cycle Enabled / PeriodSec / ManualPhase / Mode", Vector) = (0, 720, -1, 0)
    }

    SubShader
    {
        // Lightweight atmospheric depth volume for 3D Exponential Height Fog, Swirling Valley Cloud-Sea Fog,
        // Dust Haze, and Screen-Space 3D Lightning World Illumination (0 runtime C# scripts).
        // Near-field Rain & Snow live in standalone CloudRain & CloudSnow packages.
        Tags { "Queue"="Transparent+60" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            ColorMask RGB

            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ _CLOUDSKY_TONEMAP
            #include "UnityCG.cginc"

            float _AtmosphereAltitude;
            #include "Includes/CloudSkyAtmosphere.cginc"
            #include "Includes/CloudSkyCelestial.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _CameraDepthTexture_TexelSize;
            #ifndef CS_VRCHAT_GLOBALS_DECLARED
            #define CS_VRCHAT_GLOBALS_DECLARED
            float _VRChatMirrorMode;
            float _VRChatCameraMode;
            #endif

            float4 _SunDirection;
            float4 _SunColor;
            float _SunIntensity;
            float4 _GroundColor;
            float _Exposure;
            float _SkySteps;
            float _CloudBase;
            float _CloudThickness;
            float4 _Wind;
            float _CloudTime;
            float4 _NnkCbGeo;
            float4 _NnkCbOffset;
            float _StarsEnabled;
            float _GalaxyEnabled;
            float _NightAtmosphere;
            float _AuroraEnabled;
            float _StormSceneBounce;
            float4 _WeatherHeightFog;
            float4 _WeatherFogTint;

            #include "Includes/CloudSkyStormLightning.cginc"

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
                nointerpolation float3 ambientSky : TEXCOORD3;
                nointerpolation float3 directSun : TEXCOORD4;
                nointerpolation float3 directMoon : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float CSVolHash31(float3 p3)
            {
                p3 = frac(p3 * 0.1031);
                p3 += dot(p3, p3.zyx + 31.32);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Smooth 3D C1 value noise for billowing valley fog sea (0 textures, 0 samplers!)
            float CSVolNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = p - i;
                float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = CSVolHash31(i);
                float n100 = CSVolHash31(i + float3(1, 0, 0));
                float n010 = CSVolHash31(i + float3(0, 1, 0));
                float n110 = CSVolHash31(i + float3(1, 1, 0));
                float n001 = CSVolHash31(i + float3(0, 0, 1));
                float n101 = CSVolHash31(i + float3(1, 0, 1));
                float n011 = CSVolHash31(i + float3(0, 1, 1));
                float n111 = CSVolHash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);
                return lerp(lerp(nx00, nx10, u.y), lerp(nx01, nx11, u.y), u.z);
            }

            float CSVolFbm3D(float3 p)
            {
                float v = CSVolNoise3D(p) * 0.56;
                float3 p2 = float3(p.x * 1.62 - p.z * 1.18, p.y * 1.95, p.x * 1.18 + p.z * 1.62) + 3.71;
                v += CSVolNoise3D(p2) * 0.30;
                float3 p3 = float3(p2.x * 1.75 + p2.z * 1.10, p2.y * 2.05, -p2.x * 1.10 + p2.z * 1.75) + 9.13;
                v += CSVolNoise3D(p3) * 0.14;
                return v;
            }

            float3 CSToneMap(float3 value)
            {
                return saturate((value * (2.51 * value + 0.03))
                                / (value * (2.43 * value + 0.59) + 0.14));
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                if (unity_OrthoParams.w > 0.5)
                {
                    float3 camRight = UNITY_MATRIX_V[0].xyz;
                    float3 camUp = UNITY_MATRIX_V[1].xyz;
                    float3 camFwd = -UNITY_MATRIX_V[2].xyz;
                    float midZ = lerp(_ProjectionParams.y, _ProjectionParams.z, 0.5);
                    float3 lateral = camRight * (v.vertex.x * unity_OrthoParams.x * 2.2)
                                   + camUp * (v.vertex.y * unity_OrthoParams.y * 2.2);
                    float3 worldPos = _WorldSpaceCameraPos + lateral
                                    + camFwd * (midZ + v.vertex.z * (_ProjectionParams.z - _ProjectionParams.y) * 0.5);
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
                    float3 worldPos = _WorldSpaceCameraPos + localOffset;
                    o.vertex = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
                    o.rayWS = localOffset;
                    o.viewZ = -mul((float3x3)UNITY_MATRIX_V, localOffset).z;
                }
                o.screenPos = ComputeScreenPos(o.vertex);

                float3 sunDirection = normalize(_SunDirection.xyz + float3(0.0, 1e-6, 0.0));
                float heightKm = max((_AtmosphereAltitude + _WorldSpaceCameraPos.y) * 0.001, 0.003);
                float3 sunEnergy = _SunColor.rgb * _SunIntensity;
                float3 sunHorizon, antiSunHorizon;
                CSGetHorizonSampleDirections(sunDirection, sunHorizon, antiSunHorizon);

                float3 ambTop, ambHoriz;
                if (_SkyViewLUT_TexelSize.z > 4.0)
                {
                    ambTop = CloudSkySampleSky(float3(0.0, 1.0, 0.0), sunDirection) * sunEnergy;
                    ambHoriz = CloudSkySampleSky(sunHorizon, sunDirection) * sunEnergy;
                }
                else
                {
                    int ambSteps = (int)max(_SkySteps * 0.5, 4.0);
                    ambTop = CloudSkyEvaluateAtmosphere(float3(0.0, 1.0, 0.0), sunDirection, heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
                    ambHoriz = CloudSkyEvaluateAtmosphere(sunHorizon, sunDirection, heightKm, ambSteps, _GroundColor.rgb) * sunEnergy;
                }
                float nightFloor = (1.0 - smoothstep(-0.14, -0.02, sunDirection.y)) * 0.0035;
                o.ambientSky = ambTop * 0.58 + ambHoriz * 0.42 + float3(0.36, 0.48, 0.72) * nightFloor;
                o.directSun = sunEnergy * CloudSkySunTransmittance(heightKm, sunDirection.y) * smoothstep(-0.02, 0.06, sunDirection.y);

                o.directMoon = 0.0;
                if (_MoonEnabled > 0.5)
                {
                    float3 moonDir = normalize(_MoonDirection.xyz + float3(0.0, 1e-6, 0.0));
                    float moonGate = 1.0 - smoothstep(-0.105, -0.010, sunDirection.y);
                    float3 moonEnergy = _MoonColor.rgb * max(_MoonIntensity, 0.0) * max(_MoonPhaseBrightness, 0.0) * moonGate;
                    o.directMoon = moonEnergy * CloudSkySunTransmittance(heightKm, moonDir.y) * smoothstep(-0.02, 0.06, moonDir.y);
                    o.ambientSky += moonEnergy * 0.14;
                }
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_VRChatMirrorMode > 0.5 || _CameraDepthTexture_TexelSize.z <= 4.0)
                    return float4(0.0, 0.0, 0.0, 0.0);

                float time = _CloudTime >= 0.0 ? _CloudTime : _Time.y;

                float effLightInt = max(_StormLightning.x, 0.0);
                float sceneBounceAmt = max(_StormSceneBounce, 0.0);
                float fogDens = max(_WeatherHeightFog.x, 0.0);
                float dustAmt = max(_WeatherSpecialAtmos.y, 0.0);
                float sceneAP = max(_AtmosphereParams.w, 0.0);

                bool hasLightBounce = (effLightInt > 0.001) && (sceneBounceAmt > 0.001);
                bool hasFogOrSpecial = (fogDens > 0.001) || (dustAmt > 0.002) || (sceneAP > 0.005);
                if (!hasLightBounce && !hasFogOrSpecial)
                    return float4(0.0, 0.0, 0.0, 0.0);

                float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
            #if defined(UNITY_REVERSED_Z)
                bool isSky = (rawDepth <= 0.0 || rawDepth >= 1.0 || Linear01Depth(rawDepth) >= 0.9999);
            #else
                bool isSky = (rawDepth >= 1.0 || rawDepth <= 0.0 || Linear01Depth(rawDepth) >= 0.9999);
            #endif

                float3 originWS = _WorldSpaceCameraPos;
                float3 direction;
                float sceneDist = 100000.0;
                if (unity_OrthoParams.w > 0.5)
                {
                    direction = normalize(-UNITY_MATRIX_V[2].xyz);
                    originWS = i.rayWS;
                    if (!isSky)
                    {
                    #if defined(UNITY_REVERSED_Z)
                        float d01 = 1.0 - rawDepth;
                    #else
                        float d01 = rawDepth;
                    #endif
                        sceneDist = lerp(_ProjectionParams.y, _ProjectionParams.z, d01);
                    }
                }
                else
                {
                    direction = normalize(i.rayWS);
                    if (!isSky)
                    {
                        float eyeDepth = LinearEyeDepth(rawDepth);
                        sceneDist = eyeDepth * (length(i.rayWS) / max(i.viewZ, 1e-6));
                    }
                }

                float clampedDepthDist = min(sceneDist, 65000.0);
                float3 hitPosWS = originWS + direction * clampedDepthDist;
                float3 dHitX = ddx(hitPosWS);
                float3 dHitY = ddy(hitPosWS);
                float dDistJump = max(abs(ddx(clampedDepthDist)), abs(ddy(clampedDepthDist)));

                if (sceneDist <= 0.26)
                    return float4(0.0, 0.0, 0.0, 0.0);

                float2 windXZ = _Wind.xy;
                float2 windDir2 = length(windXZ) > 1e-4 ? normalize(windXZ) : float2(0.8, 0.6);
                float windSpeed = max(_Wind.z, 0.0);
                float3 sunDirection = normalize(_SunDirection.xyz + float3(0.0, 1e-6, 0.0));

                CSStormFlashCell flash0, flash1;
                CSStormEvaluateActiveFlashes(originWS, _CloudBase, _CloudThickness, _NnkCbGeo.x, _NnkCbOffset.xy, _NnkCbGeo.z, time, flash0, flash1);

                float3 totalLinearRGB = 0.0;
                float totalAlpha = 0.0;
                float3 additiveSceneFlashRGB = 0.0;

                // 1. Screen-Space Depth-Normal Reconstructed 3D Storm Lightning World Illumination
                if (!isSky && hasLightBounce && (flash0.power > 0.002 || flash1.power > 0.002) && sceneDist < 55000.0)
                {
                    float silJump = dDistJump / max(clampedDepthDist, 0.5);
                    float silGuard = 1.0 - smoothstep(0.05, 0.20, silJump);
                    float3 nCross = cross(dHitX, dHitY);
                    if (dot(nCross, direction) > 0.0)
                        nCross = -nCross;
                    float nLenSq = dot(nCross, nCross);
                    float3 surfN = (nLenSq > 1e-10 && silGuard > 0.01)
                        ? normalize(lerp(-direction, nCross * rsqrt(nLenSq), silGuard))
                        : (-direction);

                    float3 surfAlbedoEst = clamp(_GroundColor.rgb * 1.45 + 0.08, 0.10, 0.55);
                    float airExt = exp(-sceneDist * 0.00014);
                    float3 bounceAccum = 0.0;

                    if (flash0.power > 0.002)
                    {
                        float3 toL0 = flash0.posWS - hitPosWS;
                        float dL0 = length(toL0) + 1.0;
                        float3 L0 = toL0 / dL0;
                        float wrap0 = lerp(0.26, 1.0, saturate(dot(surfN, L0)));
                        float rFall0 = max(flash0.radius * 1.65, 2500.0);
                        float atten0 = 1.0 / (1.0 + (dL0 * dL0) / (rFall0 * rFall0));
                        bounceAccum += _StormLightningColor.rgb * (flash0.power * atten0 * surfAlbedoEst * wrap0 * 0.90);
                    }
                    if (flash1.power > 0.002)
                    {
                        float3 toL1 = flash1.posWS - hitPosWS;
                        float dL1 = length(toL1) + 1.0;
                        float3 L1 = toL1 / dL1;
                        float wrap1 = lerp(0.26, 1.0, saturate(dot(surfN, L1)));
                        float rFall1 = max(flash1.radius * 1.65, 2500.0);
                        float atten1 = 1.0 / (1.0 + (dL1 * dL1) / (rFall1 * rFall1));
                        bounceAccum += _StormLightningColor.rgb * (flash1.power * atten1 * surfAlbedoEst * wrap1 * 0.72);
                    }
                    additiveSceneFlashRGB = bounceAccum * (sceneBounceAmt * airExt);
                }

                // 2. Physical 4-Band Spectral Clear-Sky 3D Scene Aerial Perspective (0 extra samplers, straight-line fxc-safe!)
                if (!isSky && sceneAP > 0.005 && sceneDist > 12.0)
                {
                    float3 sunColorAP = _SunColor.rgb * _SunIntensity;
                    float3 moonDirAP = normalize(_MoonDirection.xyz + float3(0.0, 1e-6, 0.0));
                    float moonGateAP = (_MoonEnabled > 0.5) ? (1.0 - smoothstep(-0.105, -0.010, sunDirection.y)) : 0.0;
                    float3 moonColorAP = _MoonColor.rgb * (max(_MoonIntensity, 0.0) * max(_MoonPhaseBrightness, 0.0) * moonGateAP);

                    float apDistKm = min(sceneDist, 80000.0) * 0.001;
                    float3 originKm = originWS * 0.001 + float3(0.0, CSSpectralPlanetRadius + _AtmosphereAltitude * 0.001, 0.0);
                    float maxExitKm = CSSpectralRayExit(originKm, direction);
                    float rayLenKm = min(apDistKm, max(maxExitKm, 0.001));

                    bool evalSunAP = any(sunColorAP > 0.0) && (sunDirection.y > -0.24);
                    bool evalMoonAP = any(moonColorAP > 0.0) && (moonDirAP.y > -0.18);
                    float sunMolP = 0.0, sunAeroP = 0.0;
                    float moonMolP = 0.0, moonAeroP = 0.0;
                    CSSpectralPhases(dot(direction, sunDirection), sunMolP, sunAeroP);
                    CSSpectralPhases(dot(direction, moonDirAP), moonMolP, moonAeroP);

                    float4 trans4 = 1.0;
                    float4 sunRad4 = 0.0;
                    float4 moonRad4 = 0.0;
                    [loop]
                    for (int ak = 0; ak < 6; ++ak)
                    {
                        float u0 = (float)ak / 6.0;
                        float u1 = ((float)ak + 1.0) / 6.0;
                        float s0 = CSSpectralRayWarp(u0) * rayLenKm;
                        float s1 = CSSpectralRayWarp(u1) * rayLenKm;
                        float stepKm = max(s1 - s0, 1e-6);
                        float3 posKm = originKm + direction * ((s0 + s1) * 0.5);
                        float radKm = length(posKm);
                        float hKm = max(radKm - CSSpectralPlanetRadius, 0.0);
                        float3 upU = posKm / max(radKm, 1.0);

                        float4 molS, aeroS, extS;
                        CSSpectralMedium(hKm, molS, aeroS, extS);
                        float4 tau4 = extS * (sceneAP * stepKm);
                        float4 segW = trans4 * (sceneAP * stepKm) * CSSpectralIntegralFactor(tau4);

                        if (evalSunAP)
                        {
                            float sCos = dot(upU, sunDirection);
                            float4 sDir = (_SpectralTransmittanceLUT_TexelSize.z > 4.0)
                                ? CSSpectralLookupSolarTransmittance(hKm, sCos) : float4(0.0, 0.0, 0.0, 0.0);
                            float4 sMul = (_SpectralMultiScatteringLUT_TexelSize.z > 4.0)
                                ? CSSpectralMultipleScattering(hKm, sCos) : float4(0.0, 0.0, 0.0, 0.0);
                            sunRad4 += segW * (molS * (sunMolP * sDir + sMul) + aeroS * (sunAeroP * sDir + sMul));
                        }
                        if (evalMoonAP)
                        {
                            float mCos = dot(upU, moonDirAP);
                            float4 mDir = (_SpectralTransmittanceLUT_TexelSize.z > 4.0)
                                ? CSSpectralLookupSolarTransmittance(hKm, mCos) : float4(0.0, 0.0, 0.0, 0.0);
                            float4 mMul = (_SpectralMultiScatteringLUT_TexelSize.z > 4.0)
                                ? CSSpectralMultipleScattering(hKm, mCos) : float4(0.0, 0.0, 0.0, 0.0);
                            moonRad4 += segW * (molS * (moonMolP * mDir + mMul) + aeroS * (moonAeroP * mDir + mMul));
                        }
                        trans4 *= exp(-tau4);
                    }
                    float3 airT = saturate(CSSpectralUnitSolarRGB(trans4));
                    float3 airInscatter = CSSpectralUnitSolarRGB(sunRad4) * sunColorAP
                                        + CSSpectralUnitSolarRGB(moonRad4) * moonColorAP;
                    float apAlpha = saturate(1.0 - dot(airT, float3(0.2126, 0.7152, 0.0722)));
                    totalLinearRGB += airInscatter;
                    totalAlpha = saturate(totalAlpha + apAlpha * (1.0 - totalAlpha));
                }

                // 3. 3D Volumetric Exponential Height & Swirling Valley Cloud-Sea Fog + Desert Dust Haze
                if (fogDens > 0.001 || dustAmt > 0.002)
                {
                    float maxFogDist = clamp(_WeatherSpecialAtmos.z, 1.0, 60.0) * 1000.0;
                    float fogSpan = min(sceneDist, maxFogDist);
                    float hBase = _WeatherHeightFog.z;
                    float hFall = max(_WeatherHeightFog.y, 10.0);
                    float billowAmt = saturate(_WeatherHeightFog.w);

                    float fogTau = 0.0;
                    if (fogDens > 0.001 && fogSpan > 0.5)
                    {
                        float sigma0 = fogDens * 0.0095;
                        float nearSpan = min(fogSpan, 2400.0);
                        float2 driftXZ = windDir2 * (time * max(windSpeed, 2.5) * 0.85);
                        [unroll]
                        for (int fk = 0; fk < 6; fk++)
                        {
                            float u0 = (float)fk / 6.0;
                            float u1 = (float)(fk + 1) / 6.0;
                            float s0 = nearSpan * (u0 * u0);
                            float s1 = nearSpan * (u1 * u1);
                            float sm = 0.5 * (s0 + s1);
                            float3 fp = originWS + direction * sm;
                            float hRel = (fp.y - hBase) / hFall;
                            if (hRel < 5.5)
                            {
                                float hEnv = exp(-max(hRel, 0.0)) * smoothstep(4.8, 0.4, hRel);
                                float fbm = CSVolFbm3D(float3((fp.x - driftXZ.x) / 95.0, fp.y / max(hFall * 0.75, 10.0), (fp.z - driftXZ.y) / 95.0));
                                float cushion = lerp(1.0, smoothstep(0.18, 0.78, fbm) * 1.85 + 0.18, billowAmt);
                                fogTau += sigma0 * hEnv * cushion * (s1 - s0);
                            }
                        }
                        if (fogSpan > nearSpan + 1.0)
                        {
                            float3 pNearEnd = originWS + direction * nearSpan;
                            float yStart = max(pNearEnd.y - hBase, 0.0);
                            float dy = direction.y;
                            float farLen = fogSpan - nearSpan;
                            float farInt;
                            if (abs(dy) < 0.002)
                                farInt = exp(-yStart / hFall) * farLen;
                            else
                            {
                                float yEnd = max(pNearEnd.y + dy * farLen - hBase, 0.0);
                                farInt = hFall * abs(exp(-yStart / hFall) - exp(-yEnd / hFall)) / abs(dy);
                            }
                            float skyZenithGate = isSky ? (1.0 - smoothstep(0.14, 0.48, direction.y)) : 1.0;
                            fogTau += sigma0 * 0.35 * farInt * skyZenithGate * lerp(1.0, 0.78, billowAmt);
                        }
                    }

                    float dustTau = 0.0;
                    if (dustAmt > 0.002 && fogSpan > 0.5)
                    {
                        float dustH = 420.0;
                        float dustBase = _WeatherSpecialAtmos.w;
                        float y0D = max(originWS.y - dustBase, 0.0);
                        float dyD = direction.y;
                        float dustSpan = min(fogSpan, 28000.0);
                        float dInt = (abs(dyD) < 0.002)
                            ? (exp(-y0D / dustH) * dustSpan)
                            : (dustH * abs(exp(-y0D / dustH) - exp(-max(originWS.y + dyD * dustSpan - dustBase, 0.0) / dustH)) / abs(dyD));
                        float dustTurb = 0.85 + 0.30 * CSVolNoise3D(float3((originWS.x + direction.x * min(dustSpan, 600.0) - windDir2.x * time * 18.0) / 260.0, 0.4, (originWS.z + direction.z * min(dustSpan, 600.0) - windDir2.y * time * 18.0) / 260.0));
                        dustTau = dustAmt * 0.00075 * dInt * dustTurb;
                    }

                    float combTau = fogTau + dustTau;
                    if (combTau > 0.0005)
                    {
                        float fogAlpha = saturate(1.0 - exp(-combTau));
                        float dustShare = dustTau / max(combTau, 1e-5);
                        float cosSunF = dot(direction, sunDirection);
                        float gMie = lerp(0.56, 0.68, dustShare);
                        float denomF = max(1.0 + gMie * gMie - 2.0 * gMie * cosSunF, 1e-3);
                        float hgFog = (1.0 - gMie * gMie) / (12.56637 * denomF * sqrt(denomF));

                        float3 fogMidWS = originWS + direction * min(fogSpan * 0.35, 900.0);
                        float3 fogFlash = 0.0;
                        if (flash0.power > 0.002)
                            fogFlash += _StormLightningColor.rgb * (flash0.power * 0.65 / (1.0 + dot(fogMidWS - flash0.posWS, fogMidWS - flash0.posWS) / 18000000.0));
                        if (flash1.power > 0.002)
                            fogFlash += _StormLightningColor.rgb * (flash1.power * 0.48 / (1.0 + dot(fogMidWS - flash1.posWS, fogMidWS - flash1.posWS) / 24000000.0));

                        float3 fogAlbedo = lerp(_WeatherFogTint.rgb, float3(0.92, 0.69, 0.43), dustShare);
                        float3 fogInscatter = (i.ambientSky * 1.28
                                             + i.directSun * (0.14 + hgFog * 3.25)
                                             + i.directMoon * 0.38
                                             + fogFlash) * fogAlbedo;
                        totalLinearRGB += fogInscatter * fogAlpha;
                        totalAlpha = saturate(totalAlpha + fogAlpha);
                    }
                }

                if (totalAlpha <= 0.0004 && dot(totalLinearRGB + additiveSceneFlashRGB, float3(1.0, 1.0, 1.0)) <= 1e-5)
                    return float4(0.0, 0.0, 0.0, 0.0);

                float nightActive = (_MoonEnabled > 0.5 || _StarsEnabled > 0.5 || _GalaxyEnabled > 0.5 || _NightAtmosphere > 0.5 || _AuroraEnabled > 0.5) ? 1.0 : 0.0;
                float effExposure = _Exposure * CSTwilightExposureMultiplier(sunDirection.y, _TwilightAutoExposure, nightActive);

                float3 volOut = 0.0;
                if (totalAlpha > 0.0004)
                {
                    float3 unpremul = CSApplyTwilightBlueClarity(totalLinearRGB / totalAlpha, sunDirection.y, _TwilightBlueClarity);
                    volOut = max(unpremul * effExposure, 0.0);
                #if defined(_CLOUDSKY_TONEMAP)
                    volOut = CSToneMap(volOut);
                #endif
                    volOut *= totalAlpha;
                }

                float3 bounceOut = max(additiveSceneFlashRGB * (1.0 - totalAlpha) * effExposure, 0.0);
            #if defined(_CLOUDSKY_TONEMAP)
                bounceOut = CSToneMap(bounceOut);
            #endif

                float3 outRGB = volOut + bounceOut;
            #if defined(UNITY_COLORSPACE_GAMMA)
                outRGB = LinearToGammaSpace(outRGB);
                totalAlpha = 1.0 - LinearToGammaSpaceExact(1.0 - saturate(totalAlpha));
            #endif
                return float4(outRGB, saturate(totalAlpha));
            }
            ENDCG
        }
    }
    Fallback Off
}
