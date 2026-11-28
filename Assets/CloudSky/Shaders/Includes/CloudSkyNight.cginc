#ifndef CLOUDSKY_NIGHT_INCLUDED
#define CLOUDSKY_NIGHT_INCLUDED

#ifndef CS_VRCHAT_GLOBALS_DECLARED
#define CS_VRCHAT_GLOBALS_DECLARED
float _VRChatMirrorMode;
float _VRChatCameraMode;
#endif
float _NightAtmosphere;
float _NightAdaptation;
float _AirglowIntensity;
float4 _AirglowColor;
float _AuroraEnabled;
float _AuroraIntensity;
float _AuroraHeading;
float _AuroraDistance;
float _AuroraBase;
float _AuroraHeight;
float _AuroraWidth;
float _AuroraScale;
float _AuroraCurl;
float _AuroraDetail;
float _AuroraSpeed;
float _AuroraSeed;
float _AuroraSamples;
float _AuroraCurtains;
float _AuroraSpacing;
float _AuroraBreakup;
float _AuroraContinuous;
float _AuroraCoverage;
float _AuroraExtent;
float _AuroraLayers;
float _AuroraColorLayers;
float4 _AuroraMiddleColor;
float4 _AuroraLowerColor;
float4 _AuroraUpperColor;
float _AuroraUseGradient;
CS_DECLARE_SKY_LUT(_AuroraRampTex);
float4 _AuroraGradientRange;
float _AuroraBody;
float _AuroraHeightWarp;
float _AuroraLayerSpread;
float _AuroraCoherent;
float _AuroraDensity;
float _AuroraRayLength;
float _AuroraGlow;
float _AuroraFlow;
float _AuroraCompanions;
float _AuroraSoftness;
float _AuroraCompanionPersistence;
float _AuroraSkyLayers;
float _AuroraSkyStrength;
float _AuroraSkySpread;
float _AuroraSkyRipple;
float _AuroraArtControls;
float _AuroraMotionOrigin;
float4 _AuroraMotionPhase;
float4 _AuroraMotionRates;
float4 _AuroraMotionShape;
float4 _AuroraBreath;
float4 _AuroraEmission;
float4 _AuroraEmissionShape;
float4 _AuroraCurtainShape;
float4 _AuroraOrientation;
float4 _AuroraFade;

float4 CSNightAuroraRamp(float height)
{
    float position = saturate((height - _AuroraGradientRange.x)
        / max(_AuroraGradientRange.y - _AuroraGradientRange.x, 0.01));
    return CS_SAMPLE_SKY_LUT(_AuroraRampTex, float2((position * 511.0 + 0.5) / 512.0, 0.5));
}

float3 CSNightSpectrumTransmission(float4 spectrum)
{
    // Effective RGB bands for background light; no solar-spectrum weighting.
    return saturate(float3(spectrum.x, spectrum.y, lerp(spectrum.z, spectrum.w, 0.35)));
}

float CSNightPlanetRadius()
{
    return _AtmosphereModel > 0.5 ? CSSpectralPlanetRadius : CSAtmosPlanetRadius;
}

float CSNightSphereExit(float3 origin, float3 direction, float radius)
{
    float b = dot(origin, direction);
    float r = length(origin);
    return max(0.0, -b + sqrt(max(b * b - (r - radius) * (r + radius), 0.0)));
}

bool CSNightGroundOccludes(float heightKm, float mu)
{
    return _AtmosphereModel > 0.5 ? CSSpectralPlanetOccludes(heightKm, mu)
        : CSAtmosPlanetOccludes(heightKm, mu);
}

float3 CSNightFullTransmission(float heightKm, float mu)
{
    return _AtmosphereModel > 0.5
        ? CSNightSpectrumTransmission(CSSpectralLookupTransmittance(heightKm, mu))
        : CloudSkySunTransmittance(heightKm, mu);
}

