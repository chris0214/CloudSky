Shader "Hidden/CloudSky/Ground Shadow Bake"
{
    Properties
    {
        _CloudBase ("Cloud Base", Float) = 650
        _CloudThickness ("Cloud Thickness", Float) = 1100
        _MaxCloudDistance ("Maximum Cloud Distance", Float) = 100000
        _Extinction ("Extinction", Float) = 0.003
        _CloudTime ("Cloud Time", Float) = 0
        _CloudSeedOffset ("Cloud Seed Offset", Vector) = (0,0,0,0)
        _Wind ("Wind", Vector) = (0,0,0,0)
        _GroundColor ("Ground Albedo", Color) = (0.12,0.14,0.16,1)
        _UdsFormationTex ("NNK Formation", 3D) = "" {}
        _UdsCellsTex ("NNK Cells", 3D) = "" {}
        _NnkScShapeTex ("NNK SC Shape", 3D) = "" {}
        _UdsProfileTex ("NNK Profile", 2D) = "black" {}
        _NnkOvercastTurbTex ("NNK Overcast Turbulence", 2D) = "gray" {}
        _NnkSupercellCurlTex ("NNK Supercell Curl", 2D) = "black" {}
        _NnkCloudPaintTex ("NNK Cloud Paint", 2D) = "black" {}
        _UdsPositionCm ("NNK Position", Vector) = (0,0,0,0)
        _UdsNoiseScaleCm ("NNK Noise Scale", Vector) = (118000,118000,80000,0)
        _UdsShape ("NNK Shape", Vector) = (1.311,1200000,0,0)
        _UdsMacro ("NNK Macro", Vector) = (1.30,0.16,0,0.8552113)
        _UdsFloor ("NNK Floor", Vector) = (0.10,0.80,3,0)
        _UdsErosion ("NNK Erosion", Vector) = (1.2,0.24,0.21,2)
        _UdsDistance ("NNK Distance", Vector) = (1500000,600,3600,0)
        _UdsFormation ("NNK Formation Parameters", Vector) = (0.25,0.7,9.2,1)
        _NnkLayerParams ("NNK Layer Params", Vector) = (0,1.18,1.11,0.45)
        _NnkLayer2Scale ("NNK Layer 2 Scale", Vector) = (0.6,1.4,1,0.62)
        _NnkDetailExtra ("NNK Detail Extra", Vector) = (0,0.72,0.52,0)
        _NnkCloudPaintMapping ("NNK Cloud Paint Mapping", Vector) = (0,0,30000,1)
        _NnkCbGeo ("NNK Supercell Geo", Vector) = (0,0.95,7600,90000)
        _NnkCbLook ("NNK Supercell Look", Vector) = (3000,0.65,1.35,0)
        _NnkCbOffset ("NNK Supercell Offset", Vector) = (6500,23500,1,0)
        _NnkPrecision ("NNK Precision", Vector) = (0.09,0.68,0.68,0.30)
        _NnkPhiFwdParams ("NNK PhiFwd Params", Vector) = (0.62,0.28,0.72,0.62)
        _NnkPhiFwdOptics ("NNK PhiFwd Optics", Vector) = (0.0,1.20,0.14,0.65)
        _NnkScParams ("NNK SC Params", Vector) = (0,0.55,6000,0)
        _NnkScLayers ("NNK SC Layers", Vector) = (0.25,0.85,1.0,0)
        _NnkAiryStyle ("NNK Airy Style", Vector) = (0.18,0.55,0.28,0.0)
        _NnkClusterStyle ("NNK Cluster Style", Vector) = (0,28000,0,0)
        _NnkSpecialtyClouds ("NNK Specialty Clouds", Vector) = (0,0,0,0)
        _AnvilSigma ("Anvil Volume", 3D) = "" {}
        _AnvilVolumeMin ("Anvil Minimum", Vector) = (0,0,0,0)
        _AnvilVolumeSize ("Anvil Size", Vector) = (1,1,1,0)
        _AnvilDensity ("Anvil Density", Float) = 0
        _AnvilScatter ("Anvil Scatter", Vector) = (0,0,0,0)
        _AnvilUdsEnabled ("UDS Enabled", Float) = 0
        _SunDirection ("Sun Direction", Vector) = (0,1,0,0)
        _GroundHeight ("Ground Height", 2D) = "black" {}
        _GroundShadowBounds ("Ground Bounds", Vector) = (0,0,1,1)
        _GroundShadowObserver ("Sky Capture Position", Vector) = (0,0,0,0)
        _ShadowSteps ("Ground Shadow Steps", Float) = 192
        _AtmosphereModel ("Atmosphere Model", Float) = 0
        _AtmosphereAltitude ("Atmosphere Altitude", Float) = 0
        _AirDensity ("Air Density", Float) = 1
        _AerosolDensity ("Aerosol Density", Float) = 1
        _OzoneDensity ("Ozone Density", Float) = 1
        _SpectralTransmittanceLUT ("Air Transmittance", 2D) = "white" {}
        _SpectralMultiScatteringLUT ("Air Multi Scattering", 2D) = "black" {}
        _SunColor ("Solar Color", Color) = (1,1,1,1)
        _SunIntensity ("Solar Intensity", Float) = 1
        _CloudSkyShaftHaze ("Live Low Altitude Haze", Float) = 0
        _LensFlare ("Lens Flare", Vector) = (0,1,0,0)
        _LensFlareLook ("Lens Flare Layers", Vector) = (0.85,0.75,0.4,0.45)
        _LensFlareDetail ("Lens Flare Detail", Vector) = (0.55,0.35,1,0)
        _Exposure ("Sky Exposure", Float) = 1
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
            #include "UnityCG.cginc"
            float _AtmosphereAltitude;
            #define CLOUDSKY_AUTHORED_CLOUD_SELECTION
            #define _CLOUDSKY_ANVIL
            #include "Includes/CloudSkyAtmosphere.cginc"
            #include "Includes/CloudSkyClouds.cginc"

            sampler2D _GroundHeight;
            float4 _GroundShadowBounds;
            float3 _GroundShadowObserver;
            float3 _SunDirection;
            float _ShadowSteps;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _SunColor, _CloudSkyFlareSun;
            float3 _CloudSkyFlareEye;
            float _SunIntensity, _Exposure;

            float IsSkyDepth(float depth)
            {
            #if defined(UNITY_REVERSED_Z)
                return (depth <= 0.0 || Linear01Depth(depth) >= 0.9999) ? 1.0 : 0.0;
            #else
                return (depth >= 1.0 || Linear01Depth(depth) >= 0.9999) ? 1.0 : 0.0;
            #endif
            }

            float CloudSunTransmission(float3 origin, int steps)
            {
                if (_SunDirection.y <= 0.0) return 1.0;
                float udsStart = 0.0, udsEnd = 0.0, anvilStart = 0.0, anvilEnd = 0.0;
                bool uds = CSAnvilUsesUds() && CSCloudLayerRange(origin, _SunDirection, _CloudBase,
                    NnkGetTotalShellTopAltitude(), udsStart, udsEnd);
                bool anvil = _AnvilDensity > 0.0 && CSAnvilRange(origin, _SunDirection, anvilStart, anvilEnd);
                if (!uds && !anvil) return 1.0;

                float start = uds ? (anvil ? min(udsStart, anvilStart) : udsStart) : anvilStart;
                float end = max(uds ? udsEnd : 0.0, anvil ? anvilEnd : 0.0);
                float stepLength = (end - start) / steps;
                float depth = 0.0;
                [loop] for (int i = 0; i < steps; i++)
                {
                    float distance = start + (i + 0.5) * stepLength;
                    float3 p = origin + _SunDirection * distance;
                    float density = 0.0;
                    if (uds && distance >= udsStart && distance <= udsEnd)
                        density = CSUdsNativeDensityAtView(p, CSCloudTime(), _GroundShadowObserver);
                    if (anvil && distance >= anvilStart && distance <= anvilEnd)
                        density = max(density, CSAnvilDensity(p));
                    depth += max(density, 0.0) * _Extinction * stepLength;
                    if (depth >= 9.0) break;
                }
                return depth >= 9.0 ? 0.0 : exp(-depth);
            }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img input) : SV_Target
            {
                float2 xz = _GroundShadowBounds.xy + input.uv * _GroundShadowBounds.zw;
                float3 origin = float3(xz.x, tex2D(_GroundHeight, input.uv).r, xz.y);
                return float4(CloudSunTransmission(origin, (int)_ShadowSteps).xxx, 1.0);
            }
            ENDCG
        }
        Pass
        {
            Blend One SrcAlpha
            ColorMask RGB
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment frag
            float4 _CloudSkyViewBottomLeft, _CloudSkyViewRight, _CloudSkyViewUp;
            float4 _CloudSkyViewOrigin, _CloudSkyViewForward, _CloudSkyViewClips;
            #define CS_NEAR_CLOUD_TRANSMISSION(position, sun) CloudSunTransmission(position, 16)
            #include "Includes/CloudSkyNearShafts.cginc"

            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                if (IsSkyDepth(rawDepth) > 0.5) discard;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1.0 - uv.y;
            #endif
                float3 cameraPlane = _CloudSkyViewBottomLeft.xyz + uv.x * _CloudSkyViewRight.xyz
                    + uv.y * _CloudSkyViewUp.xyz;
                float3 origin = _CloudSkyViewOrigin.xyz;
                float3 view = cameraPlane - origin;
                float eyeDepth = LinearEyeDepth(rawDepth);
                if (_CloudSkyViewOrigin.w > 0.5)
                {
                    view = _CloudSkyViewForward.xyz;
                    origin = cameraPlane - view;
                #if defined(UNITY_REVERSED_Z)
                    rawDepth = 1.0 - rawDepth;
                #endif
                    eyeDepth = lerp(_CloudSkyViewClips.x, _CloudSkyViewClips.y, rawDepth);
                }
                float3 ray = normalize(view);
                float reach = eyeDepth * length(view) * 0.001;
                float surface;
                float3 light = CSNearShafts(origin, ray, _SunDirection, reach, 0.0, 1.0, surface);
                light = max(light * _SunColor.rgb * _SunIntensity * _Exposure, 0.0);
            #if defined(UNITY_COLORSPACE_GAMMA)
                light = LinearToGammaSpace(light);
                surface = LinearToGammaSpaceExact(surface);
            #endif
                return float4(light, surface);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment frag
            float3 _CloudSkyCookieCenter, _CloudSkyCookieRight, _CloudSkyCookieUp;
            float _CloudSkyCookieStrength;

            float4 frag(v2f_img input) : SV_Target
            {
                float2 offset = input.uv - 0.5;
                float3 origin = _CloudSkyCookieCenter
                    + _CloudSkyCookieRight * offset.x + _CloudSkyCookieUp * offset.y;
                // The light plane labels parallel rays. Trace from below the clouds on each ray.
                origin -= _SunDirection * ((origin.y + 10.0) / max(_SunDirection.y, 0.001));
                float edge = 1.0 - smoothstep(0.44, 0.5, max(abs(offset.x), abs(offset.y)));
                float strength = edge * _CloudSkyCookieStrength * smoothstep(0.01, 0.08, _SunDirection.y);
                float transmission = lerp(1.0, CloudSunTransmission(origin, 64), strength);
                return float4(1.0, 1.0, 1.0, transmission);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment frag

            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = _CloudSkyFlareSun.xy;
                float2 radius = float2(0.004 / _CloudSkyFlareSun.z, 0.004);
                float visible = IsSkyDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
                visible += IsSkyDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv + float2(radius.x, 0.0)));
                visible += IsSkyDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv - float2(radius.x, 0.0)));
                visible += IsSkyDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv + float2(0.0, radius.y)));
                visible += IsSkyDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv - float2(0.0, radius.y)));
                [branch] if (visible > 0.0)
                    visible *= 0.2 * CloudSunTransmission(_CloudSkyFlareEye, 64);
                return visible.xxxx;
            }
            ENDCG
        }
        Pass
        {
            Blend One One
            ColorMask RGB
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment frag
            sampler2D _CloudSkyFlareVisibility;
            float4 _LensFlare, _LensFlareLook, _LensFlareDetail;

            float2 FlareDelta(float2 uv, float2 position)
            {
                return (uv - position) * float2(_CloudSkyFlareSun.z, 1.0) / max(_LensFlare.y, 0.5);
            }

            float FlareRay(float2 p, float2 axis, float spread, float falloff)
            {
                float along = abs(dot(p, axis));
                float across = abs(dot(p, float2(-axis.y, axis.x)));
                return exp2(-across * spread - along * falloff);
            }

            float3 FlareRing(float distance, float radius, float width, float split)
            {
                float3 d = (distance - radius + float3(-split, 0.0, split)) / width;
                return exp2(-d * d);
            }

            float3 LensGhost(float2 fromCenter, float2 axis, float position, float radius,
                             float rim, float3 tint)
            {
                float2 p = (fromCenter - axis * position) / radius;
                float2 a = abs(p);
                float hexagon = max(a.y, dot(a, float2(0.8660254, 0.5)));
                float shape = lerp(length(p), hexagon, 0.72);
                float split = 0.10 * _LensFlareDetail.y;
                float3 d = shape + float3(-split, 0.0, split);
                float3 body = (1.0 - smoothstep(0.24, 1.02, d)) * (1.0 - rim);
                float3 edge = (1.0 - smoothstep(0.72, 1.1, d)) * smoothstep(0.42, 0.90, d);
                return (body + edge * rim) * tint;
            }

            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float visibility = tex2D(_CloudSkyFlareVisibility, float2(0.5, 0.5)).r;
                [branch] if (visibility <= 0.0) return 0.0;
                float2 margin = min(_CloudSkyFlareSun.xy, 1.0 - _CloudSkyFlareSun.xy);
                visibility *= smoothstep(0.0, 0.08, min(margin.x, margin.y));
                float2 delta = FlareDelta(uv, _CloudSkyFlareSun.xy);
                float distance = length(delta);
                float glow = 0.31 * exp2(-distance * 44.0) + 0.043 * exp2(-distance * 7.0);
                float3 flare = glow * _LensFlareLook.x * float3(1.0, 0.87, 0.67);

                float sineRotation, cosineRotation;
                sincos(radians(_LensFlareDetail.w), sineRotation, cosineRotation);
                float2 streakAxis = float2(cosineRotation, sineRotation);
                float2 rotated = float2(dot(delta, streakAxis), dot(delta, float2(-sineRotation, cosineRotation)));
                float streak = FlareRay(rotated, float2(1.0, 0.0), 550.0, 5.5);
                flare += streak * _LensFlareLook.w * float3(0.096, 0.123, 0.19);
                float star = FlareRay(rotated, float2(0.0, 1.0), 380.0, 19.0)
                    + FlareRay(rotated, float2(0.8660254, 0.5), 380.0, 25.0)
                    + FlareRay(rotated, float2(-0.8660254, 0.5), 380.0, 25.0);
                flare += star * _LensFlareDetail.x * float3(0.12, 0.103, 0.079);

                float split = 0.011 * _LensFlareDetail.y;
                float3 rings = FlareRing(length(rotated * float2(1.0, 1.08)), 0.112, 0.012, split)
                    * float3(0.10, 0.069, 0.084);
                rings += FlareRing(distance, 0.195, 0.015, split) * float3(0.034, 0.048, 0.055);
                flare += rings * _LensFlareLook.z;

                float2 fromCenter = FlareDelta(uv, float2(0.5, 0.5));
                float2 axis = FlareDelta(float2(0.5, 0.5), _CloudSkyFlareSun.xy) * _LensFlareDetail.z;
                float separation = smoothstep(0.012, 0.13, length(axis));
                float3 ghosts = LensGhost(fromCenter, axis, -0.51, 0.023, 0.18, float3(0.101, 0.061, 0.033));
                ghosts += LensGhost(fromCenter, axis, -0.18, 0.012, 0.08, float3(0.048, 0.092, 0.081));
                ghosts += LensGhost(fromCenter, axis, 0.21, 0.035, 0.87, float3(0.035, 0.105, 0.069));
                ghosts += LensGhost(fromCenter, axis, 0.61, 0.064, 0.72, float3(0.083, 0.043, 0.072));
                ghosts += LensGhost(fromCenter, axis, 0.90, 0.017, 0.14, float3(0.063, 0.081, 0.131));
                ghosts += LensGhost(fromCenter, axis, 1.35, 0.084, 0.81, float3(0.045, 0.104, 0.121));
                flare += ghosts * separation * _LensFlareLook.y;
                float exposure = max(0.0, _SunIntensity * _Exposure);
                flare *= visibility * _LensFlare.x * _SunColor.rgb * (exposure / (2.0 + exposure));
            #if defined(UNITY_COLORSPACE_GAMMA)
                flare = LinearToGammaSpace(flare);
            #endif
                return float4(flare, 0.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
