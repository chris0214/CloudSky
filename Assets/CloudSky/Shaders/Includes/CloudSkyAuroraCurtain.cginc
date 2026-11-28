#ifndef CLOUDSKY_AURORA_CURTAIN_INCLUDED
#define CLOUDSKY_AURORA_CURTAIN_INCLUDED

// A single-valued curve cannot split into islands or switch nearest branches.
// x follows the curtain; y is the signed displacement across its finite body.
float2 CSNightAuroraArc(float u, float time, float seed, float layer)
{
    float a = u * 1.55 + seed + time * 0.045 + layer * 0.75;
    float b = u * 3.8 - seed * 0.7 - time * 0.085 + layer * 1.7;
    float f = u * 24.0 + 0.7 * sin(u * 5.3 - time * 0.45) - time * _AuroraFlow * 0.85;
    float df = 24.0 + 3.71 * cos(u * 5.3 - time * 0.45);
    float2 broad = float2(0.20 * sin(a) + 0.085 * sin(b),
        0.31 * cos(a) + 0.323 * cos(b));
    float2 fold = 0.014 * float2(sin(f), cos(f) * df);
    return float2(0.075 * u * u, 0.15 * u)
        + _AuroraCurl * (broad + _AuroraDetail * fold);
}

float4 CSNightAuroraMotion(float seconds)
{
    float legacy = seconds * _AuroraSpeed * 0.12;
    if (_AuroraArtControls < 0.5) return legacy.xxxx;
    // The old curve coefficients were tuned for static shape, not perceptible motion.
    // Brightness must never cycle faster than the artist's breathing period.
    float4 velocity = max(_AuroraSpeed, 0.0) * max(_AuroraMotionRates, 0.0);
    velocity *= float4(24.0, 3.0, 1.0, 1.0);
    velocity.w = min(velocity.w, 1.0);
    return _AuroraMotionPhase + (seconds - _AuroraMotionOrigin) * 0.12 * velocity;
}

float2 CSNightAuroraControlledArc(float u, float4 times, float seed, float layer)
{
    if (_AuroraArtControls < 0.5) return CSNightAuroraArc(u, times.x, seed, layer);
    float a = u * 1.55 + seed + times.x * 0.045 + layer * 0.75;
    float b = u * 3.8 - seed * 0.7 - times.x * 0.085 + layer * 1.7;
    float f = u * 24.0 + 0.7 * sin(u * 5.3 - times.y * 0.45)
        - times.y * _AuroraFlow * 0.85;
    float df = 24.0 + 3.71 * cos(u * 5.3 - times.y * 0.45);
    float2 broad = float2(0.20 * sin(a) + 0.085 * sin(b),
        0.31 * cos(a) + 0.323 * cos(b));
    return float2(0.075 * u * u, 0.15 * u) + _AuroraCurl
        * (broad * _AuroraMotionShape.x
            + 0.014 * _AuroraDetail * _AuroraMotionShape.y * float2(sin(f), cos(f) * df));
}

float CSNightAuroraGaussian(float offset, float width, float filterVariance)
{
    float variance = max(width * width + filterVariance, 1e-8);
    return exp(-0.5 * offset * offset / variance) * width * rsqrt(variance);
}

float CSNightAuroraBreathing(float along, float layer, float time)
{
    if (_AuroraArtControls < 0.5 || _AuroraBreath.x <= 0.0) return 1.0;
    float phase = time * (2.0 * CSAtmosPi / (0.12 * max(_AuroraBreath.y, 2.0)));
    phase += along * 0.65 + layer * 1.37;
    float pulse = 0.5 + 0.325 * sin(phase) + 0.175 * sin(phase * 0.73 + layer);
    return lerp(1.0, lerp(_AuroraBreath.z, 1.0, saturate(pulse)), _AuroraBreath.x);
}