float3 CSNightFiniteTransmission(float heightKm, float3 direction, float distanceKm)
{
    if (CSNightGroundOccludes(heightKm, direction.y))
        return 0.0;
    float radius = CSNightPlanetRadius();
    float3 origin = float3(0.0, radius + heightKm, 0.0);
    float airExit = CSNightSphereExit(origin, direction, radius + 100.0);
    if (distanceKm >= airExit)
        return CSNightFullTransmission(heightKm, direction.y);
    float4 opticalDepth = 0.0;
    [loop] for (int index = 0; index < 16; ++index)
    {
        float a = index / 16.0;
        float b = (index + 1.0) / 16.0;
        float start = a * a * max(distanceKm, 0.0);
        float end = b * b * max(distanceKm, 0.0);
        float height = max(length(origin + direction * ((start + end) * 0.5)) - radius, 0.0);
        if (_AtmosphereModel > 0.5)
        {
            float4 molecular, aerosol, extinction;
            CSSpectralMedium(height, molecular, aerosol, extinction);
            opticalDepth += extinction * (end - start);
        }
        else
        {
            float3 scattering, extinction, rayleigh;
            float mie;
            CSAtmosMedium(height, scattering, extinction, rayleigh, mie);
            opticalDepth.xyz += extinction * (end - start);
        }
    }
    return _AtmosphereModel > 0.5
        ? CSNightSpectrumTransmission(exp(-opticalDepth)) : exp(-opticalDepth.xyz);
}

float CSNightNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float4 q = float4(dot(cell, float2(127.1, 311.7)),
        dot(cell + float2(1, 0), float2(127.1, 311.7)),
        dot(cell + float2(0, 1), float2(127.1, 311.7)),
        dot(cell + 1.0, float2(127.1, 311.7)));
    float4 values = frac(sin(q) * 43758.5453);
    return lerp(lerp(values.x, values.y, f.x), lerp(values.z, values.w, f.x), f.y);
}

float3 CSNightNoiseGradient(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float2 w = f * f * (3.0 - 2.0 * f);
    float2 dw = 6.0 * f * (1.0 - f);
    float4 q = float4(dot(cell, float2(127.1, 311.7)),
        dot(cell + float2(1, 0), float2(127.1, 311.7)),
        dot(cell + float2(0, 1), float2(127.1, 311.7)),
        dot(cell + 1.0, float2(127.1, 311.7)));
    float4 v = frac(sin(q) * 43758.5453);
    return float3(lerp(lerp(v.x, v.y, w.x), lerp(v.z, v.w, w.x), w.y),
        lerp(v.y - v.x, v.w - v.z, w.y) * dw.x,
        lerp(v.z - v.x, v.w - v.y, w.x) * dw.y);
}

float2 CSNightAuroraFold(float u, float time, float seed)
{
    float3 warp = CSNightNoiseGradient(float2(u * 1.7 + seed, time * 0.12 + seed));
    float3 large = CSNightNoiseGradient(float2(u * 3.2 + warp.x * 1.8 + seed,
        time * 0.19 + seed * 0.7));
    float3 small = CSNightNoiseGradient(float2(u * 10.5 + large.x * 1.2 - seed,
        -time * 0.27 + seed));
    float largeSlope = large.y * (3.2 + warp.y * 3.06);
    float smallSlope = small.y * (10.5 + largeSlope * 1.2);
    return float2((large.x - 0.5) * 1.4 + (small.x - 0.5) * 0.24,
        largeSlope * 1.4 + smallSlope * 0.24);
}

float3 CSNightAirglow(float heightKm, float3 direction)
{
    if (_NightAtmosphere < 0.5 || _AirglowIntensity <= 0.0
        || heightKm >= 84.0 || CSNightGroundOccludes(heightKm, direction.y))
        return 0.0;
    float radius = CSNightPlanetRadius();
    float3 origin = float3(0.0, radius + heightKm, 0.0);
    float start = CSNightSphereExit(origin, direction, radius + 85.0);
    float end = CSNightSphereExit(origin, direction, radius + 95.0);
    float distanceKm = (start + end) * 0.5;
    float layerLength = min((end - start) / 10.0, 12.0);
    return max(_AirglowColor.rgb, 0.0) * _AirglowIntensity * layerLength
        * CSNightFiniteTransmission(heightKm, direction, distanceKm);
}

