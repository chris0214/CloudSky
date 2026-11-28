#ifndef CLOUDSKY_CLOUDS_INCLUDED
#define CLOUDSKY_CLOUDS_INCLUDED

#define CS_CLOUD_PI 3.14159265359
#define CS_EARTH_RADIUS 6360000.0
#define CS_MAX_VIEW_STEPS 512
#define CS_MAX_LIGHT_STEPS 64

sampler3D _ShapeTex;
sampler3D _DetailTex;
sampler2D _WeatherTex;
sampler2D _CloudProfileTex;
float4 _WeatherTex_TexelSize;
float _ShapeResolution;
float _DetailResolution;
float _CloudBase;
float _CloudThickness;
float _Coverage;
float _Density;
float _BaseScale;
float _DetailScale;
float _DetailStrength;
float _CloudType;
float _CloudShape;
float _CloudShapeMask;
float _CloudDevelopment;
float _BottomFlattening;
float _BaseSoftness;
float _TopSoftness;
float _VerticalStretch;
float _BillowStrength;
float _BillowScale;
float _CloudEdgeWidth;
float _WispyStrength;
float _Turbulence;
float _WeatherVariation;
float _CellScale;
float _AnvilHeight;
float _AnvilSpread;
float _ShapeErosion;
float _HeightShear;
float _PowderStrength;
float _WeatherWorldSize;
float _Extinction;
float _ForwardScattering;
float _BackwardScattering;
float _MultipleScattering;
float _DiffuseIntensity;
float _DiffusionModel;
float _DiffusionReferenceLength;
float _DiffusionHigherOrders;
float _AmbientIntensity;
float _SunCloudIntensity;
float _MoonCloudIntensity;
float _NightCloudAmbient;
float4 _NightCloudTopColor;
float _CloudLightPollution;
float4 _NightCloudBottomColor;
sampler2D _NightCloudLightLUT;
float _NightCloudLightValid;
float _MaxCloudDistance;
float _ViewSteps;
float _LightSteps;
float _AerialPerspective;
float _HighCloudCoverage;
float _HighCloudAltitude;
float _HighCloudOpacity;
float _HighCloudShape;
float _HighCloudShapeMask;
float _HighCloudScale;
float _HighCloudRotation;
float _HighCloudDetail;
float _MirrorQuality;
float _CloudTime;
float4 _CloudSeedOffset;
float4 _Wind;
float4 _CloudTint;
float4 _GroundColor;
#ifndef CS_VRCHAT_GLOBALS_DECLARED
#define CS_VRCHAT_GLOBALS_DECLARED
float _VRChatMirrorMode;
float _VRChatCameraMode;
#endif
#ifndef CS_STAR_SHARED_UNIFORMS
#define CS_STAR_SHARED_UNIFORMS
float _StarsEnabled;
float _StarIntensity;
float _GalaxyEnabled;
float _GalaxyIntensity;
float _StarCloudIntensity;
float4 _WorldToEquatorial0;
float4 _WorldToEquatorial1;
float4 _WorldToEquatorial2;
#endif

#include "CloudSkyStormLightning.cginc"

struct CSCloudResult
{
    float3 radiance;
    float transmittance;
    float transportTransmittance;
    float meanDistance;
    float iterations;
    float4 debugInfo;
    float debugAnvil;
};

float2 CSCloudSphereIntersection(float3 origin, float3 direction, float radius)
{
    float radialDistance = length(origin);
    float b = dot(origin, direction);
    // Factoring c avoids subtracting two almost identical planet-radius squares.
    float c = (radialDistance - radius) * (radialDistance + radius);
    float discriminant = b * b - c;
    if (discriminant < 0.0)
        return float2(-1.0, -1.0);
    float root = sqrt(max(discriminant, 0.0));
    float q = -b - ((b >= 0.0) ? root : -root);
    float t0 = q;
    float t1 = (abs(q) > 1e-5) ? c / q : -b;
    return float2(min(t0, t1), max(t0, t1));
}

bool CSCloudLayerRangeLimited(float3 originWS, float3 direction, float bottom, float top,
                             float maximumDistance,
                             out float startDistance, out float endDistance)
{
    float3 originPS = originWS + float3(0.0, CS_EARTH_RADIUS, 0.0);
    float2 outer = CSCloudSphereIntersection(originPS, direction, CS_EARTH_RADIUS + top);
    startDistance = max(outer.x, 0.0);
    endDistance = outer.y;
    if (endDistance <= startDistance)
        return false;

    float2 inner = CSCloudSphereIntersection(originPS, direction, CS_EARTH_RADIUS + bottom);
    if (inner.y > 0.0)
    {
        if (inner.x > startDistance)
            endDistance = min(endDistance, inner.x);
        else
            startDistance = max(startDistance, inner.y);
    }

    // Decouple horizon occlusion sphere from fixed y = 0 so cameras at y <= 0 (basements, beaches,
    // sunken plazas, valleys) retain true 3D originWS parallax and exact sceneDist depth alignment.
    float groundFloorY = min(_WeatherSpecialAtmos.w, originWS.y - 8.0);
    float groundRadius = max(CS_EARTH_RADIUS + groundFloorY, 1000.0);
    float2 ground = CSCloudSphereIntersection(originPS, direction, groundRadius);
    if (ground.x > 0.0)
        endDistance = min(endDistance, ground.x);

    endDistance = min(endDistance, maximumDistance);
    return endDistance > startDistance;
}

bool CSCloudLayerRange(float3 originWS, float3 direction, float bottom, float top,
                      out float startDistance, out float endDistance)
{
    return CSCloudLayerRangeLimited(originWS, direction, bottom, top, _MaxCloudDistance,
                                   startDistance, endDistance);
}

#if defined(_CLOUDSKY_CLOUD_BODY)
#include "CloudSkyCloudBody.cginc"
#endif

float CSCloudAltitude(float3 positionWS)
{
    float rp = CS_EARTH_RADIUS;
    float num = positionWS.y * (positionWS.y + 2.0 * rp)
              + positionWS.x * positionWS.x + positionWS.z * positionWS.z;
    return num / (sqrt(max(rp * rp + num, 1.0)) + rp);
}

float CSCloudTime()
{
    return (_CloudTime < 0.0) ? _Time.y : _CloudTime;
}

float2 CSCloudWind(float time)
{
    return _Wind.xy / max(length(_Wind.xy), 0.001) * _Wind.z * time;
}

float2 CSWeatherUV(float3 positionWS, float time)
{
    return (positionWS.xz + _CloudSeedOffset.xz + CSCloudWind(time)) / max(_WeatherWorldSize, 1000.0);
}

bool CSCloudIsRebuiltFamily()
{
#if defined(_CLOUDSKY_DEFAULT_CLOUDS)
    return true;
#elif defined(_CLOUDSKY_LAYERED_CLOUDS)
    return _CloudShape >= 6.5 && _CloudShape < 9.5;
#elif defined(_CLOUDSKY_STORM_CLOUDS)
    return _CloudShape >= 9.5 && _CloudShape < 11.5;
#else
    return false;
#endif
}

float4 CSFairWeatherMap(float3 positionWS, float time, float worldSize)
{
    float2 uv = (positionWS.xz + _CloudSeedOffset.xz + CSCloudWind(time)) / max(worldSize, 1000.0);
    float2 rotated = float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8);
    float4 broad = tex2Dlod(_WeatherTex, float4(uv, 0.0, 0.0));
    float4 secondary = tex2Dlod(_WeatherTex,
        float4(rotated * 0.617 + float2(0.37, 0.61), 0.0, 0.0));
    float layout = saturate(broad.r * 0.72 + secondary.g * 0.28);
    return float4(lerp(0.48, 1.0, layout), broad.g,
                  lerp(broad.b, secondary.b, 0.4), 1.0);
}

float4 CSWeather(float3 positionWS, float time)
{
#if defined(_CLOUDSKY_REFERENCE_CLOUDS) || defined(_CLOUDSKY_UDS_NATIVE) || defined(_CLOUDSKY_MIXED_CLOUDS) || defined(_CLOUDSKY_ANVIL)
    return 1.0;
#endif
    if (CSCloudIsRebuiltFamily())
        return 1.0;
    return CSFairWeatherMap(positionWS, time, _WeatherWorldSize);
}

float CSCloudCoverage(float weatherCoverage)
{
    float threshold = 1.0 - saturate(_Coverage);
    return saturate((weatherCoverage - threshold) / max(_Coverage, 0.001));
}

