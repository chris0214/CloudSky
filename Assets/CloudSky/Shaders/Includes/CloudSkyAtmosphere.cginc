#ifndef CLOUDSKY_ATMOSPHERE_INCLUDED
#define CLOUDSKY_ATMOSPHERE_INCLUDED

#include "SpectralAtmosphere.cginc"

// Distances in this module are kilometres; cloud/world distances are metres.
static const float CSAtmosPlanetRadius = 6360.0;
static const float CSAtmosTopRadius = 6460.0;
static const float CSAtmosPi = 3.14159265359;
static const float3 CSAtmosRayleigh = float3(0.005802, 0.013558, 0.033100);
static const float3 CSAtmosOzone = float3(0.000650, 0.001881, 0.000085);
static const float CSAtmosMieScattering = 0.003996;
static const float CSAtmosMieExtinction = 0.004440;

CS_DECLARE_SKY_LUT(_AtmosphereTransmittanceLUT);
float4 _AtmosphereTransmittanceLUT_TexelSize;
CS_DECLARE_SKY_LUT(_AtmosphereMultipleScatteringLUT);
float4 _AtmosphereMultipleScatteringLUT_TexelSize;
CS_DECLARE_SKY_LUT(_SkyViewLUT);
float4 _SkyViewLUT_TexelSize;
float _BakedAtmosphereAltitude;
float _TwilightAutoExposure;
float _TwilightBlueClarity;

// Frostbite Physically-Based Camera (Lagarde & de Rousiers 2014) & Haber et al. (2005)
// civil-twilight log-illuminance exposure compensation: strictly 1.0x above +6.2 deg daytime,
// smoothly lifting dusk (+2..0 deg), afterglow (-1..-2 deg), Blue Hour (-3..-5 deg), and starry/lunar night (<-7 deg).
float CSTwilightExposureMultiplier(float sunY, float autoStrength, float nightSourceActive)
{
    autoStrength = saturate(autoStrength);
    if (autoStrength <= 0.0001)
        return 1.0;
    float tDusk = 1.0 - smoothstep(-0.025, 0.108, sunY);
    float tBlue = 1.0 - smoothstep(-0.100, -0.008, sunY);
    float stops = (tDusk * 1.05 + tBlue * (1.15 + saturate(_TwilightBlueClarity) * 0.45)) * autoStrength;
    float deepNight = 1.0 - smoothstep(-0.175, -0.095, sunY);
    float nightTarget = max(stops * 0.92, 2.25 * autoStrength);
    stops = lerp(stops, nightTarget, deepNight * saturate(nightSourceActive));
    return exp2(stops);
}

// Photographic ~4400K cool twilight white-balance & human Purkinje 498nm rod-cone cyan luminance adaptation.
// Because the upgraded 4-band pre-integrated spectral quadrature natively eliminates 430nm negative-green violet clip,
// clarity = 0 now preserves 100% pure radiative-transfer output while clarity > 0 adds gentle photographic twilight clarity.
float3 CSApplyTwilightBlueClarity(float3 linearColor, float sunY, float clarity)
{
    clarity = saturate(clarity);
    float twilight = (1.0 - smoothstep(-0.008, 0.12, sunY)) * clarity;
    if (twilight <= 0.0001)
        return linearColor;

    float deepCivil = (1.0 - smoothstep(-0.085, -0.015, sunY)) * twilight;
    float3 coolWB = float3(
        linearColor.r * 0.88 + linearColor.b * 0.020,
        linearColor.g * 1.05 + linearColor.b * 0.095,
        linearColor.b * 1.15 + linearColor.g * 0.060);
    float3 c = lerp(linearColor, coolWB, deepCivil * 0.50);

    float blueDom = saturate((c.b - c.r * 1.05) / max(c.b, 1e-5));
    float targetG = max(c.g, c.b * lerp(0.26, 0.36, clarity));
    float targetR = max(c.r, c.b * 0.055);
    c.g = lerp(c.g, targetG, twilight * blueDom * 0.65);
    c.r = lerp(c.r, targetR, twilight * blueDom * 0.45);
    return max(c, 0.0);
}