float3 CSNightAuroraDiscrete(float heightKm, float3 direction, float footprint, float timeSeconds)
{
    if (_AuroraEnabled < 0.5 || _AuroraIntensity <= 0.0
        || heightKm >= 79.0 || CSNightGroundOccludes(heightKm, direction.y))
        return 0.0;
    float radius = CSNightPlanetRadius();
    float3 origin = float3(0.0, radius + heightKm, 0.0);
    float baseKm = max(_AuroraBase * 0.001, 80.0);
    float height = max(_AuroraHeight * 0.001, 20.0);
    float start = CSNightSphereExit(origin, direction, radius + baseKm);
    float end = CSNightSphereExit(origin, direction, radius + baseKm + height);
    int maxAuroraSteps = (_VRChatMirrorMode > 0.5) ? 48 : 96;
    int samples = clamp((int)_AuroraSamples, 24, maxAuroraSteps);
    float stepKm = (end - start) / samples;
    float angle = _AuroraHeading * (CSAtmosPi / 180.0);
    float2 forward = float2(sin(angle), cos(angle));
    float2 side = float2(forward.y, -forward.x);
    float scale = max(_AuroraScale * 0.001, 20.0);
    float width = max(_AuroraWidth * 0.001, 0.5);
    float time = timeSeconds * _AuroraSpeed * 0.035;
    float seed = _AuroraSeed * 7.13;
    // Supported emission starts above 80 km; the residual air within the
    // emitting shell is negligible. Use its midpoint path once per ray.
    float3 transmission = CSNightFiniteTransmission(heightKm, direction, (start + end) * 0.5);
    float3 sum = 0.0;
    [loop] for (int index = 0; index < 96; ++index)
    {
        if (index >= samples) break;
        float distanceKm = start + (index + 0.5) * stepKm;
        float3 location = origin + direction * distanceKm;
        float altitude = length(location) - radius;
        float along = dot(location.xz, side);
        float crosswise = dot(location.xz, forward);
        float u = along / scale;
        float3 emission = 0.0;
        int curtains = clamp((int)_AuroraCurtains, 1, 4);
        [loop] for (int ribbon = 0; ribbon < 4; ++ribbon)
        {
            if (ribbon >= curtains) break;
            float ribbonSeed = seed + ribbon * 19.73;
            float2 fold = CSNightAuroraFold(u, time, ribbonSeed);
            float path = _AuroraDistance * 0.001
                + (ribbon - (curtains - 1.0) * 0.5) * _AuroraSpacing * 0.001
                + fold.x * scale * 0.55 * _AuroraCurl;
            float offset = crosswise - path;
            float slope = fold.y * 0.55 * _AuroraCurl;
            // Integrate each segment and pixel across the local curtain normal.
            float segment = abs(dot(direction.xz, forward)
                - slope * dot(direction.xz, side)) * stepKm;
            float pixel = footprint * distanceKm * sqrt(1.0 + slope * slope);
            float variance = width * width + (pixel * pixel + segment * segment) / 12.0;
            float curtain = exp(-0.5 * offset * offset / variance) * width / sqrt(variance);
            if (curtain < 1e-5) continue;
            float activity = CSNightNoise(float2(u * 5.3 + ribbonSeed, time * 0.32));
            float broken = lerp(1.0, smoothstep(0.12, 0.68, activity), _AuroraBreakup);
            float shearPhase = u * 8.0 + time * 0.2;
            float shear = 0.04 + 0.025 * sin(shearPhase);
            float stripePosition = along + (altitude - baseKm) * shear;
            float coarse = CSNightNoise(float2(stripePosition * 0.18 + ribbonSeed, time * 0.45));
            float fine = CSNightNoise(float2(stripePosition * 1.1 + ribbonSeed, time * 0.7));
            float alongSlope = dot(direction.xz, side);
            float stripeSlope = alongSlope + dot(location, direction) / length(location) * shear
                + (altitude - baseKm) * 0.2 * cos(shearPhase) * alongSlope / scale;
            float stripeSegment = abs(stripeSlope) * stepKm;
            // Cubed noise needs filtering across both the pixel and the march segment.
            float stripePixel = footprint * distanceKm;
            float stripeFootprint = sqrt(stripePixel * stripePixel
                + stripeSegment * stripeSegment) * 1.1;
            float resolved = 1.0 - smoothstep(0.15, 0.7, stripeFootprint);
            float fineEnergy = lerp(0.18, fine * fine * fine, resolved);
            float filaments = 0.3 * coarse * coarse + 0.7 * fineEnergy;
            float modulation = lerp(0.6, 0.12 + 2.8 * filaments, _AuroraDetail) * broken;
            float baseVariation = CSNightNoise(float2(u * 7.0 + ribbonSeed, time * 0.08));
            float h = (altitude - baseKm) / height - 0.04 * baseVariation;
            float green = exp(-0.5 * pow((h - 0.14) / 0.09, 2.0))
                + 0.2 * exp(-5.0 * max(h - 0.15, 0.0));
            float red = exp(-0.5 * pow((h - 0.55) / 0.24, 2.0)) * 0.09;
            float envelope = smoothstep(0.0, 0.09, h) * (1.0 - smoothstep(0.6, 1.0, h));
            float3 color = max(_AuroraLowerColor.rgb, 0.0) * green
                + max(_AuroraUpperColor.rgb, 0.0) * red;
            if (_AuroraUseGradient > 0.5)
            {
                float4 ramp = CSNightAuroraRamp(h);
                color = max(ramp.rgb, 0.0) * saturate(ramp.a) * (green + red);
            }
            emission += color * envelope * curtain * modulation;
        }
        sum += emission * transmission * (stepKm / 30.0);
    }
    return sum * _AuroraIntensity;
}