float CSCloudFairWeatherField(float3 positionWS, float4 weather, float time,
                              float mip, float detailMip, bool detailed,
                              float4 layer, float2 scales)
{
    float altitude = CSCloudAltitude(positionWS) - layer.y;
    float height = altitude / max(layer.z, 1.0);
    float coverage = saturate((weather.r - (1.0 - saturate(layer.x))) / max(layer.x, 0.001));
    if (height <= 0.0 || height >= 1.0 || coverage <= 0.001)
        return 0.0;

    float top = lerp(0.55, 1.0, _CloudDevelopment)
              * lerp(1.0, lerp(0.60, 1.12, weather.b), _WeatherVariation);
    float h = height / clamp(top, 0.1, 1.0);
    if (h >= 1.0)
        return 0.0;
    float3 wind = float3(CSCloudWind(time).x, 0.0, CSCloudWind(time).y);
    float3 relative = positionWS + _CloudSeedOffset.xyz + wind;
    float3 uv = relative / max(scales.x, 100.0);
    uv.y = altitude / (max(scales.x, 100.0) * max(_VerticalStretch, 0.25)) + 0.371;
    float2 windDirection = normalize(_Wind.xy + float2(0.00001, 0.0));
    uv.xz += windDirection * h * h * _HeightShear;
    float4 warp = tex3Dlod(_ShapeTex, float4(uv * 0.39 + float3(0.17, 0.61, 0.43),
                                           max(mip - 1.0, 0.0)));
    uv += (warp.gba - 0.5) * _Turbulence * 0.32;
    float4 shape = tex3Dlod(_ShapeTex, float4(uv, max(mip, 0.0)));
    float4 secondary = tex3Dlod(_ShapeTex,
        float4(uv.zxy * 1.617 + float3(0.31, 0.73, 0.19), max(mip + 0.694, 0.0)));
    float roundField = dot(shape.gba, float3(0.57, 0.30, 0.13));
    float skeleton = lerp(shape.r, roundField, _BillowStrength);
    skeleton += (secondary.g - 0.5) * _ShapeErosion * 0.28;
    float crown = smoothstep(0.18, 1.0, h);
    float threshold = lerp(0.66, 0.28, coverage) + crown * 0.30;
    float3 billowUV = relative / max(_BillowScale, 100.0);
    billowUV.y = altitude / (max(_BillowScale, 100.0) * max(_VerticalStretch, 0.25)) + 0.713;
    billowUV += (shape.gba - 0.5) * _Turbulence * 0.4;
    float4 billows = tex3Dlod(_DetailTex, float4(billowUV,
        max(mip + log2(max(scales.x, 100.0) * _DetailResolution
            / max(_ShapeResolution * _BillowScale, 1.0)), 0.0)));
    // Remap the 3D field itself; weather never becomes an opaque horizontal slab.
    float potential = skeleton - threshold;
    potential -= (1.0 - billows.r) * _ShapeErosion * 0.30
               * lerp(0.45, 1.0, smoothstep(0.0, 0.25, h));
    float density = saturate(potential / max(_CloudEdgeWidth, 0.01));
    float bottom = smoothstep(0.0, max(_BaseSoftness, 0.005), h);
    float topFade = 1.0 - smoothstep(1.0 - max(_TopSoftness, 0.02), 1.0, h);
    float floorVariation = lerp(1.0, smoothstep(0.0, 0.13, h), _BottomFlattening);
    density *= bottom * topFade;
    if (density <= 0.0)
        return 0.0;

    if (detailed && _DetailStrength > 0.001)
    {
        float3 detailUV = (positionWS + _CloudSeedOffset.xyz + wind * 1.17
                        + float3(0.0, time * _Wind.w, 0.0)) / max(scales.y, 25.0);
        detailUV += (shape.gba - 0.5) * _Turbulence * 0.2;
        float4 detail = tex3Dlod(_DetailTex, float4(detailUV, max(detailMip, 0.0)));
        float roundErosion = dot(detail.rgb, float3(0.68, 0.24, 0.08));
        float erosion = lerp(1.0 - roundErosion, roundErosion,
                             _WispyStrength * smoothstep(0.35, 0.95, h));
        float boundary = 1.0 - smoothstep(0.08, 0.30, potential);
        float amount = erosion * _DetailStrength * 0.20 * boundary
                     * lerp(0.28, 1.0, floorVariation);
        potential -= amount;
        density = saturate(potential / max(_CloudEdgeWidth, 0.01)) * bottom * topFade;
    }
    return density * layer.w;
}

float CSCloudFairWeatherDensity(float3 positionWS, float4 weather, float time,
                                float mip, float detailMip, bool detailed)
{
    return CSCloudFairWeatherField(positionWS, weather, time, mip, detailMip, detailed,
        float4(_Coverage, _CloudBase, _CloudThickness, _Density), float2(_BaseScale, _DetailScale));
}

#if defined(_CLOUDSKY_REFERENCE_CLOUDS)
#include "CloudSkyReferenceClouds.cginc"
#endif

#if defined(_CLOUDSKY_MIXED_CLOUDS)
#define _CLOUDSKY_LAYERED_CLOUDS
#define _CLOUDSKY_STORM_CLOUDS
#define _CLOUDSKY_DEFAULT_CLOUDS
#define _CLOUDSKY_DETAIL_WARP
#define _CLOUDSKY_MEDIUM_RECESS
#endif
#include "CloudSkyCloudFamilies.cginc"

#if defined(_CLOUDSKY_UDS_NATIVE) || defined(_CLOUDSKY_MIXED_CLOUDS) || defined(_CLOUDSKY_ANVIL)
#include "CloudSkyUdsDensity.cginc"
#endif

#if defined(_CLOUDSKY_ANVIL)
#include "CloudSkyAnvil.cginc"
#endif

bool CSCloudCombinedRange(float3 originWS, float3 direction,
                          out float startDistance, out float endDistance)
{
    float bottom = _CloudBase;
    float top = _CloudBase + _CloudThickness;
#if defined(_CLOUDSKY_UDS_NATIVE) || defined(_CLOUDSKY_MIXED_CLOUDS) || defined(_CLOUDSKY_ANVIL)
    top = max(top, NnkGetTotalShellTopAltitude());
#endif
#if defined(_CLOUDSKY_REFERENCE_CLOUDS) && defined(_CLOUDSKY_REFERENCE_ART)
    if (_ReferenceFairWeather.x > 0.0 && _ReferenceFairWeather.w > 0.0)
    {
        bottom = min(bottom, _ReferenceFairWeather.y);
        top = max(top, _ReferenceFairWeather.y + _ReferenceFairWeather.z);
    }
#endif
#if defined(_CLOUDSKY_ANVIL)
    startDistance = endDistance = 0.0;
    bool ordinary = CSAnvilUsesUds()
        && CSCloudLayerRange(originWS, direction, bottom, top, startDistance, endDistance);
    float anvilStart, anvilEnd;
    if (!CSAnvilRange(originWS, direction, anvilStart, anvilEnd))
    {
        if (!ordinary) startDistance = endDistance = 0.0;
        return ordinary;
    }
    startDistance = ordinary ? min(startDistance, anvilStart) : anvilStart;
    endDistance = ordinary ? max(endDistance, anvilEnd) : anvilEnd;
    return true;
#else
    return CSCloudLayerRange(originWS, direction, bottom, top, startDistance, endDistance);
#endif
}

float CSCloudDensityKnownWeather(float3 positionWS, float4 weather, float time,
                                float mip, float detailMip, bool detailed)
{
#if defined(_CLOUDSKY_CLOUD_BODY)
    return CSCloudBodyDensityAt(positionWS, mip);
#elif defined(_CLOUDSKY_ANVIL)
    float density = CSAnvilDensity(positionWS);
    [branch] if (CSAnvilUsesUds())
        density = max(density, CSUdsNativeDensity(positionWS, time));
    return density;
#elif defined(_CLOUDSKY_UDS_NATIVE)
    return CSUdsNativeDensity(positionWS, time);
#elif defined(_CLOUDSKY_REFERENCE_CLOUDS)
#if defined(_CLOUDSKY_REFERENCE_ART)
    return max(CSReferenceCloudDensity(positionWS, time, mip, detailMip, detailed),
        CSReferenceFairWeatherDensity(positionWS, time, mip, detailMip, detailed));
#else
    return CSReferenceCloudDensity(positionWS, time, mip, detailMip, detailed);
#endif
#elif defined(_CLOUDSKY_MIXED_CLOUDS)
    int mask = (int)_CloudShapeMask;
    float combined = 0.0;
    [branch] if ((mask & 1) != 0)
    {
        float4 fairWeather = CSFairWeatherMap(positionWS, time, _WeatherWorldSize);
        float density = CSCloudFairWeatherDensity(positionWS, fairWeather, time, mip, detailMip, detailed);
        combined = CSCloudRefineFairWeather(density, positionWS, time, detailMip);
    }
    [loop] for (int family = 7; family <= 9; family++)
    {
        [branch] if ((mask & (1 << (family - 6))) != 0)
            combined = max(combined, CSCloudLayeredFamilyDensity(positionWS, weather, time, mip,
                detailMip, detailed, (float)family));
    }
    [loop] for (int stormFamily = 10; stormFamily <= 11; stormFamily++)
    {
        [branch] if ((mask & (1 << (stormFamily - 6))) != 0)
            combined = max(combined, CSCloudStormFamilyDensity(positionWS, weather, time, mip,
                detailMip, detailed, (float)stormFamily));
    }
    [branch] if ((mask & 64) != 0)
        combined = max(combined, CSCloudDefaultFieldDensity(positionWS, time, mip, detailMip, detailed));
    [branch] if ((mask & 128) != 0 && NnkHasAnyActiveClouds())
        combined = max(combined, CSUdsNativeDensity(positionWS, time));
    return combined;
#elif defined(_CLOUDSKY_DEFAULT_CLOUDS)
    return CSCloudDefaultFieldDensity(positionWS, time, mip, detailMip, detailed);
#else
#if defined(_CLOUDSKY_LAYERED_CLOUDS)
    if (CSCloudIsRebuiltFamily())
        return CSCloudLayeredFamilyDensity(positionWS, weather, time, mip, detailMip, detailed, _CloudShape);
#elif defined(_CLOUDSKY_STORM_CLOUDS)
    if (CSCloudIsRebuiltFamily())
        return CSCloudStormFamilyDensity(positionWS, weather, time, mip, detailMip, detailed, _CloudShape);
#endif
    // Removed/unknown low-cloud values have a single safe compatibility fallback.
    float density = CSCloudFairWeatherDensity(positionWS, weather, time, mip, detailMip, detailed);
    return CSCloudRefineFairWeather(density, positionWS, time, detailMip);
#endif
}

float CSCloudDensity(float3 positionWS, float time, float mip, bool detailed)
{
#if defined(_CLOUDSKY_CLOUD_BODY)
    return CSCloudBodyDensityAt(positionWS, mip);
#else
#if defined(_CLOUDSKY_REFERENCE_CLOUDS)
    float detailMip = mip + log2(max(_BaseScale, 100.0) * _ReferenceDetailResolution
                             / (max(_DetailScale, 25.0) * max(_ReferenceShapeResolution, 1.0)));
#else
    float detailMip = mip + log2(max(_BaseScale, 100.0) * _DetailResolution
                             / (max(_DetailScale, 25.0) * max(_ShapeResolution, 1.0)));
#endif
    return CSCloudDensityKnownWeather(positionWS, CSWeather(positionWS, time),
                                     time, mip, detailMip, detailed);
#endif
}