float CSNightAuroraSoftStripe(float phase, float softness)
{
    if (softness <= 0.0) return pow(0.5 + 0.5 * sin(phase), 4.0);
    // Gaussian convolution of the four harmonics preserves their mean energy.
    float sigma = softness * 2.4;
    float4 attenuation = exp(-sigma * sigma * float4(0.5, 2.0, 4.5, 8.0));
    float s = sin(phase);
    float s2 = s * s;
    return max(0.2734375 + 0.4375 * s * attenuation.x
        - 0.21875 * (1.0 - 2.0 * s2) * attenuation.y
        - 0.0625 * (3.0 * s - 4.0 * s * s2) * attenuation.z
        + 0.0078125 * (1.0 - 8.0 * s2 + 8.0 * s2 * s2) * attenuation.w, 0.0);
}

// Fixed per-layer variation: orientation never changes when a frame is rendered.
float2 CSNightAuroraLayerRandom(float seed, float layer)
{
    return frac(sin(float2(seed * 1.17 + layer * 12.9898,
        seed * 2.31 + layer * 7.233)) * float2(43758.5453, 22578.1459)) * 2.0 - 1.0;
}

float2 CSNightAuroraLayerTilt(float seed, float layer)
{
    if (_AuroraArtControls < 0.5 || _AuroraOrientation.y <= 0.0) return 0.0;
    return CSNightAuroraLayerRandom(seed + 19.7, layer) * (0.35 * saturate(_AuroraOrientation.y));
}

float CSNightAuroraRandomFade(float alongKm, float layer, float time, float seed)
{
    if (_AuroraArtControls < 0.5 || _AuroraFade.x <= 0.0) return 1.0;
    float position = alongKm / max(_AuroraFade.z * 0.001, 50.0);
    float phase = seed + layer * 17.31;
    // The bounded brightness clock prevents high speeds from turning fades into flashes.
    float clock = time / (0.12 * max(_AuroraFade.y, 6.0));
    float activity = 0.65 * CSNightNoise(float2(position * 0.65 + phase, clock + phase * 0.37))
        + 0.35 * CSNightNoise(float2(position * 0.29 - phase, clock * 0.73 - phase));
    float envelope = smoothstep(0.2, 0.8, activity);
    return lerp(1.0, lerp(saturate(_AuroraFade.w), 1.0, envelope), saturate(_AuroraFade.x));
}