// A warped phase field supplies an unbounded family of irregular contours.
// The gradient filters thin curtains across both a pixel and a march segment.
float3 CSNightAuroraPhase(float2 q, float time, float seed, float spacingRatio)
{
    float3 wx = CSNightNoiseGradient(q * float2(0.72, 0.58)
        + float2(seed, time * 0.11));
    float3 wy = CSNightNoiseGradient(q * float2(0.43, 0.69)
        + float2(-time * 0.09, seed * 0.73));
    float amount = _AuroraCurl * 1.8;
    float2 p = q + (float2(wx.x, wy.x) - 0.5) * amount;
    float2 px = float2(1.0 + wx.y * 0.72 * amount, wx.z * 0.58 * amount);
    float2 py = float2(wy.y * 0.43 * amount, 1.0 + wy.z * 0.69 * amount);
    float3 broad = CSNightNoiseGradient(p * float2(1.7, 1.1)
        + float2(seed * 0.37, time * 0.17));
    float2 db = broad.y * 1.7 * px + broad.z * 1.1 * py;
    float3 detail = CSNightNoiseGradient(p * float2(5.9, 2.7)
        + broad.x * 0.8 + float2(-time * 0.21, seed));
    float2 dd = detail.y * (5.9 * px + db * 0.8)
        + detail.z * (2.7 * py + db * 0.8);
    return float3(q.y * spacingRatio + q.x * 0.13
        + _AuroraCurl * ((broad.x - 0.5) * 3.1 + (detail.x - 0.5) * 0.65),
        float2(0.13, spacingRatio) + _AuroraCurl * (db * 3.1 + dd * 0.65));
}