float CSCloudPhase(float cosine, float eccentricity)
{
    float g = clamp(eccentricity, -0.95, 0.95);
    return (1.0 - g * g)
        / (4.0 * CS_CLOUD_PI * pow(max(1.0 + g * g - 2.0 * g * cosine, 0.001), 1.5));
}

float CSCloudSunOpticalDepth(float3 positionWS, float3 sunDirection, float time,
                            int lightSteps, float mip, float depthLimit = 18.0)
{
    float startDistance;
    float endDistance;
#if defined(_CLOUDSKY_CLOUD_BODY)
    if (!CSCloudBodyRange(positionWS, sunDirection, 1e20, startDistance, endDistance))
        return 0.0;
    float extent = endDistance - startDistance;
#else
    if (!CSCloudCombinedRange(positionWS, sunDirection, startDistance, endDistance))
        return 0.0;
    float extent = min(endDistance, 12000.0);
#endif
    int steps = clamp(lightSteps, 2, 24);
    float denom = max(exp2((float)steps) - 1.0, 1.0);
    float stepWidth = max(extent / denom, 5.0);
    float marched = 0.0;
    float opticalDepth = 0.0;
    [loop]
    for (int j = 0; j < 24; j++)
    {
        if (j >= steps || marched >= extent)
            break;
        float dist = marched + stepWidth * 0.5;
#if defined(_CLOUDSKY_CLOUD_BODY)
        float3 samplePosition = positionWS + sunDirection * (startDistance + dist);
#else
        float3 samplePosition = positionWS + sunDirection * dist;
#endif
        float density = CSCloudDensity(samplePosition, time, mip + j * 0.45, j < 2);
        opticalDepth += max(density * _Extinction, 0.0) * stepWidth;
        if (opticalDepth > depthLimit)
            break;
        marched += stepWidth;
        stepWidth *= 2.0;
    }
    return opticalDepth;
}

// Shared physically monotonic sky ambient + directional sunset/twilight/night sky-dye helper for unified hp_phi_fwd lighting.
// Vertically separates zenith sky light (cloud crowns dyed cobalt/cerulean/starlight) from lower horizon/canopy glow
// (cloud bellies & sun-facing rims dyed crimson/amber) so complementary blue + orange never cancel into neutral cement gray!
float3 CSCloudEvaluateSkyGroundAmbient(float3 viewDirection, float3 lightDirection, float3 lightColor,
                                       float3 ambientTop, float3 ambientSunHorizon, float3 ambientBottom,
                                       float extinctionSum, float hEff, float localSigma = 0.005)
{
    float upwardAO = exp(-extinctionSum * max(lightDirection.y, 0.06) * 0.18);
    float daySkyAO = lerp(0.72, 1.0, smoothstep(0.0, 0.68, hEff)) * lerp(0.72, 1.0, upwardAO);

    float twilight = 1.0 - smoothstep(-0.02, 0.22, lightDirection.y);
    // Vertical cloud-column + local core density occlusion during twilight & night:
    // Cloud crowns drink in deep indigo/cerulean/starlight sky color while dense interiors retain sculpted 3D shadow depth!
    float coreSelfOcc = lerp(0.46, 1.0, exp(-localSigma * 42.0));
    float twilightZenithVis = lerp(0.16, 1.08, smoothstep(0.06, 0.86, hEff))
        * lerp(0.68, 1.0, exp(-extinctionSum * 0.08)) * coreSelfOcc;
    float skyAO = lerp(daySkyAO, twilightZenithVis, twilight);

    float3 neutralTop = dot(ambientTop, float3(0.2126, 0.7152, 0.0722)).xxx;
#if defined(_CLOUDSKY_UDS_NATIVE)
    float blueShadow = NnkGetSkyBlueShadowTint();
#else
    float blueShadow = 0.28;
#endif
    float minDesat = lerp(0.26, 0.06, blueShadow);
    float maxDesat = lerp(0.74, 0.14, blueShadow);
    float baseDesat = lerp(maxDesat, minDesat, upwardAO * smoothstep(0.0, 0.65, hEff));
    float desatAmt = baseDesat * (1.0 - twilight);
    float3 cloudTopAmb = lerp(ambientTop, neutralTop, desatAmt) * lerp(1.0, 1.18, blueShadow * (1.0 - twilight));

    float2 viewXZ = viewDirection.xz;
    float2 lightXZ = lightDirection.xz;
    float viewXZLen = length(viewXZ);
    float lightXZLen = length(lightXZ);
    float horizCos = (viewXZLen > 1e-4 && lightXZLen > 1e-4)
        ? dot(viewXZ / viewXZLen, lightXZ / lightXZLen)
        : 0.0;
    float sunSideWeight = smoothstep(-0.35, 0.82, horizCos);
    float clarityCoolMode = saturate((_TwilightBlueClarity - 0.55) / 0.45);
    // Physically honor hemisphere solid angle: once the sun sinks past -3 deg (Blue Hour), the narrow <1.5 deg horizon
    // sliver subtends <2% of the sky hemisphere, so overhead clouds are lit >92% by the cobalt sky dome (never muddy brown!).
    float depressionGate = smoothstep(-0.056, -0.012, lightDirection.y);
    float warmHorizonSolidAngle = lerp(1.0 - clarityCoolMode * 0.94, 1.0, smoothstep(-0.048, -0.008, lightDirection.y))
        * depressionGate;
    float3 directionalHorizon = lerp(ambientBottom, ambientSunHorizon, lerp(0.32, 1.0, twilight) * sunSideWeight * warmHorizonSolidAngle);

    float3 groundAlbedo = lerp(saturate(_GroundColor.rgb), lerp(float3(0.28, 0.30, 0.32), saturate(_GroundColor.rgb), 0.50), 1.0 - twilight);
    float3 groundBounce = (lightColor * (saturate(lightDirection.y) * 0.16) + lerp(neutralTop, ambientTop, twilight) * 0.68) * groundAlbedo;
    float topLuma = max(dot(cloudTopAmb, float3(0.2126, 0.7152, 0.0722)), 1e-6);
    float botLuma = max(dot(directionalHorizon, float3(0.2126, 0.7152, 0.0722)), 1e-6);
    float dayClamp = smoothstep(0.06, 0.32, lightDirection.y);
    float maxHorizRatio = lerp(0.58, 1.75, warmHorizonSolidAngle);
    float duskCap = min(1.0, (topLuma * maxHorizRatio) / max(botLuma, 1e-6));
    float capScale = lerp(duskCap, min(1.0, (topLuma * 0.76) / botLuma), dayClamp);
    float3 clampedHorizon = directionalHorizon * capScale;
    float3 cloudBotAmb = lerp(groundBounce, clampedHorizon, lerp(lerp(0.28, 0.80, warmHorizonSolidAngle), 0.34, dayClamp));

    // Subtle cool sky-dome translucency lift on wispy edges (true pixel-local afterglow/blue-sky rim transmission is handled
    // physically via Delta-Eddington transportTransmittance - transmittance against the actual backdrop behind each pixel!):
    float wispSkyLift = twilight * exp(-localSigma * 65.0) * 0.22;

    float dayDownAO = lerp(0.36, 0.64, 1.0 - smoothstep(0.0, 0.68, hEff));
    float twilightDownAO = lerp(0.92, 0.10, smoothstep(0.02, 0.52, hEff)) * coreSelfOcc;
    float downAO = lerp(dayDownAO, twilightDownAO, twilight);
    return _AmbientIntensity * (cloudTopAmb * (0.90 * skyAO + wispSkyLift) + cloudBotAmb * (0.42 * downAO));
}

float3 CSCloudCompressDirectShoulder(float3 directLuminance, float3 lightColor)
{
    float lightLuma = dot(lightColor, float3(0.2126, 0.7152, 0.0722));
    if (lightLuma <= 1e-5)
        return directLuminance;
    float dirScale = dot(directLuminance, float3(0.2126, 0.7152, 0.0722)) / lightLuma;
    float compressed = dirScale / (1.0 + max(dirScale - 0.55, 0.0) * 0.65);
    return directLuminance * ((dirScale > 1e-5) ? (compressed / dirScale) : 1.0);
}