void CSGetHorizonSampleDirections(float3 lightDirection, out float3 sunHorizonDir, out float3 antiSunHorizonDir)
{
    float2 horizXZ = lightDirection.xz;
    float horizLen = length(horizXZ);
    float2 unitXZ = (horizLen > 1e-4) ? (horizXZ / horizLen) : float2(0.0, 1.0);
    // Track the low +1.0..+1.8 deg fiery sunset/afterglow core when the sun sinks below the horizon
    // instead of sampling +4.9 deg where Earth's shadow has already darkened the sky.
    float sunHorizY = lerp(0.018, 0.075, smoothstep(-0.045, 0.12, lightDirection.y));
    float antiHorizY = lerp(0.055, 0.115, smoothstep(-0.045, 0.12, lightDirection.y));
    sunHorizonDir = normalize(float3(unitXZ.x, sunHorizY, unitXZ.y));
    antiSunHorizonDir = normalize(float3(-unitXZ.x, antiHorizY, -unitXZ.y));
}

float2 CSAtmosTexelUV(float2 uv, float4 texelSize)
{
    return saturate(uv) * (1.0 - texelSize.xy) + 0.5 * texelSize.xy;
}

bool CSAtmosPlanetOccludes(float heightKm, float mu)
{
    float height = max(heightKm, 0.0);
    float radius = CSAtmosPlanetRadius + height;
    float horizonMu = -sqrt(height * (2.0 * CSAtmosPlanetRadius + height) / (radius * radius));
    return mu < 0.0 && mu <= horizonMu;
}

float3 CloudSkySunTransmittance(float heightKm, float mu)
{
    if (_AtmosphereModel > 0.5)
        return saturate(CSSpectralUnitSolarRGB(CSSpectralLookupSolarTransmittance(heightKm, mu)));
    if (CSAtmosPlanetOccludes(heightKm, mu))
        return 0.0;

    float height = max(heightKm, 0.0);
    float radius = CSAtmosPlanetRadius + height;
    float horizonMu = -sqrt(max(height * (2.0 * CSAtmosPlanetRadius + height), 0.0)) / radius;
    float minVisibleU = saturate(horizonMu * 0.5 + 0.5) + _AtmosphereTransmittanceLUT_TexelSize.x;
    float2 uv = float2(max(mu * 0.5 + 0.5, minVisibleU), height / 100.0);
    return CS_SAMPLE_SKY_LUT(_AtmosphereTransmittanceLUT,
        CSAtmosTexelUV(uv, _AtmosphereTransmittanceLUT_TexelSize)).rgb;
}