float3 CSNightAuroraField(float heightKm, float3 direction, float footprint, float timeSeconds)
{
    if (_AuroraEnabled < 0.5 || _AuroraIntensity <= 0.0 || _AuroraCoverage <= 0.0
        || heightKm >= 79.0 || CSNightGroundOccludes(heightKm, direction.y))
        return 0.0;
    float radius = CSNightPlanetRadius();
    float3 origin = float3(0.0, radius + heightKm, 0.0);
    float baseKm = max(_AuroraBase * 0.001, 80.0);
    float height = max(_AuroraHeight * 0.001, 20.0);
    float start = CSNightSphereExit(origin, direction, radius + baseKm);
    float end = CSNightSphereExit(origin, direction, radius + baseKm + height);
    int maxAuroraSteps = (_VRChatMirrorMode > 0.5) ? 48 : 96;
    int samples = clamp((int)_AuroraSamples, 24, maxAuroraSteps);
    float stepKm = (end - start) / samples;
    float angle = _AuroraHeading * (CSAtmosPi / 180.0);
    float2 forward = float2(sin(angle), cos(angle));
    float2 side = float2(forward.y, -forward.x);
    float scale = max(_AuroraScale * 0.001, 20.0);
    float spacing = max(_AuroraSpacing * 0.001, 5.0);
    float width = max(_AuroraWidth * 0.001, 0.5);
    float extent = max(_AuroraExtent * 0.001, 100.0);
    float time = timeSeconds * _AuroraSpeed * 0.12;
    float seed = _AuroraSeed * 7.13;
    float2 ray = float2(dot(direction.xz, side), dot(direction.xz, forward));
    float3 transmission = CSNightFiniteTransmission(heightKm, direction, (start + end) * 0.5);
    float3 sum = 0.0;
    [loop] for (int index = 0; index < 96; ++index)
    {
        if (index >= samples) break;
        float distanceKm = start + (index + 0.5) * stepKm;
        float3 location = origin + direction * distanceKm;
        float altitude = length(location) - radius;
        float2 plane = float2(dot(location.xz, side),
            dot(location.xz, forward) - _AuroraDistance * 0.001);
        float2 q = plane / scale;
        float3 phase = CSNightAuroraPhase(q, time, seed, scale / spacing);
        float2 gradient = phase.yz / scale;
        float pixel = footprint * distanceKm;
        float area = dot(plane, plane) / (extent * extent);
        float boundary = exp(-area * area);
        float activity = 0.65 * CSNightNoise(q * float2(0.75, 0.9)
            + float2(seed * 0.29 + time * 0.06, time * 0.16))
            + 0.35 * CSNightNoise(q * float2(2.1, 1.7)
                + float2(-time * 0.12, seed * 0.17 + time * 0.09));
        float coverage = smoothstep(1.0 - _AuroraCoverage - 0.16,
            1.0 - _AuroraCoverage + 0.17, activity);
        if (boundary * coverage < 1e-5) continue;
        float shear = 0.03 + 0.015 * sin(q.x * 4.0 + time * 0.2);
        float strand = plane.x + (altitude - baseKm) * shear;
        // Continuous coordinates keep a moving fold from abruptly changing its brightness seed.
        float coarse = CSNightNoise(float2(strand * 0.075 + seed, q.y * 0.7 + time * 0.22));
        float fine = CSNightNoise(float2(strand * 0.45 + seed, q.y * 1.3 + time * 0.32));
        float stripeSlope = ray.x + dot(location, direction) / length(location) * shear
            + (altitude - baseKm) * 0.06 * cos(q.x * 4.0 + time * 0.2) * ray.x / scale;
        float stripeSegment = abs(stripeSlope) * stepKm;
        float stripeFootprint = sqrt(pixel * pixel + stripeSegment * stripeSegment) * 0.45;
        float resolved = 1.0 - smoothstep(0.15, 0.7, stripeFootprint);
        float filaments = 0.65 * coarse + 0.35 * lerp(0.5, fine, resolved);
        float broken = lerp(1.0, smoothstep(0.12, 0.72, activity), _AuroraBreakup);
        float modulation = lerp(0.65, 0.38 + 0.85 * filaments, _AuroraDetail) * broken;
        float baseVariation = CSNightNoise(q * float2(1.4, 1.1) + float2(seed, time * 0.13));
        float h0 = (altitude - baseKm) / height - 0.08 * baseVariation;
        float altitudeRate = dot(location, direction) / length(location) / height;
        float4 ramp = 0.0;
        if (_AuroraUseGradient > 0.5)
        {
            ramp = CSNightAuroraRamp(h0);
        }
        int layers = clamp((int)_AuroraLayers, 1, 4);
        // Share the expensive folded field; stagger its contours with distinct continuous bends.
        [loop] for (int layer = 0; layer < 4; ++layer)
        {
            if (layer >= layers) break;
            float bendPhase = q.x * 2.6 + q.y * 0.8 + time * 0.25 + layer * 1.9;
            float bend = layer * 0.09 * sin(bendPhase);
            float2 layerGradient = gradient
                + layer * 0.09 * cos(bendPhase) * float2(2.6, 0.8) / scale;
            float spread = _AuroraLayerSpread * layer;
            float archPhase = q.x * 1.7 + q.y * 0.8 + time * 0.14 + layer * 2.3;
            float arch = _AuroraHeightWarp * (h0 * 1.6 + h0 * h0 * 0.7 * sin(archPhase));
            float verticalGradient = -_AuroraHeightWarp * (1.6 + h0 * 1.4 * sin(archPhase)) / height;
            layerGradient += (spread * float2(0.23, -0.17)
                - _AuroraHeightWarp * h0 * h0 * 0.7 * cos(archPhase) * float2(1.7, 0.8)) / scale;
            float gradientSize = max(sqrt(dot(layerGradient, layerGradient)
                + verticalGradient * verticalGradient), 0.001);
            float layerPhase = phase.x + layer * 0.31 + bend
                + spread * dot(q, float2(0.23, -0.17)) - arch;
            float offset = (frac(layerPhase + 0.5) - 0.5) / gradientSize;
            float segment = abs(dot(ray, layerGradient)
                + verticalGradient * altitudeRate * height) * stepKm / gradientSize;
            float h = h0 - layer * 0.055;
            float layerWidth = width * (1.0 + _AuroraColorLayers * max(h, 0.0) * 1.1);
            float variance = layerWidth * layerWidth + (pixel * pixel + segment * segment) / 12.0;
            float curtain = exp(-0.5 * offset * offset / variance) * layerWidth / sqrt(variance);
            if (_AuroraBody > 0.0)
            {
                float bodyWidth = layerWidth * (2.4 + max(h, 0.0));
                float bodyVariance = bodyWidth * bodyWidth + (pixel * pixel + segment * segment) / 12.0;
                float body = exp(-0.5 * offset * offset / bodyVariance) * bodyWidth / sqrt(bodyVariance);
                curtain = lerp(curtain, 0.7 * curtain + 0.3 * body, _AuroraBody);
            }
            if (curtain < 1e-5) continue;
            float green = exp(-0.5 * pow((h - 0.18) / 0.13, 2.0))
                + 0.035 * exp(-7.0 * max(h - 0.18, 0.0));
            float upper = exp(-0.5 * pow((h - 0.48) / 0.2, 2.0)) * 0.045;
            float3 original = max(_AuroraLowerColor.rgb, 0.0) * green
                + max(_AuroraUpperColor.rgb, 0.0) * upper;
            // These bands describe emission height, independently of ray step count.
            float lowerBand = exp(-0.5 * pow((h - 0.14) / 0.095, 2.0));
            float middleBand = 0.5 * exp(-0.5 * pow((h - 0.34) / 0.14, 2.0));
            float upperBand = 0.19 * exp(-0.5 * pow((h - 0.58) / 0.18, 2.0));
            float3 layered = max(_AuroraLowerColor.rgb, 0.0) * lowerBand
                + max(_AuroraMiddleColor.rgb, 0.0) * middleBand
                + max(_AuroraUpperColor.rgb, 0.0) * upperBand;
            float3 emission = lerp(original, layered, _AuroraColorLayers);
            if (_AuroraUseGradient > 0.5)
            {
                float energy = exp(-0.5 * pow((h - 0.24) / 0.19, 2.0))
                    + 0.23 * exp(-0.5 * pow((h - 0.57) / 0.2, 2.0));
                emission = max(ramp.rgb, 0.0) * saturate(ramp.a) * energy;
            }
            float envelope = smoothstep(0.0, 0.12, h) * (1.0 - smoothstep(0.5, 0.9, h));
            sum += emission
                * envelope * curtain * modulation * boundary * coverage
                * pow(0.62, (float)layer) * (stepKm / 30.0);
        }
    }
    return sum * transmission * _AuroraIntensity;
}

#include "CloudSkyAuroraCurtain.cginc"

float3 CSNightAurora(float heightKm, float3 direction, float footprint, float timeSeconds)
{
    if (_AuroraDensity <= 0.0) return 0.0;
    if (_AuroraContinuous > 0.5 && _AuroraCoherent > 0.5)
        return CSNightAuroraCoherent(heightKm, direction, footprint, timeSeconds);
    if (_AuroraContinuous > 0.5)
        return CSNightAuroraField(heightKm, direction, footprint, timeSeconds);
    return CSNightAuroraDiscrete(heightKm, direction, footprint, timeSeconds);
}

#endif