// ============================================================================
// Unified Single-Engine hp_phi_fwd Cloud Scattering (non-UDS fallback path)
//   Uses the exact same geometric cone march + RTE diffusion Green's function
//   as NNK-Cloud V11 — zero legacy multi-scattering mode soup.
// ============================================================================
float3 CSCloudLighting(float3 positionWS, float3 viewDirection, float3 sunDirection,
                       float3 sunColor, float3 ambientTop, float3 ambientSunHorizon, float3 ambientBottom,
                       float time, float mip, float localDensity, int lightSteps)
{
    sunColor *= CloudSkySunTransmittanceAtPosition(positionWS, sunDirection, _AtmosphereAltitude);
    bool hasSunFlux = dot(sunColor, float3(1.0, 1.0, 1.0)) > 1e-6;

    float startDistance, endDistance;
    float reach = 0.0;
#if defined(_CLOUDSKY_CLOUD_BODY)
    if (hasSunFlux && CSCloudBodyRange(positionWS, sunDirection, 1e20, startDistance, endDistance))
        reach = min(endDistance - startDistance, 6000.0);
    float height = saturate(CSCloudBodyUV(positionWS).y);
#else
    if (hasSunFlux && CSCloudCombinedRange(positionWS, sunDirection, startDistance, endDistance))
        reach = min(endDistance, 6000.0);
    float height = saturate((CSCloudAltitude(positionWS) - _CloudBase) / max(_CloudThickness, 1.0));
#endif

    int steps = clamp(lightSteps, 4, 24);
    float denom = max(exp2((float)steps) - 1.0, 1.0);
    float stepWidth = max(reach / denom, 5.0);
    float extinctionSum = 0.0;
    float kappaODSum = 0.0;
    float T_cum = 1.0;
    float phiFwd = 0.0;
    float marched = 0.0;

    if (reach > 1.0)
    {
        [loop]
        for (int j = 0; j < 24; ++j)
        {
            if (j >= steps || marched >= reach)
                break;
            float dist = marched + stepWidth * 0.5;
        #if defined(_CLOUDSKY_CLOUD_BODY)
            float3 samplePos = positionWS + sunDirection * (startDistance + dist);
        #else
            float3 samplePos = positionWS + sunDirection * dist;
        #endif
            float sigma_t = max(CSCloudDensity(samplePos, time, mip + j * 0.45, j < 3) * _Extinction, 0.0);
            if (sigma_t > 1e-6)
            {
                float localOD = sigma_t * stepWidth;
                float qSrc = (sigma_t * 0.999) * stepWidth;
                float kappaStep = localOD * 0.054772256;
                float perSrcExp = exp(-(kappaODSum + kappaStep * 0.5));
                float msBuild = 1.0 - exp(-(extinctionSum + localOD * 0.5) * 0.28);
                float invR = rcp(max(dist, max(stepWidth, 10.0)));

                phiFwd += T_cum * qSrc * sigma_t * msBuild * perSrcExp * invR;
                extinctionSum += localOD;
                kappaODSum += kappaStep;
                T_cum *= exp(-localOD * 0.001);
            }
            marched += stepWidth;
            stepWidth *= 2.0;
        }
    }

    float cBottom = 1.0 - exp(-height / 0.22 * 1.20);
    float cTop = saturate(sunDirection.y * 1.8 + 0.35);
    float macroShadow = lerp(0.22, 1.0, exp(-extinctionSum * 0.035));
    float totalDiffRegime = 1.0 - exp(-extinctionSum * 0.35);
    float phiRaw = phiFwd * cTop * cBottom * macroShadow * totalDiffRegime * 135.0 * 0.62;
    float phiMapped = (1.0 - exp(-phiRaw * 0.62)) / 0.62;
    float wispIsoGate = pow(saturate(1.0 - exp(-max(localDensity * _Extinction, 0.0) * 35.0)), 0.65);
    float3 phiLuminance = sunColor * (phiMapped * 0.44
                        * saturate(0.35 + 0.65 * saturate(sunDirection.y * 4.5 + 0.30))
                        * lerp(0.35, 1.0, wispIsoGate));

    float cosine = dot(viewDirection, sunDirection);
    float3 directLuminance = 0.0;
    float attenuation = 1.0;
    float contribution = 1.0;
    float eccentricityScale = 1.0;
    [unroll]
    for (int order = 0; order < 3; ++order)
    {
        float phase = 0.85 * CSCloudPhase(cosine, _ForwardScattering * eccentricityScale)
                    + 0.15 * CSCloudPhase(cosine, -_BackwardScattering * eccentricityScale);
        directLuminance += sunColor * exp(-extinctionSum * attenuation) * phase * contribution;
        attenuation *= 0.42;
        contribution *= _MultipleScattering;
        eccentricityScale *= 0.5;
    }
    directLuminance = CSCloudCompressDirectShoulder(directLuminance, sunColor);

    float3 ambientLuminance = CSCloudEvaluateSkyGroundAmbient(viewDirection, sunDirection, sunColor,
        ambientTop, ambientSunHorizon, ambientBottom, extinctionSum, height);

    return max((directLuminance + phiLuminance + ambientLuminance) * _CloudTint.rgb, 0.0);
}

#if defined(_CLOUDSKY_UDS_NATIVE)
// ============================================================================
// NNK-Cloud Unified Pure HPVolumeCloud (hp_phi_fwd) Scattering Engine
//   - Single-pass geometric cone light march (r = 2.0, w0 >= 5m, reach <= 6..8.5km)
//   - Near steps (j < 5) sample full 3D cauliflower for genuine volumetric self-shadows
//   - Exact RTE diffusion Green's function (omega_0 = 0.999, T_abs = exp(-0.001*tau), kappa = 0.05477*sigma)
//   - Central-difference FormationVolume.R crown normal C_top & 2026-07 nonlinear thickness C_bottom
//   - Strict energy-conserving water-droplet albedo (zero Beer-Powder or thin-edge soot borders!)
// ============================================================================
float3 NnkEvaluatePhiFwdLighting(
    float3 positionWS, float3 viewDirection, float3 lightDirection,
    float3 lightColor, float3 ambientTop, float3 ambientSunHorizon, float3 ambientBottom,
    float time, float localSigma, float stepLen,
    float4 consDay, float4 consCB, float cbWeight, int lightSteps,
    float viewDist, float alt)
{
    lightColor *= CloudSkySunTransmittanceAtPosition(positionWS, lightDirection, _AtmosphereAltitude);
    bool hasDirectLight = dot(lightColor, float3(1.0, 1.0, 1.0)) > 1e-6;

    float botAlt = _CloudBase;
    bool hasCB = (_NnkCbGeo.x > 0.002);
    float topAlt = NnkGetTotalShellTopAltitude();

    float lStart, lEnd;
    float reach = 0.0;
    if (hasDirectLight && CSCloudCombinedRange(positionWS, lightDirection, lStart, lEnd))
        reach = min(lEnd, hasCB ? 10500.0 : 6000.0);

    int steps = clamp(lightSteps, 4, 24);
    const float coneRatio = 2.0;
    float denom = max(exp2((float)steps) - 1.0, 1.0);
    float stepWidth = max(reach * (coneRatio - 1.0) / denom, 5.0);

    float bottomSmooth = max(_NnkPrecision.x, 0.02);
    float phiIntensity = max(_NnkPhiFwdParams.x, 0.0);
    float msBuildScale = max(_NnkPhiFwdParams.y, 0.02);
    float phiCompress = max(_NnkPhiFwdParams.w, 0.0);
    float depthBias = _NnkPhiFwdOptics.x;
    float depthPow = max(_NnkPhiFwdOptics.y, 0.0);
    float edgeODScale = max(_NnkPhiFwdOptics.z, 0.005);
    float edgeCurvePow = max(_NnkPhiFwdOptics.w, 0.1);

    // Local height inside each cloud structure:
    // - Daily 1.1km cumulus: consDay.y (0 on pullK-lifted base -> 1 at crown)
    // - Supercell CB: consCB.y in convective tower, and local anvil-slab height
    //   (0 on flat anvil underside at hCB~0.55 -> 1 on sunlit anvil top) in overhanging wing.
    float hAnvilLocal = saturate((consCB.y - 0.54) / 0.32);
    float hCbLocal = lerp(consCB.y, min(consCB.y, lerp(0.22, 1.0, hAnvilLocal)), consCB.z * 0.80);
    float hLight = lerp(consDay.y, hCbLocal, cbWeight);

    // Evaluate true directional crown/tower boundary confidence C_top from each cloud's OWN envelope.
    float cTop = 1.0;
    if (hasDirectLight && cbWeight < 0.99)
    {
        int phiMainMode = NnkGetMainCloudMode();
        bool hasScHere = (phiMainMode == 1);
        if (phiMainMode == 2)
        {
            float hybUdsTmp, hybScTmp;
            NnkUnpackHybridConsDay(consDay, hybUdsTmp, hybScTmp);
            hasScHere = (hybScTmp > 0.001);
        }
        cTop = NnkEvaluateBoundaryLight(positionWS, alt, hasScHere, lightDirection, time, viewDist);
    }
    if (hasDirectLight && cbWeight > 0.01)
    {
        float cTopCB = NnkEvaluateCbBoundaryLight(positionWS, consCB.x, lightDirection, time);
        cTop = lerp(cTop, cTopCB, cbWeight);
    }

    // 2026-07 HPVolumeCloud nonlinear column-thickness scaled bottom incidence confidence (C_bottom).
    // Keep hSoft >= 1.6 * bottomSmooth even at outer cloud rims so thin overhead cloud edges never get an artificial white phi_fwd halo.
    float colThickness = max(saturate(0.42 + consDay.x * 0.95 + consDay.z * 0.12), cbWeight * 0.85);
    float hSoft = max(bottomSmooth * lerp(1.6, 3.8, colThickness), 0.06);
    float cBottomRaw = (depthPow > 0.001)
        ? (1.0 - exp(-max(hLight + depthBias, 0.0) / hSoft * depthPow))
        : 1.0;
    float overcastSheet = saturate(_UdsMacro.z + saturate((consDay.z - 1.85) * 0.85)) * (1.0 - cbWeight);
    float cBottom = lerp(lerp(0.0, 0.24, overcastSheet), 1.0, cBottomRaw);
    // Wire UI "风暴底座压暗" (CbBottomOcclusion = _NnkCbLook.y) to rain-free storm base & anvil underside.
    float cbStormBaseMask = cbWeight * max(1.0 - smoothstep(0.02, 0.30, consCB.y),
                                           consCB.z * (1.0 - smoothstep(0.0, 0.30, hAnvilLocal)) * 0.45);
    float cbOcc = saturate(_NnkCbLook.y) * cbStormBaseMask;
    cBottom *= (1.0 - cbOcc * 0.38);
    float srcConfidence = cTop * cBottom;

    float extinctionSum = 0.0;
    float kappaODSum = 0.0;
    float T_cum = 1.0;
    float phiFwd = 0.0;
    float marched = 0.0;

    if (reach > 1.0)
    {
        [loop]
        for (int j = 0; j < 24; ++j)
        {
            if (j >= steps || marched >= reach)
                break;
            float dist = marched + stepWidth * 0.5;
            float3 samplePos = positionWS + lightDirection * dist;
            float sAlt = CSCloudAltitude(samplePos);

            if (sAlt > botAlt && sAlt < topAlt)
            {
                float4 lConsDay = NnkSampleConservativeDensity(samplePos, sAlt, time);
                float4 lConsCB = NnkSampleArtisticAnvilConservative(samplePos, sAlt, time);
                if (lConsDay.x > 0.001 || lConsCB.x > 0.001)
                {
                    bool useFineShadow = (j < 4) && (viewDist < 10000.0) && (_VRChatMirrorMode < 0.5);
                    float sigma_t = NnkSampleLightMarchSigma(samplePos, sAlt, lConsDay, lConsCB, time, useFineShadow, viewDist);
                    if (sigma_t > 1e-6)
                    {
                        float localOD = sigma_t * stepWidth;
                        float qSrc = (sigma_t * 0.999) * stepWidth;
                        float invD = sigma_t;
                        float kappaStep = localOD * 0.054772256;
                        float perSrcExp = exp(-(kappaODSum + kappaStep * 0.5));
                        float msBuild = 1.0 - exp(-(extinctionSum + localOD * 0.5) * msBuildScale);
                        float invR = rcp(max(dist, max(stepWidth, 10.0)));

                        phiFwd += T_cum * qSrc * invD * msBuild * perSrcExp * invR;

                        extinctionSum += localOD;
                        kappaODSum += kappaStep;
                        T_cum *= exp(-localOD * 0.001);
                    }
                }
            }
            marched += stepWidth;
            stepWidth *= coneRatio;
        }
    }
    // Bounded macro-column shadow attenuation (1.0 on sunlit crowns -> 0.24..0.44 floor in deep shadow
    // so 3D lateral diffusion & sky-blue shadow bounce stay airy!) + thin-rim regime gate (tau >> 1):
    float shadowFloor = lerp(0.24, 0.44, NnkGetSkyBlueShadowTint());
    float macroShadow = lerp(shadowFloor, 1.0, exp(-extinctionSum * 0.032));
    float totalDiffRegime = 1.0 - exp(-extinctionSum * 0.38);
    phiFwd *= srcConfidence * macroShadow * totalDiffRegime;

    // 1. Pure Hillaire (2020) 3-octave dual-lobe HG directional in-scattering (zero Beer-Powder dark-rim border!)
    float cosine = dot(viewDirection, lightDirection);
    float3 directLuminance = 0.0;
    float attenuation = 1.0;
    float contribution = 1.0;
    float eccentricityScale = 1.0;
    [unroll]
    for (int order = 0; order < 3; ++order)
    {
        float phase = 0.85 * CSCloudPhase(cosine, _ForwardScattering * eccentricityScale)
                    + 0.15 * CSCloudPhase(cosine, -_BackwardScattering * eccentricityScale);
        directLuminance += lightColor * exp(-extinctionSum * attenuation) * phase * contribution;
        attenuation *= 0.42;
        contribution *= _MultipleScattering;
        eccentricityScale *= 0.5;
    }
    // Smooth shoulder compression on extreme direct-into-sun forward peaks (preserves hue, prevents wide white blowouts)
    directLuminance = CSCloudCompressDirectShoulder(directLuminance, lightColor);

    // 2. Additive hp_phi_fwd isotropic diffuse luminance (100% unified across 1.1km cumulus & 7.6km Supercell CB!)
    float3 phiLuminance = 0.0;
    if (phiIntensity > 0.0001)
    {
        const float effGain = 140.0;
        const float isoRadianceScale = 0.46;
        float phiRaw = phiFwd * effGain * phiIntensity;
        float phiMapped = (phiCompress > 0.0001)
            ? (1.0 - exp(-phiRaw * phiCompress)) / phiCompress
            : phiRaw;
        float scatterOD = localSigma * 0.999 * max(stepLen, 1.0);
        float wispIsoGate = pow(saturate(1.0 - exp(-scatterOD / max(edgeODScale * 0.35, 0.005))), edgeCurvePow);
        phiLuminance = lightColor * (phiMapped * isoRadianceScale
                     * saturate(0.35 + 0.65 * saturate(lightDirection.y * 4.5 + 0.30))
                     * lerp(0.35, 1.0, wispIsoGate));
    }

    // 3. Monotonic sky ambient + directional sunset/twilight horizon bounce (with storm-base precipitation occlusion on CB)
    float3 ambientLuminance = CSCloudEvaluateSkyGroundAmbient(viewDirection, lightDirection, lightColor,
        ambientTop, ambientSunHorizon, ambientBottom, extinctionSum, hLight, localSigma);
    ambientLuminance *= (1.0 - cbOcc * 0.22);

    float3 total = directLuminance + phiLuminance + ambientLuminance;
    return max(total * _CloudTint.rgb, 0.0);
}
#endif