// Alternate near/far footprints on both sides of the observer, including overhead.
// Small heading offsets keep the long curtains related without concentric rings.
float3 CSNightAuroraSkyCompanions(float2 plane, float2 ray, float altitude, float altitudeRate,
    float pixel, float stepKm, float baseKm, float height, float4 times, float seed)
{
    int baseCount = clamp((int)_AuroraSkyLayers, 0, 12);
    float density = clamp(_AuroraDensity, 0.0, 10.0);
    float additionalCount = max(density - 4.0, 0.0) * 4.0;
    int count = baseCount + (int)ceil(additionalCount);
    if (count == 0) return 0.0;
    float extent = max(_AuroraExtent * 0.001, 100.0);
    float width = max(_AuroraWidth * 0.001, 0.5);
    float scale = max(_AuroraScale * 0.001, 20.0);
    float widthScale = _AuroraArtControls > 0.5 ? _AuroraCurtainShape.y : 1.0;
    float softness = _AuroraArtControls > 0.5 ? _AuroraCurtainShape.w : _AuroraSoftness;
    float3 sum = 0.0;
    // Existing curtains keep their identities. New curtains fade in at fixed positions.
    [loop] for (int slot = 0; slot < 36; ++slot)
    {
        if (slot >= count) break;
        bool additional = slot >= baseCount;
        int layer = additional ? slot - baseCount + 12 : slot;
        float presence = additional ? saturate(additionalCount - (layer - 12.0))
            : saturate(baseCount * saturate(density / 4.0) - layer);
        float strength = _AuroraSkyStrength * (additional ? 0.6 : 1.0);
        if (presence <= 0.0 || strength <= 0.0) continue;
        float phase = seed + layer * 1.37;
        float angle = 0.32 * sin(phase);
        if (_AuroraArtControls > 0.5)
            angle += CSNightAuroraLayerRandom(seed, layer + 9.0).x
                * clamp(_AuroraOrientation.x, 0.0, 90.0) * (CSAtmosPi / 180.0);
        if (additional) angle += (layer - 12.0) * 2.39996323 + seed * 0.37;
        float2 side = float2(cos(angle), -sin(angle));
        float2 forward = float2(-side.y, side.x);
        float2 local = float2(dot(plane, side), dot(plane, forward));
        float2 localRay = float2(dot(ray, side), dot(ray, forward));
        float pair = floor((layer + 1.0) * 0.5);
        float signOffset = fmod((float)layer, 2.0) < 0.5 ? 1.0 : -1.0;
        float displacement = signOffset * pow(pair / 6.0, 1.25) * extent
            * lerp(0.25, 0.8, _AuroraSkySpread) + 16.0 * sin(phase);
        if (additional)
        {
            float span = min(extent * 0.65, lerp(140.0, 320.0, _AuroraSkySpread));
            displacement = (2.0 * frac((layer - 12.0) * 0.61803399 + 0.5) - 1.0) * span;
        }
        float z = altitude - baseKm - fmod((float)layer, 3.0) * height * 0.012;
        float h = z / height;
        float2 tilt = CSNightAuroraLayerTilt(seed, layer + 9.0);
        float slant = _AuroraHeightWarp * 0.07 + tilt.x;
        float u = (local.x - z * slant) / scale;
        float2 arc = CSNightAuroraControlledArc(u, times, phase, layer + 2.0);
        float f = u * 28.0 + 0.45 * sin(u * 4.0 - times.y * 0.3)
            - times.y * _AuroraFlow * 0.7 + phase;
        float df = 28.0 + 1.8 * cos(u * 4.0 - times.y * 0.3);
        float fold = width * _AuroraSkyRipple * (_AuroraArtControls > 0.5 ? _AuroraMotionShape.y : 1.0);
        float lean = _AuroraHeightWarp * (0.12 + 0.1 * sin(u * 1.8 + phase)) + tilt.y;
        float dlean = _AuroraHeightWarp * 0.18 * cos(u * 1.8 + phase);
        float path = displacement + scale * arc.x + fold * sin(f) + z * lean;
        float slope = arc.y + (fold * cos(f) * df + z * dlean) / scale;
        float verticalSlope = slant * slope - lean;
        float normalLength = sqrt(1.0 + slope * slope + verticalSlope * verticalSlope);
        float offset = (local.y - path) / normalLength;
        float segment = abs(localRay.y - slope * localRay.x + verticalSlope * altitudeRate)
            * stepKm / normalLength;
        float layerWidth = width * widthScale * (1.9 + 1.0 * max(h, 0.0));
        float variance = (pixel * pixel + segment * segment) / 12.0
            + softness * softness * layerWidth * layerWidth * 1.5;
        float core = CSNightAuroraGaussian(offset, layerWidth, variance);
        float body = CSNightAuroraGaussian(offset, layerWidth * 2.8, variance);
        float halo = CSNightAuroraGaussian(offset, layerWidth * 6.0, variance);
        if (max(core, max(body * _AuroraBody, halo * _AuroraGlow)) < 1e-5) continue;

        float grouping = CSNightNoise(float2(u * 7.0 - times.z * _AuroraFlow * 0.2, phase));
        float activity = CSNightNoise(float2(u * 2.1 + phase, times.w * 0.06));
        float stripePhase = u * 100.0 + 3.0 * sin(u * 5.0 + phase)
            - times.z * _AuroraFlow * 2.0;
        float stripeDerivative = 100.0 + 15.0 * cos(u * 5.0 + phase);
        float alongStep = abs(localRay.x - slant * altitudeRate) * stepKm;
        float stripeFootprint = sqrt(pixel * pixel + alongStep * alongStep)
            * abs(stripeDerivative) / scale;
        float resolved = 1.0 - smoothstep(0.45, 2.4, stripeFootprint);
        float rays = lerp(0.2734375, CSNightAuroraSoftStripe(stripePhase, softness), resolved);
        rays = lerp(0.55, 0.24 + rays * (0.6 + grouping), _AuroraDetail);
        float coverage = lerp(0.3, 1.0, smoothstep(1.0 - _AuroraCoverage - 0.2,
            1.0 - _AuroraCoverage + 0.2, activity)) * saturate(_AuroraCoverage * 2.0);
        float rayHeight = (0.3 + 0.56 * _AuroraRayLength) * (0.85 + 0.3 * grouping);
        if (_AuroraArtControls > 0.5) rayHeight *= _AuroraEmission.w;
        rayHeight = max(rayHeight, 1e-3);
        float envelope = smoothstep(0.0, 0.07, h) * (1.0 - smoothstep(0.78, 1.0, h));
        float tails = exp(-2.1 * max(h - 0.12, 0.0) / rayHeight);
        float rim = 0.42 * exp(-0.5 * pow((h - 0.1) / (0.05 + 0.03 * softness), 2.0));
        float softEnergy = exp(-0.5 * pow((h - 0.3) / 0.28, 2.0));
        float3 emissionGain = 1.0;
        if (_AuroraArtControls > 0.5)
        {
            float shapeY = max(_AuroraEmissionShape.y, 1e-3);
            float shapeW = max(_AuroraEmissionShape.w, 1e-3);
            float rimWidth = max((0.05 + 0.03 * softness) * shapeY, 1e-4);
            rim = 0.42 / shapeY
                * exp(-0.5 * pow((h - _AuroraEmissionShape.x - 0.01) / rimWidth, 2.0));
            softEnergy = exp(-0.5 * pow((h - _AuroraEmissionShape.z - 0.03)
                / max(0.28 * shapeW, 1e-4), 2.0));
            emissionGain = _AuroraEmission.xyz;
        }
        float energy = core * (rim * emissionGain.x + (0.24 + 0.7 * rays) * tails * emissionGain.z) * coverage
            + body * _AuroraBody * emissionGain.y * 0.18 * softEnergy * (0.6 + 0.4 * activity)
            + halo * _AuroraGlow * 0.06 * softEnergy;
        float4 color;
        if (_AuroraUseGradient > 0.5) color = CSNightAuroraRamp(h);
        else
        {
            color = float4(lerp(max(_AuroraLowerColor.rgb, 0.0), max(_AuroraMiddleColor.rgb, 0.0),
                smoothstep(0.08, 0.42, h) * _AuroraColorLayers), 1.0);
            color.rgb = lerp(color.rgb, max(_AuroraUpperColor.rgb, 0.0), smoothstep(0.4, 0.9, h));
        }
        float area = dot(local, local) / (extent * extent);
        float boundary = exp(-area * area);
        float weight = presence * strength * lerp(0.65, 0.42, min(layer, 11) / 11.0)
            * (0.55 + 0.45 * grouping);
        sum += max(color.rgb, 0.0) * saturate(color.a) * energy * envelope * boundary * weight
            * CSNightAuroraBreathing(u, layer + 9.0, times.w)
            * CSNightAuroraRandomFade(u * scale, layer + 9.0, times.w, seed) * (stepKm / 30.0);
    }
    return sum;
}