// Physical Solar Photosphere Disk (ZERO ddx/ddy/fwidth inside branches for fast D3D11 fxc compilation!):
// 1. Neckel & Labs (1994) / Hestroffer & Magnus (1998) 4-band wavelength-dependent solar limb darkening (flux-normalized).
// 2. Saemundsson (1986) differential vertical atmospheric refraction (~16.8% oblate sunset flattening right on the horizon).
// 3. Per-pixel 4-band spectral atmospheric extinction across the vertical solar disk + exact spherical horizon occlusion.
float3 CSEvaluatePhysicalSolarDisk(float3 direction, float3 sunDirection, float3 sunColor,
    float sunAngularRadiusDeg, float heightKm, float rayFootprint)
{
    float facing = dot(direction, sunDirection);
    if (facing <= 0.85)
        return 0.0;

    float sunRad = max(sunAngularRadiusDeg, 0.02) * 0.01745329252;
    float sinRad = max(sin(sunRad), 1e-5);

    float3 refUp = abs(sunDirection.y) < 0.999 ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
    float3 sunRight = normalize(cross(refUp, sunDirection));
    float3 sunUp = cross(sunDirection, sunRight);

    float opticsAmt = (_AtmosphereModel > 0.5) ? saturate(_AtmosphereParams.z) : 0.0;
    float elevDeg = degrees(asin(clamp(sunDirection.y, -1.0, 1.0)));
    float refractSquashY = lerp(1.0, 1.0 + 0.202 * exp(-max(elevDeg + 0.65, 0.0) * 0.68), opticsAmt);

    float2 localXY = float2(dot(direction, sunRight), dot(direction, sunUp) * refractSquashY) / sinRad;
    float projR = length(localXY);
    float aaWidth = clamp(max(rayFootprint / sinRad, 0.010), 0.010, 0.14);
    float diskMask = 1.0 - smoothstep(1.0 - aaWidth, 1.0 + aaWidth, projR);
    if (diskMask <= 0.0)
        return 0.0;

    float planetR = (_AtmosphereModel > 0.5) ? CSSpectralPlanetRadius : CSAtmosPlanetRadius;
    float hClamped = max(heightKm, 0.001);
    float horizonMu = -sqrt(hClamped * (2.0 * planetR + hClamped)) / (planetR + hClamped);
    float horizAA = max(rayFootprint * 1.25, 0.00035);
    float horizonMask = smoothstep(horizonMu - horizAA, horizonMu + horizAA, direction.y);
    if (horizonMask <= 0.0)
        return 0.0;

    if (_AtmosphereModel > 0.5)
    {
        float muLimb = sqrt(max(1.0 - min(projR * projR, 1.0), 1e-4));
        float4 limbProfile = lerp(float4(1.0, 1.0, 1.0, 1.0),
            pow(muLimb, float4(0.42, 0.51, 0.62, 0.76)) * float4(1.210, 1.255, 1.310, 1.380),
            opticsAmt);
        float rayMu = max(direction.y, horizonMu + 1e-4);
        float4 rayTrans4 = CSSpectralLookupTransmittance(hClamped, rayMu);
        return sunColor * CSSpectralUnitSolarRGB(limbProfile * rayTrans4) * (diskMask * horizonMask * refractSquashY);
    }

    return sunColor * CloudSkySunTransmittance(hClamped, max(direction.y, horizonMu + 1e-4)) * (diskMask * horizonMask);
}

float3 CloudSkySunTransmittanceAtPosition(float3 positionWS, float3 sunDirection,
    float atmosphereOriginAltitudeMeters)
{
    float planetRadius = _AtmosphereModel > 0.5
        ? CSSpectralPlanetRadius : CSAtmosPlanetRadius;
    float3 positionKm = positionWS * 0.001 + float3(0.0,
        planetRadius + atmosphereOriginAltitudeMeters * 0.001, 0.0);
    float radius = max(length(positionKm), planetRadius + 0.001);
    float heightKm = max(radius - planetRadius, 0.001);
    return CloudSkySunTransmittance(heightKm, dot(positionKm / radius, sunDirection));
}

float3 CSAtmosMultipleScattering(float heightKm, float sunMu)
{
    float2 uv = float2(sunMu * 0.5 + 0.5, heightKm / 100.0);
    return CS_SAMPLE_SKY_LUT(_AtmosphereMultipleScatteringLUT,
        CSAtmosTexelUV(uv, _AtmosphereMultipleScatteringLUT_TexelSize)).rgb;
}