struct CSCloudNightEnvironment
{
    float3 emission;
    float3 dominantDirection;
    float3 upper;
    float3 lower;
};

CSCloudNightEnvironment CSCloudReadNightEnvironment(float3 viewDirection, float sunHeight, float row)
{
    CSCloudNightEnvironment result;
    // Strict Civil-Twilight isolation: never inject constant _NightCloudAmbient during dusk, fire-clouds, or Blue Hour (sun > -6 deg),
    // where real sky/afterglow ambient and _TwilightAutoExposure govern cloud color.
    float deepAstronomicalNight = 1.0 - smoothstep(-0.19, -0.105, sunHeight);
    float night = 1.0 - smoothstep(-0.12, -0.02, sunHeight);
    float starActiveDamp = (_StarsEnabled > 0.5 || _GalaxyEnabled > 0.5) ? 0.18 : 0.45;
    result.upper = max(_NightCloudTopColor.rgb, 0.0) * max(_NightCloudAmbient, 0.0) * deepAstronomicalNight * starActiveDamp;
    result.lower = max(_NightCloudBottomColor.rgb, 0.0) * max(_CloudLightPollution, 0.0) * deepAstronomicalNight;
    result.emission = 0.0;
    result.dominantDirection = float3(0.0, 1.0, 0.0);
    if (_NightCloudLightValid > 0.5 && night > 0.0)
    {
        float3 mean = tex2Dlod(_NightCloudLightLUT, float4(0.125, row, 0, 0)).rgb;
        float3 mx = tex2Dlod(_NightCloudLightLUT, float4(0.375, row, 0, 0)).rgb;
        float3 my = tex2Dlod(_NightCloudLightLUT, float4(0.625, row, 0, 0)).rgb;
        float3 mz = tex2Dlod(_NightCloudLightLUT, float4(0.875, row, 0, 0)).rgb;
        // Upper-hemisphere mean / 2 is the full-sphere isotropic phase integral.
        // A broad g=0.2 first-order lobe retains color and source direction.
        result.emission = max(0.5 * (mean + 0.6 *
            (viewDirection.x * mx + viewDirection.y * my + viewDirection.z * mz)), 0.0) * night;
        float3 weights = float3(0.2126, 0.7152, 0.0722);
        float3 moment = float3(dot(mx, weights), dot(my, weights), dot(mz, weights));
        if (dot(moment, moment) > 1e-14)
            result.dominantDirection = normalize(moment);
    }
    return result;
}

float CSCloudEnvironmentVisibility(float opticalDepth)
{
    // Broad-source penetration, kept separate from direct sun/moon shadows.
    return lerp(exp(-opticalDepth), exp(-opticalDepth * 0.22),
        saturate(_MultipleScattering));
}

float3 CSCloudNightLighting(float3 positionWS, float time, float mip, int lightSteps,
                            CSCloudNightEnvironment environment)
{
    float3 illumination = 0.0;
    int steps = min(lightSteps, 4);
    // Keep one shadow-march call site instead of duplicating the density tree per source.
    [loop] for (int sourceIndex = 0; sourceIndex < 3; ++sourceIndex)
    {
        float3 source = environment.upper;
        float3 lightDirection = float3(0, 1, 0);
        if (sourceIndex == 1)
        {
            source = environment.lower;
            lightDirection = float3(0, -1, 0);
        }
        else if (sourceIndex == 2)
        {
            source = environment.emission;
            lightDirection = environment.dominantDirection;
        }
        if (any(source > 0.0))
        {
            float depth = CSCloudSunOpticalDepth(positionWS, lightDirection, time, steps, mip);
            float visibility = CSCloudEnvironmentVisibility(depth);
            if (sourceIndex < 2)
                illumination += source * visibility * 0.75;
            else
                illumination += source * visibility;
        }
    }
    return max(illumination * _CloudTint.rgb, 0.0);
}