float3 CSNightAuroraCoherent(float heightKm, float3 direction, float footprint, float timeSeconds)
{
    if (_AuroraEnabled < 0.5 || _AuroraIntensity <= 0.0 || _AuroraCoverage <= 0.0
        || _AuroraDensity <= 0.0 || heightKm >= 79.0 || CSNightGroundOccludes(heightKm, direction.y))
        return 0.0;
    float radius = CSNightPlanetRadius();
    float3 origin = float3(0.0, radius + heightKm, 0.0);
    float baseKm = max(_AuroraBase * 0.001, 80.0);
    float height = max(_AuroraHeight * 0.001, 20.0);
    float start = CSNightSphereExit(origin, direction, radius + baseKm);
    float end = CSNightSphereExit(origin, direction, radius + baseKm + height);
    int maxAuroraSteps = (_VRChatMirrorMode > 0.5) ? 48 : 96;
    int samples = clamp((int)_AuroraSamples, 24, maxAuroraSteps);
    int layers = clamp((int)_AuroraLayers, 1, 8);
    float stepKm = (end - start) / samples;
    float angle = _AuroraHeading * (CSAtmosPi / 180.0);
    float2 forward = float2(sin(angle), cos(angle));
    float2 side = float2(forward.y, -forward.x);
    float2 ray = float2(dot(direction.xz, side), dot(direction.xz, forward));
    float scale = max(_AuroraScale * 0.001, 20.0);
    float width = max(_AuroraWidth * 0.001, 0.5);
    float extent = max(_AuroraExtent * 0.001, 100.0);
    float4 times = CSNightAuroraMotion(timeSeconds);
    float seed = _AuroraSeed * 0.173;
    float3 transmission = CSNightFiniteTransmission(heightKm, direction, (start + end) * 0.5);
    float3 sum = 0.0;
    [loop] for (int index = 0; index < 96; ++index)
    {
        if (index >= samples) break;
        float distanceKm = start + (index + 0.5) * stepKm;
        float3 location = origin + direction * distanceKm;
        float altitude = length(location) - radius;
        float altitudeRate = dot(location, direction) / length(location);
        float2 plane = float2(dot(location.xz, side), dot(location.xz, forward));
        float2 center = plane - float2(0.0, _AuroraDistance * 0.001);
        float area = dot(center, center) / (extent * extent);
        float boundary = exp(-area * area);
        if (boundary < 1e-5 && _AuroraSkyLayers < 0.5 && _AuroraDensity <= 4.0) continue;
        float pixel = footprint * distanceKm;
        [loop] for (int layer = 0; layer < 8; ++layer)
        {
            if (layer >= layers) break;
            float layerWeight = layer == 0 ? 1.0
                : _AuroraCompanions * pow(max(_AuroraCompanionPersistence, 1e-6), max((float)layer, 1.0));
            layerWeight *= layer == 0 ? saturate(_AuroraDensity)
                : saturate((layers - 1.0) * saturate(_AuroraDensity / 4.0) - (layer - 1.0));
            if (layerWeight <= 0.0) continue;
            float widthScale = _AuroraArtControls > 0.5
                ? (layer == 0 ? _AuroraCurtainShape.x : _AuroraCurtainShape.y) : 1.0;
            float softness = _AuroraArtControls > 0.5
                ? (layer == 0 ? _AuroraCurtainShape.z : _AuroraCurtainShape.w) : _AuroraSoftness;
            float z = altitude - baseKm - layer * height * 0.025;
            float h = z / height;
            float2 local = plane;
            float2 localRay = ray;
            if (_AuroraArtControls > 0.5 && _AuroraOrientation.x > 0.0 && layer > 0)
            {
                float layerAngle = CSNightAuroraLayerRandom(seed, layer).x
                    * clamp(_AuroraOrientation.x, 0.0, 90.0) * (CSAtmosPi / 180.0);
                float2 layerSide = float2(cos(layerAngle), -sin(layerAngle));
                float2 layerForward = float2(-layerSide.y, layerSide.x);
                local = float2(dot(center, layerSide), dot(center, layerForward))
                    + float2(0.0, _AuroraDistance * 0.001);
                localRay = float2(dot(ray, layerSide), dot(ray, layerForward));
            }
            float2 tilt = CSNightAuroraLayerTilt(seed, layer);
            float slant = 0.09 * _AuroraHeightWarp + tilt.x;
            float u = (local.x - z * slant) / scale;
            float2 arc = CSNightAuroraControlledArc(u, times, seed + layer * 0.65, layer);
            float leanPhase = u * 1.6 + layer * 1.7;
            float lean = _AuroraHeightWarp * (0.22 + 0.13 * sin(leanPhase)) + tilt.y;
            float leanSlope = _AuroraHeightWarp * 0.208 * cos(leanPhase);
            float slope = arc.y + z * leanSlope / scale;
            float verticalSlope = slant * slope - lean;
            float normalLength = sqrt(1.0 + slope * slope + verticalSlope * verticalSlope);
            float layerOffset = layer == 0 ? 0.0 : layer == 1 ? -0.9 : layer == 2 ? 1.05
                : layer == 3 ? -1.75 : layer == 4 ? 0.42 : layer == 5 ? -0.43
                : layer == 6 ? 1.65 : -1.35;
            float path = _AuroraDistance * 0.001 + scale * arc.x + z * lean
                + layerOffset * _AuroraSpacing * 0.001 * (0.65 + 0.7 * _AuroraLayerSpread);
            float offset = (local.y - path) / normalLength;
            float segment = abs(localRay.y - slope * localRay.x + verticalSlope * altitudeRate)
                * stepKm / normalLength;
            float filterVariance = (pixel * pixel + segment * segment) / 12.0;
            float layerWidth = width * widthScale * (1.0 + 0.3 * max(h, 0.0) + layer * 0.12);
            filterVariance += softness * softness * layerWidth * layerWidth * 1.5;
            float core = CSNightAuroraGaussian(offset, layerWidth, filterVariance);
            float body = CSNightAuroraGaussian(offset, layerWidth * 2.8, filterVariance);
            float halo = CSNightAuroraGaussian(offset, layerWidth * 7.0, filterVariance);
            if (max(core, max(body * _AuroraBody, halo * _AuroraGlow)) < 1e-5) continue;

            float activity = CSNightNoise(float2(u * 2.8 + seed + layer * 3.7, times.w * 0.16));
            float coverage = lerp(0.38, 1.0, smoothstep(1.0 - _AuroraCoverage - 0.2,
                1.0 - _AuroraCoverage + 0.2, activity)) * saturate(_AuroraCoverage * 2.0);
            float modulation = lerp(1.0, 0.5 + 0.7 * activity, _AuroraBreakup);
            float3 rayWarp = CSNightNoiseGradient(float2(u * 11.0 + seed,
                layer * 5.1 - times.z * _AuroraFlow * 0.09));
            float travelling = u * 125.0 + 8.0 * rayWarp.x
                + 0.6 * sin(u * 32.0 - times.z * _AuroraFlow * 0.8)
                - times.z * _AuroraFlow * 2.4;
            float phaseSlope = 125.0 + 88.0 * rayWarp.y
                + 19.2 * cos(u * 32.0 - times.z * _AuroraFlow * 0.8);
            float stripeSegment = abs(localRay.x - slant * altitudeRate) * stepKm;
            float stripeFootprint = sqrt(pixel * pixel + stripeSegment * stripeSegment)
                * abs(phaseSlope) / scale;
            float resolved = 1.0 - smoothstep(0.45, 2.4, stripeFootprint);
            float stripe = CSNightAuroraSoftStripe(travelling, softness);
            float coarse = CSNightNoise(float2(u * 31.0 - times.z * _AuroraFlow * 0.7,
                seed + layer * 5.1));
            float grouping = CSNightNoise(float2(u * 7.0 - times.z * _AuroraFlow * 0.13,
                seed * 0.7 + layer));
            float rays = lerp(0.2734375, stripe, resolved) * (0.45 + 1.55 * coarse * coarse)
                + coarse * coarse * 0.4;
            rays *= 0.45 + 1.1 * grouping;
            float softCoarse = 0.25 + 0.3 * grouping;
            float softRays = (0.2734375 * (0.45 + 1.55 * softCoarse) + softCoarse * 0.4)
                * (0.45 + 1.1 * grouping);
            rays = lerp(rays, softRays, softness * 0.5);
            rays = lerp(0.65, 0.12 + rays, _AuroraDetail);

            float baseVariation = 0.012 * sin(u * 9.0 - times.y * 0.2 + layer);
            if (_AuroraArtControls > 0.5) baseVariation *= _AuroraMotionShape.y;
            h -= baseVariation;
            float lowerRim = 0.78 * exp(-0.5 * pow((h - 0.09) / 0.045, 2.0));
            if (softness > 0.0)
            {
                float rimWidth = 0.045 + 0.035 * softness;
                lowerRim = 0.78 * (0.045 / rimWidth) * exp(-0.5 * pow((h - 0.09) / rimWidth, 2.0));
            }
            float rayHeight = (0.22 + 0.54 * _AuroraRayLength) * (0.72 + 0.5 * grouping);
            if (_AuroraArtControls > 0.5) rayHeight *= _AuroraEmission.w;
            rayHeight = max(rayHeight, 1e-3);
            float tailFadeStart = rayHeight * 0.75;
            if (_AuroraArtControls > 0.5) tailFadeStart = min(tailFadeStart, 0.999);
            float rayEnvelope = exp(-2.4 * max(h - 0.14, 0.0) / rayHeight)
                * (1.0 - smoothstep(tailFadeStart, min(rayHeight + 0.24, 1.0), h));
            float envelope = smoothstep(0.0, 0.065, h) * (1.0 - smoothstep(0.78, 1.0, h));
            float softEnergy = exp(-0.5 * pow((h - 0.27) / 0.26, 2.0));
            float3 emissionGain = 1.0;
            if (_AuroraArtControls > 0.5)
            {
                float shapeY = max(_AuroraEmissionShape.y, 1e-3);
                float shapeW = max(_AuroraEmissionShape.w, 1e-3);
                float rimWidth = max((0.045 + 0.035 * softness) * shapeY, 1e-4);
                lowerRim = 0.78 * (0.045 / rimWidth)
                    * exp(-0.5 * pow((h - _AuroraEmissionShape.x) / rimWidth, 2.0));
                softEnergy = exp(-0.5 * pow((h - _AuroraEmissionShape.z)
                    / max(0.26 * shapeW, 1e-4), 2.0));
                emissionGain = _AuroraEmission.xyz;
            }
            float curtainEnergy = lowerRim * emissionGain.x
                + (0.16 + 0.95 * rays) * rayEnvelope * emissionGain.z;
            float3 color;
            float alpha = 1.0;
            if (_AuroraUseGradient > 0.5)
            {
                float4 ramp = CSNightAuroraRamp(h);
                color = max(ramp.rgb, 0.0);
                alpha = saturate(ramp.a);
            }
            else
            {
                color = lerp(max(_AuroraLowerColor.rgb, 0.0),
                    max(_AuroraMiddleColor.rgb, 0.0), smoothstep(0.08, 0.42, h) * _AuroraColorLayers);
                color = lerp(color, max(_AuroraUpperColor.rgb, 0.0), smoothstep(0.4, 0.9, h));
            }
            // The outer emission has its own smooth activity, never the ray mask.
            float energy = (core * curtainEnergy + body * _AuroraBody * emissionGain.y * 0.12 * softEnergy)
                    * coverage * modulation
                + halo * _AuroraGlow * 0.065 * softEnergy * (0.7 + 0.3 * activity)
                    * saturate(_AuroraCoverage * 2.0);
            float companionActivity = layer == 0 ? 1.0
                : 0.25 + 0.75 * smoothstep(0.18, 0.75, grouping);
            sum += color * alpha * energy * envelope * boundary * layerWeight
                * companionActivity * CSNightAuroraBreathing(u, layer, times.w)
                * CSNightAuroraRandomFade(u * scale, layer, times.w, seed) * (stepKm / 30.0);
        }
        sum += CSNightAuroraSkyCompanions(plane, ray, altitude, altitudeRate,
            pixel, stepKm, baseKm, height, times, seed);
    }
    return sum * transmission * _AuroraIntensity;
}
#endif