float2 CSAtmosSkyViewUV(float3 direction, float3 sunDirection)
{
    float viewHorizontalLength = length(direction.xz);
    float sunHorizontalLength = length(sunDirection.xz);
    float cosAzimuth = (viewHorizontalLength > 1e-5 && sunHorizontalLength > 1e-5)
        ? dot(direction.xz, sunDirection.xz)
            / max(viewHorizontalLength * sunHorizontalLength, 1e-6)
        : 1.0;
    float heightKm = clamp(_BakedAtmosphereAltitude * 0.001, 0.001, 99.0);
    float planetRadius = _AtmosphereModel > 0.5
        ? CSSpectralPlanetRadius : CSAtmosPlanetRadius;
    float radius = planetRadius + heightKm;
    float horizonMu = -sqrt(heightKm * (2.0 * planetRadius + heightKm)) / radius;
    float horizonZenith = acos(horizonMu);
    float zenith = acos(clamp(direction.y, -1.0, 1.0));
    float textureRows = max(_SkyViewLUT_TexelSize.w, 4.0);
    float skyRows = floor(textureRows * 0.5);
    float row;
    if (direction.y >= horizonMu)
    {
        float coordinate = 1.0 - sqrt(saturate(1.0 - zenith / horizonZenith));
        row = coordinate * (skyRows - 1.0);
    }
    else
    {
        float coordinate = sqrt(saturate((zenith - horizonZenith)
            / (CSAtmosPi - horizonZenith)));
        row = skyRows + coordinate * (textureRows - skyRows - 1.0);
    }
    // Each hemisphere ends on its own texel, so filtering never crosses the horizon.
    return float2(acos(clamp(cosAzimuth, -1.0, 1.0)) / CSAtmosPi,
        row / (textureRows - 1.0));
}

float3 CloudSkySampleSky(float3 direction, float3 sunDirection)
{
    float2 uv = CSAtmosSkyViewUV(normalize(direction), normalize(sunDirection));
    return CS_SAMPLE_SKY_LUT(_SkyViewLUT, CSAtmosTexelUV(uv, _SkyViewLUT_TexelSize)).rgb;
}

void CSAtmosMedium(float heightKm, out float3 scattering, out float3 extinction,
    out float3 rayleigh, out float mie)
{
    float height = max(heightKm, 0.0);
    rayleigh = CSAtmosRayleigh * exp(-height / 8.0);
    mie = CSAtmosMieScattering * exp(-height / 1.2);
    float ozoneDensity = saturate(1.0 - abs(height - 25.0) / 15.0);
    scattering = rayleigh + mie;
    extinction = rayleigh + CSAtmosMieExtinction * exp(-height / 1.2)
        + CSAtmosOzone * ozoneDensity;
}

float CSAtmosRayExit(float3 origin, float3 direction, float radius)
{
    float b = dot(origin, direction);
    float originRadius = length(origin);
    float c = (originRadius - radius) * (originRadius + radius);
    float discriminant = b * b - c;
    return max(0.0, -b + sqrt(max(discriminant, 0.0)));
}

bool CSAtmosGroundDistance(float3 origin, float3 direction, out float distanceKm)
{
    float b = dot(origin, direction);
    float originRadius = length(origin);
    float c = (originRadius - CSAtmosPlanetRadius) * (originRadius + CSAtmosPlanetRadius);
    float discriminant = b * b - c;
    distanceKm = 0.0;
    if (b >= 0.0 || discriminant < 0.0)
        return false;
    // Use the product of the roots for the near root to avoid subtracting
    // almost equal planet-sized numbers at ground level.
    distanceKm = max(0.0, c / max(-b + sqrt(discriminant), 1e-6));
    return true;
}

float3 CSAtmosGroundRadiance(float3 normal, float3 sunDirection, float3 albedo)
{
    float sunMu = dot(normal, sunDirection);
    float3 direct = CloudSkySunTransmittance(0.001, sunMu)
        * max(sunMu, 0.0) / CSAtmosPi;
    // The multiple-scattering LUT stores isotropic radiance. Its hemispherical
    // irradiance is pi*L, cancelled by the Lambertian 1/pi at the ground.
    return albedo * (direct + CSAtmosMultipleScattering(0.0, sunMu));
}