CSCloudResult CSCloudTraceSceneWithHorizon(float3 originWS, float3 direction, float3 sunDirection,
                               float3 sunColor, float3 ambientTop, float3 ambientSunHorizon, float3 ambientBottom,
                               float rayFootprint, float jitter,
                               float3 moonDirection, float3 moonColor,
                               float3 moonAmbientTop, float3 moonAmbientSunHorizon, float3 moonAmbientBottom,
                               float sceneMaxDistance)
{
    CSCloudResult result;
    result.radiance = 0.0;
    result.transmittance = 1.0;
    result.transportTransmittance = 1.0;
    result.meanDistance = 0.0;
    result.iterations = 0.0;
    result.debugInfo = 0.0;
    result.debugAnvil = 0.0;
#if defined(CLOUDSKY_AUTHORED_CLOUD_SELECTION) && !defined(_CLOUDSKY_CLOUD_BODY) && !defined(_CLOUDSKY_REFERENCE_CLOUDS) && !defined(_CLOUDSKY_ANVIL)
    if (_CloudShapeMask == 0.0)
        return result;
#endif
#if defined(_CLOUDSKY_CLOUD_BODY)
    if (_CloudBodyDensity <= 0.00001 || _Density <= 0.00001)
#elif defined(_CLOUDSKY_ANVIL)
    if (_AnvilDensity <= 0.00001 && !CSAnvilUsesUds())
#elif defined(_CLOUDSKY_UDS_NATIVE)
    if (!NnkHasAnyActiveClouds())
#elif defined(_CLOUDSKY_REFERENCE_CLOUDS)
    if (max(max(max(_ReferenceCoverage.r, _ReferenceCoverage.g),
            max(_ReferenceCoverage.b, _ReferenceCoverage.a)), _ReferenceFairWeather.x) <= 0.00001
        || _Coverage <= 0.00001 || _Density <= 0.00001)
#elif defined(_CLOUDSKY_MIXED_CLOUDS)
    if ((_Coverage <= 0.00001 || _Density <= 0.00001) && (((int)_CloudShapeMask & 128) == 0 || !NnkHasAnyActiveClouds()))
#else
    if (_Coverage <= 0.00001 || _Density <= 0.00001)
#endif
        return result;

    float quality = (_VRChatMirrorMode > 0.5)
        ? _MirrorQuality
        : ((_VRChatCameraMode > 1.5) ? 0.85 : 1.0);
    if (quality <= 0.001)
        return result;
    int viewSteps = (int)clamp(_ViewSteps * quality, 16.0, (float)CS_MAX_VIEW_STEPS);
    int lightSteps = (int)clamp(_LightSteps * sqrt(quality), 2.0, (float)CS_MAX_LIGHT_STEPS);
    float time = CSCloudTime();
    float weightSum = 0.0;
    CSCloudNightEnvironment nightEnvironment = CSCloudReadNightEnvironment(direction, sunDirection.y, 0.25);
    bool hasNightEnv = any(nightEnvironment.upper + nightEnvironment.lower + nightEnvironment.emission > 1e-6);
    float cloudSunScale = max(_SunCloudIntensity, 0.0);
    float cloudAmbScale = max(_SunCloudIntensity, 0.0);
    sunColor *= cloudSunScale;
    ambientTop *= cloudAmbScale;
    ambientSunHorizon *= cloudAmbScale;
    ambientBottom *= cloudAmbScale;
    moonColor *= max(_MoonCloudIntensity, 0.0);
    moonAmbientTop *= max(_MoonCloudIntensity, 0.0);
    moonAmbientSunHorizon *= max(_MoonCloudIntensity, 0.0);
    moonAmbientBottom *= max(_MoonCloudIntensity, 0.0);

#if defined(_CLOUDSKY_UDS_NATIVE)
    // ========================================================================
    // NNK-Cloud V11 Adaptive Two-Stage Coarse-to-Fine Raymarcher:
    //   1. Monotonic rewindStopT lock + eroded-hollow escape (prevents far cloud disappearing behind Anvil or inside clouds)
    //   2. Upper-stratosphere coarse acceleration above dayTopAlt (saves steps when flying high with Anvil ON)
    //   3. Smooth horizon fade transition across cloud-base climb
    //   4. Full extinction march down to T <= 0.0001 (prevents sun-disc bleed-through)
    // ========================================================================
    float botAlt = _CloudBase;
    bool hasCB = (_NnkCbGeo.x > 0.002);
    float dayTopAlt = _CloudBase + ((NnkGetMainCloudMode() > 0) ? (NnkGetScDeckHeight() * 0.52) : max(_CloudThickness, 100.0));
    float topAlt = NnkGetTotalShellTopAltitude();
    float overcastBlend = saturate((_UdsShape.x - 1.78) / 1.15);
    float userMaxDist = clamp(_MaxCloudDistance, 12000.0, 140000.0);
    float effMaxDist = userMaxDist * ((_VRChatMirrorMode > 0.5) ? lerp(0.45, 0.85, saturate(quality)) : 1.0);

    float startDistance;
    float endDistance;
    float maxLimit = min(140000.0, sceneMaxDistance);
    if (!CSCloudLayerRangeLimited(originWS, direction, botAlt, topAlt, maxLimit, startDistance, endDistance))
        return result;
    endDistance = min(endDistance, min(startDistance + effMaxDist, sceneMaxDistance));
    if (endDistance <= startDistance + 0.5)
        return result;

    float midCloudKm = max((_AtmosphereAltitude + botAlt + _CloudThickness * 0.5) * 0.001, 0.003);
    float3 effSunAtCloud = sunColor * CloudSkySunTransmittance(midCloudKm, sunDirection.y);
    float sunLuma = dot(effSunAtCloud, float3(0.2126, 0.7152, 0.0722));
    float moonLuma = dot(moonColor, float3(0.2126, 0.7152, 0.0722));
    float moonRatio = any(moonColor > 0.0) ? (moonLuma / max(sunLuma + moonLuma, 1e-6)) : 0.0;
    bool useMoon = (moonRatio >= 0.5);
    float dirDominance = any(moonColor > 0.0) ? smoothstep(0.0, 0.36, abs(moonRatio - 0.5) * 2.0) : 1.0;
    float3 activeLightDir = useMoon ? moonDirection : sunDirection;
    float3 activeLightCol = (useMoon ? moonColor : sunColor) * dirDominance;
    float3 crossoverIsoFill = (effSunAtCloud + moonColor) * ((1.0 - dirDominance) * 0.075);
    float3 activeAmbTop = ambientTop + moonAmbientTop + crossoverIsoFill;
    float3 activeAmbSunHoriz = ambientSunHorizon + moonAmbientSunHorizon + crossoverIsoFill;
    float3 activeAmbBot = ambientBottom + moonAmbientBottom + crossoverIsoFill * 0.5;
    bool hasDirectOrSkyAmb = any((useMoon ? moonColor : effSunAtCloud) * dirDominance + activeAmbTop + activeAmbSunHoriz + activeAmbBot > 1e-5);

    float overcastTurbMod = NnkSampleOvercastUndersideMod(originWS, direction, time);
    CSStormFlashCell flashCell0, flashCell1;
    CSStormEvaluateActiveFlashes(originWS, botAlt, _CloudThickness, _NnkCbGeo.x, _NnkCbOffset.xy, _NnkCbGeo.z, time, flashCell0, flashCell1);
    bool hasStormFlash = (flashCell0.power + flashCell1.power) > 0.001;
    // Delta-Eddington forward-peak transport factor (Joseph, Wiscombe & Weinman 1976; Godot-RealisticEnvironments MIT):
    // Droplet Mie forward peak transmits local background sky/afterglow cleanly through the outer translucent cloud margin!
    float fwdPeakShare = lerp(0.30, 0.52, saturate(NnkGetSoftRimWidth() * 0.70 + (1.0 - smoothstep(-0.02, 0.16, sunDirection.y)) * 0.30));
    float transportShare = 1.0 - 0.999 * fwdPeakShare;
    int fineSteps = (int)clamp(viewSteps * 0.75, 16.0, 144.0);
    float qualScale = lerp(1.65, 0.72, saturate((fineSteps - 16.0) / 112.0));
    float nearDistW = 1.0 - smoothstep(1500.0, 5500.0, startDistance);
    float initBase = lerp(hasCB ? 8.0 : 5.8, hasCB ? 4.0 : 2.8, nearDistW);
    float initStep = clamp((initBase + startDistance * 0.0040) * qualScale, hasCB ? 3.8 : 2.8, 36.0);

    float effInitJitter = lerp(0.5 + (jitter - 0.5) * 0.18, jitter, smoothstep(3500.0, 14000.0, startDistance));
    float t = startDistance + effInitJitter * initStep;
    bool inFineMode = false;
    int emptyFineCount = 0;
    int erodedEmptyCount = 0;
    float prevAdvance = initStep;
    float rewindStopT = startDistance;
    int maxIter = clamp(fineSteps * 4 + 64, 96, 512);
    if (_VRChatMirrorMode > 0.5)
        maxIter = min(maxIter, 192);

    float dbgMaxConsR = 0.0;
    float dbgAvgHeight = 0.0;
    float dbgMaxFinalDensity = 0.0;
    float dbgMaxCB = 0.0;
    float dbgMaxAnvil = 0.0;

    [loop]
    for (int iter = 0; iter < 512; ++iter)
    {
        if (iter >= maxIter || t >= endDistance || result.transmittance <= 0.0001)
            break;
        result.iterations += 1.0;

        // HZD/HPVolumeCloud bounded hierarchical step ratio (coarse <= 3.0x fine in near/mid-field):
        // Guarantees coarse probing can never leapfrog over 40..60m cloud turrets (zero 1px blue sky pinholes!).
        float nearStepW = 1.0 - smoothstep(1500.0, 5500.0, t);
        float baseStepMin = lerp(hasCB ? 8.0 : 5.8, hasCB ? 4.0 : 2.8, nearStepW);
        float distStep = baseStepMin + t * (hasCB ? 0.0036 : 0.0040)
                       + smoothstep(4500.0, 30000.0, t) * (hasCB ? 45.0 : 52.0);
        float fineStepSize = clamp(distStep * qualScale, hasCB ? 3.8 : 2.8, hasCB ? 145.0 : 135.0);
        float coarseCap = hasCB ? 220.0 : 540.0;
        float coarseStepSize = clamp(min(fineStepSize * 3.0, (hasCB ? 22.0 : 20.0) + t * 0.011) * qualScale,
            hasCB ? 18.0 : 16.0, coarseCap);

        float3 positionWS = originWS + direction * t;
        float alt = CSCloudAltitude(positionWS);

        if (alt > botAlt && alt < topAlt)
        {
            float4 consDay = (alt < dayTopAlt) ? NnkSampleConservativeDensity(positionWS, alt, time) : float4(0.0, 0.0, 0.0, 1.0);
            float4 consCB = NnkSampleArtisticAnvilConservative(positionWS, alt, time);
            bool hasCloud = (consDay.x > 0.001) || (consCB.x > 0.001);

            dbgMaxFinalDensity = max(dbgMaxFinalDensity, consDay.z);
            dbgMaxCB = max(dbgMaxCB, consCB.x);
            dbgMaxAnvil = max(dbgMaxAnvil, consCB.z * consCB.x);

            float effFineStep = fineStepSize;
            if (hasCB)
            {
                if (consDay.x > 0.001) effFineStep = min(effFineStep, lerp(18.0, 68.0, smoothstep(3000.0, 14000.0, t)));
                else if (consCB.x > 0.001) effFineStep = min(effFineStep, lerp(24.0, 88.0, smoothstep(4000.0, 26000.0, t))) * lerp(1.0, 2.25, saturate(1.0 - result.transmittance * 2.8));
            }
            else if (consDay.x > 0.001 && consDay.x < 0.28 && t < 9500.0 && result.transmittance > 0.15)
            {
                effFineStep = max(effFineStep * lerp(0.45, 1.0, smoothstep(0.08, 0.28, consDay.x)), 2.0);
            }
            bool allowFineLighting = result.transmittance >= 0.006;
            if (!allowFineLighting)
                effFineStep *= 2.0;

            if (!inFineMode)
            {
                if (hasCloud)
                {
                    // 4-step surface bisection locks onto cloud entry within prevAdvance/16.
                    float tLo = max(startDistance, t - prevAdvance);
                    float tHi = t;
                    [loop]
                    for (int b = 0; b < 4; ++b)
                    {
                        float tMid = 0.5 * (tLo + tHi);
                        float3 pMid = originWS + direction * tMid;
                        float altMid = CSCloudAltitude(pMid);
                        bool midHit = false;
                        if (altMid > botAlt && altMid < topAlt)
                        {
                            float4 mDay = (altMid < dayTopAlt) ? NnkSampleConservativeDensity(pMid, altMid, time) : float4(0.0, 0.0, 0.0, 1.0);
                            float4 mCB = NnkSampleArtisticAnvilConservative(pMid, altMid, time);
                            midHit = (mDay.x > 0.001) || (mCB.x > 0.001);
                        }
                        if (midHit) tHi = tMid;
                        else tLo = tMid;
                    }
                    inFineMode = true;
                    emptyFineCount = 0;
                    erodedEmptyCount = 0;
                    rewindStopT = tHi + effFineStep;
                    prevAdvance = effFineStep;
                    float fineJitter = lerp(0.5 + (jitter - 0.5) * 0.18, jitter, smoothstep(3500.0, 14000.0, tLo));
                    t = max(startDistance, tLo + fineJitter * min(effFineStep * 0.45, max(tHi - tLo, 1.5)));
                    continue;
                }
                if (alt > dayTopAlt + 12.0)
                {
                    float upperStep = clamp(120.0 + t * 0.035, 120.0, 900.0);
                    if (direction.y < -1e-4)
                        upperStep = min(upperStep, max((alt - dayTopAlt) / (-direction.y) * 0.80, coarseStepSize));
                    prevAdvance = max(coarseStepSize, upperStep);
                    t += prevAdvance;
                    continue;
                }
                prevAdvance = coarseStepSize;
                t += coarseStepSize;
                continue;
            }
            else
            {
                if (hasCloud)
                {
                    emptyFineCount = 0;
                    dbgMaxConsR = max(dbgMaxConsR, max(consDay.x, consCB.x));

                    float2 extPair = NnkSampleV11UnifiedExtinction(positionWS, alt, consDay, consCB, t, true, time, rayFootprint);
                    float sigma = extPair.x;
                    float cbWeight = extPair.y;

                    float stepThickness = min(effFineStep, max(endDistance - t, 0.0));
                    if (sigma > 0.00003 && stepThickness > 0.001)
                    {
                        if (erodedEmptyCount >= 2 && prevAdvance > effFineStep * 1.15 && t > rewindStopT)
                        {
                            rewindStopT = t + effFineStep;
                            t = max(startDistance, t - prevAdvance + effFineStep * (0.25 + 0.18 * jitter));
                            erodedEmptyCount = 0;
                            prevAdvance = effFineStep;
                            continue;
                        }
                        erodedEmptyCount = 0;
                        float stepOD = sigma * stepThickness;
                        float alpha = 1.0 - exp(-stepOD);
                        float weight = result.transmittance * alpha;
                        result.transmittance *= 1.0 - alpha;
                        result.transportTransmittance *= exp(-stepOD * transportShare);
                        if (allowFineLighting)
                        {
                            float3 illumination = hasDirectOrSkyAmb
                                ? NnkEvaluatePhiFwdLighting(positionWS, direction,
                                    activeLightDir, activeLightCol, activeAmbTop, activeAmbSunHoriz, activeAmbBot,
                                    time, sigma, stepThickness, consDay, consCB, cbWeight, lightSteps, t, alt)
                                : 0.0;
                            if (hasNightEnv)
                                illumination += CSCloudNightLighting(positionWS, time, 0.0, lightSteps, nightEnvironment);
                            illumination *= overcastTurbMod;
                            if (hasStormFlash)
                                illumination += CSStormEvaluateInCloudLightning(positionWS, direction, sigma, flashCell0, flashCell1);

                            result.radiance += weight * illumination;
                            result.meanDistance += weight * t;
                            dbgAvgHeight += weight * lerp(consDay.y, consCB.y, cbWeight);
                            weightSum += weight;
                        }
                        prevAdvance = effFineStep;
                        t += effFineStep;
                    }
                    else
                    {
                        erodedEmptyCount++;
                        float allowFastHollow = max(smoothstep(9000.0, 20000.0, t), 1.0 - saturate(result.transmittance * 5.0));
                        float maxHollow = lerp(1.0, 4.2, allowFastHollow);
                        float hollowMul = (erodedEmptyCount >= 4)
                            ? lerp(1.0, maxHollow, saturate((float)(erodedEmptyCount - 3) * 0.22))
                            : 1.0;
                        float advance = min(effFineStep * hollowMul, coarseStepSize);
                        prevAdvance = advance;
                        t += advance;
                    }
                }
                else
                {
                    if (t >= rewindStopT)
                    {
                        emptyFineCount++;
                        if (emptyFineCount >= 4)
                        {
                            inFineMode = false;
                            erodedEmptyCount = 0;
                        }
                    }
                    prevAdvance = effFineStep;
                    t += effFineStep;
                }
            }
        }
        else
        {
            inFineMode = false;
            erodedEmptyCount = 0;
            prevAdvance = coarseStepSize;
            t += coarseStepSize;
        }
    }

    float avgHeight = weightSum > 0.0001 ? saturate(dbgAvgHeight / weightSum) : 0.0;
    result.debugInfo = float4(dbgMaxConsR, avgHeight, dbgMaxFinalDensity, dbgMaxCB);
    result.debugAnvil = dbgMaxAnvil;
    result.transmittance = saturate((result.transmittance - 0.0002) / 0.9998);
    result.transportTransmittance = max(result.transportTransmittance, result.transmittance);

    if (weightSum > 0.0001)
    {
        result.meanDistance /= weightSum;
        float camAlt = CSCloudAltitude(originWS);
        float belowBaseWeight = saturate((botAlt - camAlt) / 250.0) * smoothstep(22000.0, 45000.0, result.meanDistance);
        float horizonSmooth = lerp(1.0, smoothstep(-0.002, lerp(0.020, 0.036, overcastBlend), direction.y), belowBaseWeight);
        float cloudAlpha = (1.0 - result.transmittance) * horizonSmooth;
        float transportAlpha = (1.0 - result.transportTransmittance) * horizonSmooth;
        result.radiance *= horizonSmooth;
        result.transmittance = 1.0 - cloudAlpha;
        result.transportTransmittance = 1.0 - transportAlpha;
    }
    return result;
#else
    float startDistance;
    float endDistance;
#if defined(_CLOUDSKY_CLOUD_BODY)
    if (!CSCloudBodyRange(originWS, direction, min(_MaxCloudDistance, sceneMaxDistance), startDistance, endDistance))
        return result;
#else
    if (!CSCloudCombinedRange(originWS, direction, startDistance, endDistance))
        return result;
    endDistance = min(endDistance, sceneMaxDistance);
    if (endDistance <= startDistance)
        return result;
#endif

    float extent = endDistance - startDistance;
    CSStormFlashCell legacyFlash0, legacyFlash1;
    CSStormEvaluateActiveFlashes(originWS, _CloudBase, _CloudThickness, 0.0, float2(0.0, 0.0), 0.0, time, legacyFlash0, legacyFlash1);
    bool hasLegacyFlash = (legacyFlash0.power + legacyFlash1.power) > 0.001;

    [loop]
    for (int i = 0; i < CS_MAX_VIEW_STEPS; i++)
    {
        if (i >= viewSteps || result.transmittance <= 0.0001)
            break;
        float a = (float)i / viewSteps;
        float b = (i + 1.0) / viewSteps;
        float distribution = log2(1.0 + extent / 2000.0);
        float segmentStart = startDistance + 2000.0 * (exp2(distribution * a) - 1.0);
        float segmentEnd = startDistance + 2000.0 * (exp2(distribution * b) - 1.0);
        float stepSize = max(segmentEnd - segmentStart, 0.01);
        float distance = lerp(segmentStart, segmentEnd, jitter);
        float3 positionWS = originWS + direction * distance;
#if defined(_CLOUDSKY_CLOUD_BODY)
        float mip = CSCloudBodyMip(distance * rayFootprint);
        float density = CSCloudBodyDensityAt(positionWS, mip);
#else
        float4 weather = CSWeather(positionWS, time);
#if !defined(_CLOUDSKY_UDS_NATIVE) && !defined(_CLOUDSKY_MIXED_CLOUDS) && !defined(_CLOUDSKY_ANVIL)
        if (CSCloudCoverage(weather.r) <= 0.001)
            continue;
#endif

        // Filter the same spatial density field at every integration quality.
#if defined(_CLOUDSKY_REFERENCE_CLOUDS)
        float footprint = max(distance * rayFootprint, 0.5 * _BaseScale / max(_ReferenceShapeResolution, 1.0));
        float detailFootprint = max(distance * rayFootprint, 0.5 * _DetailScale / max(_ReferenceDetailResolution, 1.0));
        float mip = log2(max(footprint * _ReferenceShapeResolution / max(_BaseScale, 100.0), 0.0001));
        float detailMip = log2(max(detailFootprint * _ReferenceDetailResolution / max(_DetailScale, 25.0), 0.0001));
#else
        float footprint = max(distance * rayFootprint, 0.5 * _BaseScale / max(_ShapeResolution, 1.0));
        float detailFootprint = max(distance * rayFootprint, 0.5 * _DetailScale / max(_DetailResolution, 1.0));
        float mip = log2(max(footprint * _ShapeResolution / max(_BaseScale, 100.0), 0.0001));
        float detailMip = log2(max(detailFootprint * _DetailResolution / max(_DetailScale, 25.0), 0.0001));
#endif
        float density = CSCloudDensityKnownWeather(positionWS, weather, time, mip, detailMip, true);
#endif
        result.iterations += 1.0;
#if defined(_CLOUDSKY_UDS_NATIVE) || defined(_CLOUDSKY_MIXED_CLOUDS) || defined(_CLOUDSKY_ANVIL)
        if (density * _Extinction <= 0.0000002)
#else
        if (density <= 0.0001)
#endif
            continue;

        float stepOD = density * _Extinction * stepSize;
        float alpha = 1.0 - exp(-stepOD);
        float weight = result.transmittance * alpha;
        bool accumulateLighting = result.transmittance >= 0.006;
        result.transmittance *= 1.0 - alpha;
        result.transportTransmittance *= exp(-stepOD * 0.34);
        // Bright backgrounds still need extinction after cloud lighting becomes negligible.
        if (!accumulateLighting)
            continue;
#if defined(CLOUDSKY_AUTHORED_CLOUD_SELECTION)
        // Reuse the density march for both direct light sources.
        float3 illumination = 0.0;
        int directSources = any(moonColor > 0.0) ? 2 : 1;
        [loop] for (int lightIndex = 0; lightIndex < directSources; ++lightIndex)
        {
            bool moon = lightIndex != 0;
            illumination += CSCloudLighting(positionWS, direction,
                moon ? moonDirection : sunDirection, moon ? moonColor : sunColor,
                moon ? moonAmbientTop : ambientTop,
                moon ? moonAmbientSunHorizon : ambientSunHorizon,
                moon ? moonAmbientBottom : ambientBottom,
                time, mip, density, lightSteps);
        }
#else
        float3 illumination = CSCloudLighting(positionWS, direction, sunDirection, sunColor,
                                              ambientTop, ambientSunHorizon, ambientBottom, time, mip, density, lightSteps);
        if (any(moonColor > 0.0))
            illumination += CSCloudLighting(positionWS, direction, moonDirection, moonColor,
                moonAmbientTop, moonAmbientSunHorizon, moonAmbientBottom, time, mip, density, lightSteps);
#endif
        if (hasNightEnv)
            illumination += CSCloudNightLighting(positionWS, time, mip, lightSteps, nightEnvironment);
        if (hasLegacyFlash)
            illumination += CSStormEvaluateInCloudLightning(positionWS, direction, density * _Extinction, legacyFlash0, legacyFlash1);
        result.radiance += weight * illumination;
        result.meanDistance += weight * distance;
        weightSum += weight;
    }

    result.transmittance = saturate((result.transmittance - 0.0002) / 0.9998);
    result.transportTransmittance = max(result.transportTransmittance, result.transmittance);
    if (weightSum > 0.0001)
        result.meanDistance /= weightSum;
    return result;
#endif
}