float3 CloudSkyEvaluateAtmosphere(float3 direction, float3 sunDirection,
    float observerHeightKm, int sampleCount, float3 groundAlbedo)
{
    if (_AtmosphereModel > 0.5)
        return CSSpectralEvaluateAtmosphere(direction, sunDirection,
            observerHeightKm, sampleCount, groundAlbedo);
    direction = normalize(direction);
    sunDirection = normalize(sunDirection);
    float3 origin = float3(0.0,
        CSAtmosPlanetRadius + clamp(observerHeightKm, 0.001, 99.0), 0.0);
    float rayLength = CSAtmosRayExit(origin, direction, CSAtmosTopRadius);
    float groundDistance;
    bool hitsGround = CSAtmosGroundDistance(origin, direction, groundDistance);
    if (hitsGround)
        rayLength = min(rayLength, groundDistance);

    int steps = clamp(sampleCount, 4, 64);
    float cosine = clamp(dot(direction, sunDirection), -1.0, 1.0);
    float phaseRayleigh = 3.0 * (1.0 + cosine * cosine) / (16.0 * CSAtmosPi);
    const float g = 0.8;
    float phaseMie = 3.0 * (1.0 - g * g) * (1.0 + cosine * cosine)
        / (8.0 * CSAtmosPi * (2.0 + g * g)
        * pow(max(1.0 + g * g - 2.0 * g * cosine, 1e-4), 1.5));
    float3 radiance = 0.0;
    float3 transmittance = 1.0;

    [loop]
    for (int step = 0; step < 64; ++step)
    {
        if (step >= steps)
            break;
        float t0 = (float)step / steps;
        float t1 = (step + 1.0) / steps;
        float segmentStart = rayLength * t0 * t0;
        float segmentEnd = rayLength * t1 * t1;
        float stepLength = segmentEnd - segmentStart;
        float3 position = origin + direction * ((segmentStart + segmentEnd) * 0.5);
        float radius = length(position);
        float heightKm = max(radius - CSAtmosPlanetRadius, 0.0);
        float sunMu = dot(position / radius, sunDirection);
        float3 scattering;
        float3 extinction;
        float3 rayleigh;
        float mie;
        CSAtmosMedium(heightKm, scattering, extinction, rayleigh, mie);
        float3 source = (rayleigh * phaseRayleigh + mie * phaseMie)
            * CloudSkySunTransmittance(heightKm, sunMu)
            + scattering * CSAtmosMultipleScattering(heightKm, sunMu);
        float3 segmentTransmittance = exp(-extinction * stepLength);
        float3 segmentIntegral = (1.0 - segmentTransmittance) / max(extinction, 1e-7);
        radiance += transmittance * source * segmentIntegral;
        transmittance *= segmentTransmittance;
    }

    if (hitsGround)
    {
        float3 groundNormal = normalize(origin + direction * rayLength);
        radiance += transmittance
            * CSAtmosGroundRadiance(groundNormal, sunDirection, groundAlbedo);
    }
    return max(radiance, 0.0);
}