CSCloudResult CSCloudTraceScene(float3 originWS, float3 direction, float3 sunDirection,
                               float3 sunColor, float3 ambientTop, float3 ambientBottom,
                               float rayFootprint, float jitter,
                               float3 moonDirection, float3 moonColor,
                               float3 moonAmbientTop, float3 moonAmbientBottom,
                               float sceneMaxDistance)
{
    return CSCloudTraceSceneWithHorizon(originWS, direction, sunDirection, sunColor,
        ambientTop, ambientBottom, ambientBottom, rayFootprint, jitter,
        moonDirection, moonColor, moonAmbientTop, moonAmbientBottom, moonAmbientBottom, sceneMaxDistance);
}

CSCloudResult CSCloudTraceWithHorizon(float3 originWS, float3 direction, float3 sunDirection,
                          float3 sunColor, float3 ambientTop, float3 ambientSunHorizon, float3 ambientBottom,
                          float rayFootprint, float jitter,
                          float3 moonDirection, float3 moonColor,
                          float3 moonAmbientTop, float3 moonAmbientSunHorizon, float3 moonAmbientBottom)
{
    return CSCloudTraceSceneWithHorizon(originWS, direction, sunDirection, sunColor,
        ambientTop, ambientSunHorizon, ambientBottom, rayFootprint, jitter,
        moonDirection, moonColor, moonAmbientTop, moonAmbientSunHorizon, moonAmbientBottom, 1e20);
}

CSCloudResult CSCloudTrace(float3 originWS, float3 direction, float3 sunDirection,
                          float3 sunColor, float3 ambientTop, float3 ambientBottom,
                          float rayFootprint, float jitter,
                          float3 moonDirection, float3 moonColor,
                          float3 moonAmbientTop, float3 moonAmbientBottom)
{
    return CSCloudTraceSceneWithHorizon(originWS, direction, sunDirection, sunColor,
        ambientTop, ambientBottom, ambientBottom, rayFootprint, jitter,
        moonDirection, moonColor, moonAmbientTop, moonAmbientBottom, moonAmbientBottom, 1e20);
}

CSCloudResult CSCloudTrace(float3 originWS, float3 direction, float3 sunDirection,
                          float3 sunColor, float3 ambientTop, float3 ambientBottom,
                          float rayFootprint, float jitter)
{
    return CSCloudTraceScene(originWS, direction, sunDirection, sunColor, ambientTop, ambientBottom,
        rayFootprint, jitter, float3(0.0, 1.0, 0.0), 0.0, 0.0, 0.0, 1e20);
}

#include "CloudSkyHighClouds.cginc"

// Zero-script vertex-stage skylight & celestial cloud-dye coupler (shared by CloudSky.shader & CloudSkyDepthComposite.shader):
// 1. Injects blazing sunlit high-cloud canopy bounce (7-9 km scarlet/amber afterglow) onto low clouds below during twilight.
// 2. Injects astronomically oriented Starlight + J2000 Milky Way Core & Band irradiance onto clouds at night (even in VRChat with 0 C# scripts!).
void CSApplyCanopyAndStarCloudAmbient(float3 sunDirection, float3 sunEnergy,
    inout float3 ambientTop, inout float3 ambientSunHorizon, inout float3 ambientBottom)
{
#if defined(_CLOUDSKY_HIGH)
    if (_HighCloudCoverage > 0.005 && _HighCloudOpacity > 0.005)
    {
        float highTwilight = (1.0 - smoothstep(-0.075, 0.14, sunDirection.y))
            * smoothstep(-0.085, -0.042, sunDirection.y);
        if (highTwilight > 0.001)
        {
            float highKm = max((_AtmosphereAltitude + max(_HighCloudAltitude, 6500.0)) * 0.001, 6.5);
            float3 highSunTrans = CloudSkySunTransmittance(highKm, sunDirection.y);
            float canopyCover = saturate(_HighCloudCoverage) * saturate(_HighCloudOpacity * 3.4);
            // Physical 1/(4*pi) diffuse optical-depth bounce from scarlet high-cloud canopy:
            // Warms low-cloud undersides & rims crimson-rose while keeping ambientTop indigo-blue on cloud crowns!
            float3 canopyGlow = sunEnergy * highSunTrans * _HighCloudTint.rgb
                * (canopyCover * highTwilight * max(_HighCloudLightResponse, 0.5) * 0.0018);
            ambientSunHorizon += canopyGlow * 0.95;
            ambientTop += canopyGlow * 0.14;
            ambientBottom += canopyGlow * 0.18;
        }
    }
#endif

    float starNight = 1.0 - smoothstep(-0.14, -0.035, sunDirection.y);
    float starScale = max(_StarCloudIntensity, 0.0) * starNight;
    if (starScale > 0.0001 && (_StarsEnabled > 0.5 || _GalaxyEnabled > 0.5))
    {
        // Invert orthonormal World->Equatorial + J2000 Galactic basis to locate Galactic Pole & Sagittarius Core in world space:
        float3 eqX = _WorldToEquatorial0.xyz;
        float3 eqY = _WorldToEquatorial1.xyz;
        float3 eqZ = _WorldToEquatorial2.xyz;
        float eqLenSq = dot(eqX, eqX) + dot(eqY, eqY) + dot(eqZ, eqZ);
        float3 galCoreWS = float3(0.0, 0.6, 0.8);
        float3 galNorthWS = float3(0.0, 0.5, -0.866);
        if (eqLenSq > 0.5)
        {
            const float3 galCoreEq = float3(-0.0548755604, -0.8734370902, -0.4838350155);
            const float3 galNorthEq = float3(-0.8676661490, -0.1980763734, 0.4559837762);
            galCoreWS = normalize(eqX * galCoreEq.x + eqY * galCoreEq.y + eqZ * galCoreEq.z);
            galNorthWS = normalize(eqX * galNorthEq.x + eqY * galNorthEq.y + eqZ * galNorthEq.z);
        }

        float3 zenithTrans = CloudSkySunTransmittance(0.2, 0.85);
        if (_StarsEnabled > 0.5 && _StarIntensity > 0.0)
        {
            float3 starCanopy = float3(0.44, 0.62, 1.00) * zenithTrans * (0.0020 * _StarIntensity * starScale);
            ambientTop += starCanopy;
            ambientSunHorizon += starCanopy * 0.42;
            ambientBottom += starCanopy * 0.35;
        }
        if (_GalaxyEnabled > 0.5 && _GalaxyIntensity > 0.0)
        {
            float bandOverhead = sqrt(saturate(1.0 - galNorthWS.y * galNorthWS.y));
            float coreAbove = smoothstep(-0.25, 0.55, galCoreWS.y);
            float3 galTint = lerp(float3(0.46, 0.65, 0.98), float3(0.95, 0.80, 0.64), coreAbove * 0.55);
            float3 galCanopy = galTint * zenithTrans * ((0.0014 + 0.0024 * bandOverhead) * _GalaxyIntensity * starScale);
            ambientTop += galCanopy;
            ambientSunHorizon += galCanopy * (0.38 + 0.35 * coreAbove);
            ambientBottom += galCanopy * 0.28;
        }
    }
}

#endif