void CloudSkyEvaluateAerialPerspective(float3 originWS, float3 direction,
    float3 sunDirection, float atmosphereOriginAltitudeMeters, float distanceMeters,
    float strength, out float3 transmission, out float3 radiance)
{
    if (_AtmosphereModel > 0.5)
    {
        CSSpectralAerialPerspective(originWS, direction, sunDirection,
            atmosphereOriginAltitudeMeters, distanceMeters, strength, transmission, radiance);
        return;
    }
    transmission = 1.0;
    radiance = 0.0;
    strength = clamp(strength, 0.0, 4.0);
    if (strength <= 0.0 || distanceMeters <= 0.0)
        return;

    direction = normalize(direction);
    sunDirection = normalize(sunDirection);
    float3 origin = originWS * 0.001 + float3(0.0,
        CSAtmosPlanetRadius + atmosphereOriginAltitudeMeters * 0.001, 0.0);
    float rayLength = min(distanceMeters * 0.001,
        CSAtmosRayExit(origin, direction, CSAtmosTopRadius));
    float groundDistance;
    if (CSAtmosGroundDistance(origin, direction, groundDistance))
        rayLength = min(rayLength, groundDistance);
    if (rayLength <= 0.0)
        return;

    float cosine = clamp(dot(direction, sunDirection), -1.0, 1.0);
    float phaseRayleigh = 3.0 * (1.0 + cosine * cosine) / (16.0 * CSAtmosPi);
    const float g = 0.8;
    float phaseMie = 3.0 * (1.0 - g * g) * (1.0 + cosine * cosine)
        / (8.0 * CSAtmosPi * (2.0 + g * g)
        * pow(max(1.0 + g * g - 2.0 * g * cosine, 1e-4), 1.5));

    // A finite clear-air path at the representative cloud depth, per unit solar energy.
    [unroll]
    for (int stepIndex = 0; stepIndex < 4; ++stepIndex)
    {
        float t0 = stepIndex * 0.25;
        float t1 = (stepIndex + 1.0) * 0.25;
        float segmentStart = rayLength * t0 * t0;
        float segmentEnd = rayLength * t1 * t1;
        float stepLength = segmentEnd - segmentStart;
        float3 position = origin + direction * ((segmentStart + segmentEnd) * 0.5);
        float radius = length(position);
        float heightKm = max(radius - CSAtmosPlanetRadius, 0.0);
        float sunMu = dot(position / radius, sunDirection);
        float3 scattering;
        float3 extinction;
        float3 rayleigh;
        float mie;
        CSAtmosMedium(heightKm, scattering, extinction, rayleigh, mie);
        float3 source = ((rayleigh * phaseRayleigh + mie * phaseMie)
            * CloudSkySunTransmittance(heightKm, sunMu)
            + scattering * CSAtmosMultipleScattering(heightKm, sunMu)) * strength;
        float3 tau = extinction * strength * stepLength;
        float3 segmentTransmittance = exp(-tau);
        // Preserve the thin-medium limit without amplifying cancellation in 1-exp(-tau).
        float3 integralFactor = lerp(
            (1.0 - segmentTransmittance) / max(tau, 1e-6),
            1.0 - tau * 0.5 + tau * tau / 6.0,
            1.0 - step(0.001, tau));
        radiance += transmission * source * stepLength * integralFactor;
        transmission *= segmentTransmittance;
    }
}

float3 CloudSkyEvaluateAtmosphereJittered(float3 direction, float3 sunDirection,
    float observerHeightKm, int sampleCount, float3 groundAlbedo, float stepJitter)
{
    if (_AtmosphereModel > 0.5)
        return CSSpectralEvaluateAtmosphereJittered(direction, sunDirection,
            observerHeightKm, sampleCount, groundAlbedo, stepJitter);
    return CloudSkyEvaluateAtmosphere(direction, sunDirection, observerHeightKm, sampleCount, groundAlbedo);
}

void CloudSkyApplyDualAerialPerspective(float3 originWS, float3 direction,
    float atmosphereOriginAltitudeMeters, float distanceMeters, float strength,
    float3 sunDirection, float3 sunColor, float3 moonDirection, float3 moonColor,
    float targetOpacity, inout float3 targetRadiance)
{
    if (strength <= 0.0 || distanceMeters <= 0.0 || targetOpacity <= 1e-5)
        return;
    if (_AtmosphereModel > 0.5)
    {
        float3 airTransmittance;
        float3 totalInscatter;
        CSSpectralAerialPerspectiveDual(originWS, direction, atmosphereOriginAltitudeMeters,
            distanceMeters, strength, sunDirection, sunColor, moonDirection, moonColor,
            airTransmittance, totalInscatter);
        targetRadiance = targetRadiance * airTransmittance + targetOpacity * totalInscatter;
        return;
    }
    float3 airT, airR;
    CloudSkyEvaluateAerialPerspective(originWS, direction, sunDirection,
        atmosphereOriginAltitudeMeters, distanceMeters, strength, airT, airR);
    targetRadiance = targetRadiance * airT + targetOpacity * airR * sunColor;
    if (any(moonColor > 0.0))
    {
        float3 moonT, moonR;
        CloudSkyEvaluateAerialPerspective(originWS, direction, moonDirection,
            atmosphereOriginAltitudeMeters, distanceMeters, strength, moonT, moonR);
        targetRadiance += targetOpacity * moonR * moonColor;
    }
}

#endif
