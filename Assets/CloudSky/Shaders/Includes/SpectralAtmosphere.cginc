#ifndef CLOUDSKY_SPECTRAL_ATMOSPHERE_INCLUDED
#define CLOUDSKY_SPECTRAL_ATMOSPHERE_INCLUDED

// SPDX-FileCopyrightText: 2022 Fernando Garcia Linan
// SPDX-FileCopyrightText: 2011-2025 Blender Authors
// SPDX-License-Identifier: MIT
// Adapted from Blender's MIT-licensed spectral sky by Fernando Garcia Linan.
// See ThirdParty/SpectralAtmosphere.NOTICE.md for the source and full license.
// The four components represent 630, 560, 490 and 430 nm, including texture alpha.
float _AtmosphereModel;
float _AirDensity;
float _AerosolDensity;
float _OzoneDensity;
// x: Aerosol Scale Height (km, default 0.80), y: Aerosol Single-Scattering Albedo (default 0.972),
// z: Physical Solar Limb Darkening & Horizon Refraction [0..1], w: Clear-Sky 3D Scene Aerial Perspective [0..2]
float4 _AtmosphereParams;
#if defined(SHADER_API_D3D11)
// Unconditionally share one linear-clamp sampler across all sky LUTs on D3D11 so every
// cloud, night, aurora, star, and halo combination stays comfortably under the 16-sampler limit.
#define CS_HAS_SHARED_CLAMP_SAMPLER 1
SamplerState cloudSky_Linear_Clamp_sampler;
#define CS_DECLARE_SKY_LUT(textureName) Texture2D textureName
#define CS_SAMPLE_SKY_LUT(textureName, uv) textureName.SampleLevel(cloudSky_Linear_Clamp_sampler, uv, 0.0)
#else
#define CS_DECLARE_SKY_LUT(textureName) sampler2D textureName
#define CS_SAMPLE_SKY_LUT(textureName, uv) tex2Dlod(textureName, float4(uv, 0.0, 0.0))
#endif
CS_DECLARE_SKY_LUT(_SpectralTransmittanceLUT);
float4 _SpectralTransmittanceLUT_TexelSize;
CS_DECLARE_SKY_LUT(_SpectralMultiScatteringLUT);
float4 _SpectralMultiScatteringLUT_TexelSize;

static const float CSSpectralPi = 3.14159265359;
// Unified 6360 km planetary radius shared with CloudSkyAtmosphere and CloudSkyClouds.
static const float CSSpectralPlanetRadius = 6360.0;
static const float CSSpectralTopRadius = 6460.0;
static const float CSSpectralHorizonDistanceSq = CSSpectralTopRadius * CSSpectralTopRadius - CSSpectralPlanetRadius * CSSpectralPlanetRadius;
static const float CSSpectralHorizonDistanceMax = 1132.2543884; // sqrt(6460^2 - 6360^2) km
// Pre-integrated 4-band continuous spectral quadrature over [380..725] nm:
// Band 0: [608..725] nm (629nm Red-Crimson), Band 1: [534..608] nm (572nm Amber-Green),
// Band 2: [478..534] nm (506nm Cyan-Sky),    Band 3: [380..478] nm (448nm Royal-Blue + Violet).
// Integrates CIE 1931 2-deg CMFs * ASTM G-173 AM0 solar irradiance continuously per partition,
// eliminating the legacy 430nm monochromatic delta-spike negative-green violet shift in Blue Hour.
static const float4 CSSpectralSolarIrradiance = float4(1.0, 1.0, 1.0, 1.0);
static const float3 CSSpectralSolarRGB = float3(1.0, 1.0, 1.0);

float4 CSSpectralRGBTo4Band(float3 rgb)
{
    rgb = saturate(rgb);
    return float4(
        rgb.r,
        0.28 * rgb.r + 0.72 * rgb.g,
        0.54 * rgb.g + 0.46 * rgb.b,
        0.04 * rgb.g + 0.96 * rgb.b);
}

float3 CSSpectralToRGB(float4 spectrum)
{
    // Exact row-sum-normalized CIE 1931 -> Linear sRGB (D65) pre-integrated 4-band reconstruction:
    // Unobstructed solar white (1, 1, 1, 1) maps to exact (1.0, 1.0, 1.0).
    return float3(
        dot(float4( 0.66714122,  0.61653275, -0.32171290,  0.03803893), spectrum),
        dot(float4(-0.04500709,  0.67115691,  0.43884161, -0.06499144), spectrum),
        dot(float4(-0.01112712, -0.11003088,  0.13671324,  0.98444476), spectrum));
}

float3 CSSpectralUnitSolarRGB(float4 relativeSpectrum)
{
    return max(CSSpectralToRGB(relativeSpectrum), 0.0);
}

void CSSpectralMedium(float heightKm, out float4 molecularScattering,
    out float4 aerosolScattering, out float4 extinction)
{
    float height = max(heightKm, 0.0);
    // Bucholtz (1995) / Bodhaine et al. (1999) Rayleigh cross-sections integrated over the 4 visual bands
    // with US Standard Atmosphere 1976 non-isothermal barometric profile:
    molecularScattering = float4(0.00668813, 0.00993950, 0.01636516, 0.02686574)
        * exp(-0.07771971 * pow(height, 1.16364243)) * max(_AirDensity, 0.0);
    // Serdyuchenko / Gorshelev (2014) 300 DU Ozone Chappuis + Huggins band peaking around 25.1 km:
    float logHeight = log(max(height, 1e-4));
    float ozoneProfile = exp(-(logHeight - 3.22261) * (logHeight - 3.22261)
        * 5.55555555 - logHeight);
    float4 ozoneAbsorption = float4(0.03732409, 0.04627869,
        0.01827928, 0.00382872) * ozoneProfile * max(_OzoneDensity, 0.0);
    // Parametric vertical aerosol scale height (km) & single-scattering albedo (SSA):
    float aeroScaleH = (_AtmosphereParams.x > 0.05) ? clamp(_AtmosphereParams.x, 0.30, 3.50) : 0.80;
    float aeroSSA = (_AtmosphereParams.y > 0.05) ? clamp(_AtmosphereParams.y, 0.70, 0.999) : 0.972;
    float aerosolProfile = (exp(-height / aeroScaleH) + 1.46188144e-14)
        * max(_AerosolDensity, 0.0);
    float4 aeroExtBase = float4(0.02224650, 0.02439897, 0.02744995, 0.03084093) * aerosolProfile;
    aerosolScattering = aeroExtBase * aeroSSA;
    float4 aerosolAbsorption = aeroExtBase * (1.0 - aeroSSA) * float4(0.84, 0.94, 1.06, 1.18);
    extinction = molecularScattering + aerosolScattering + aerosolAbsorption
        + ozoneAbsorption;
}

bool CSSpectralPlanetOccludes(float heightKm, float cosine)
{
    float height = max(heightKm, 0.0);
    float radius = CSSpectralPlanetRadius + height;
    float horizon = -sqrt(height * (2.0 * CSSpectralPlanetRadius + height)) / radius;
    return cosine < 0.0 && cosine <= horizon;
}

float CSSpectralRayExit(float3 origin, float3 direction)
{
    float b = dot(origin, direction);
    float radius = length(origin);
    float c = (radius - CSSpectralTopRadius) * (radius + CSSpectralTopRadius);
    return max(0.0, -b + sqrt(max(b * b - c, 0.0)));
}

bool CSSpectralGroundDistance(float3 origin, float3 direction, out float distanceKm)
{
    float b = dot(origin, direction);
    float radius = length(origin);
    float c = (radius - CSSpectralPlanetRadius) * (radius + CSSpectralPlanetRadius);
    float discriminant = b * b - c;
    distanceKm = 0.0;
    if (b >= 0.0 || discriminant < 0.0)
        return false;
    distanceKm = max(0.0, c / max(-b + sqrt(discriminant), 1e-6));
    return true;
}

float4 CSSpectralIntegrateTransmittanceSamples(float heightKm, float cosine, int samples);
float4 CSSpectralIntegrateTransmittanceUnoccluded(float heightKm, float cosine, int samples);

// Bruneton (2017, BSD-3-Clause) / Hillaire (2020, MIT) horizon-aware non-linear transmittance LUT mapping:
// Allocates 100% of [0,1]^2 texels to non-occluded sky rays and concentrates resolution along grazing twilight horizons.
float2 CSSpectralTransmittanceParamsToUv(float heightKm, float cosine)
{
    float height = clamp(heightKm, 0.0, CSSpectralTopRadius - CSSpectralPlanetRadius);
    float radius = CSSpectralPlanetRadius + height;
    float rho = sqrt(max(height * (2.0 * CSSpectralPlanetRadius + height), 0.0));
    float discriminant = radius * radius * (cosine * cosine - 1.0) + CSSpectralTopRadius * CSSpectralTopRadius;
    float d = max(0.0, -radius * cosine + sqrt(max(discriminant, 0.0)));
    float dMin = CSSpectralTopRadius - radius;
    float dMax = rho + CSSpectralHorizonDistanceMax;
    float xMu = saturate((d - dMin) / max(dMax - dMin, 1e-5));
    float xR = saturate(rho / CSSpectralHorizonDistanceMax);
    return float2(xMu, xR);
}

void CSSpectralUvToTransmittanceParams(float2 unitUv, out float heightKm, out float cosine)
{
    unitUv = saturate(unitUv);
    float rho = CSSpectralHorizonDistanceMax * unitUv.y;
    float radius = sqrt(CSSpectralPlanetRadius * CSSpectralPlanetRadius + rho * rho);
    heightKm = clamp(radius - CSSpectralPlanetRadius, 0.0, CSSpectralTopRadius - CSSpectralPlanetRadius);
    float dMin = CSSpectralTopRadius - radius;
    float dMax = rho + CSSpectralHorizonDistanceMax;
    float d = dMin + unitUv.x * (dMax - dMin);
    cosine = (d <= 1e-6) ? 1.0 : (CSSpectralHorizonDistanceSq - rho * rho - d * d) / (2.0 * radius * d);
    cosine = clamp(cosine, -1.0, 1.0);
}

float CSSpectralSunCosineToMultiScatteringU(float sunCosine)
{
    sunCosine = clamp(sunCosine, -1.0, 1.0);
    float absMu = abs(sunCosine);
    float warped = (sqrt(0.1225 + 5.4 * absMu) - 0.35) * 0.5;
    return saturate(0.5 + 0.5 * (sunCosine >= 0.0 ? warped : -warped));
}

float CSSpectralMultiScatteringUToSunCosine(float unitU)
{
    float s = clamp(2.0 * saturate(unitU) - 1.0, -1.0, 1.0);
    float absS = abs(s);
    float mu = (absS * absS + 0.35 * absS) / 1.35;
    return clamp(s >= 0.0 ? mu : -mu, -1.0, 1.0);
}

// Minimal 1-instruction fallback used ONLY when a raw Inspector thumbnail renders before _SpectralTransmittanceLUT (256x128) is attached:
float4 CSSpectralAnalyticTransmittanceFallback(float grazingCos)
{
    return exp(-float4(0.08, 0.12, 0.19, 0.29) / max(grazingCos, 0.03));
}

float4 CSSpectralLookupTransmittance(float heightKm, float cosine)
{
    if (CSSpectralPlanetOccludes(heightKm, cosine))
        return 0.0;
    if (_SpectralTransmittanceLUT_TexelSize.z <= 4.0)
        return CSSpectralAnalyticTransmittanceFallback(cosine);
    float2 uv = CSSpectralTransmittanceParamsToUv(heightKm, cosine);
    uv = uv * (1.0 - _SpectralTransmittanceLUT_TexelSize.xy)
        + 0.5 * _SpectralTransmittanceLUT_TexelSize.xy;
    return CS_SAMPLE_SKY_LUT(_SpectralTransmittanceLUT, uv);
}

// Evaluates solar direct transmittance with finite +/-0.266 deg solar-disk penumbra across Earth's curved limb,
// eliminating hard point-light terminator steps in the Belt of Venus and high-altitude twilight clouds.
float4 CSSpectralLookupSolarTransmittance(float heightKm, float cosine)
{
    float height = max(heightKm, 0.0);
    float radius = CSSpectralPlanetRadius + height;
    float horizon = -sqrt(height * (2.0 * CSSpectralPlanetRadius + height)) / radius;
    const float solarSinHalf = 0.00465; // sin(0.2665 deg)
    float penumbra = smoothstep(horizon - solarSinHalf, horizon + solarSinHalf, cosine);
    if (penumbra <= 1e-5)
        return 0.0;
    float grazingCos = max(cosine, horizon + 1e-4);
    if (_SpectralTransmittanceLUT_TexelSize.z <= 4.0)
        return CSSpectralAnalyticTransmittanceFallback(grazingCos) * penumbra;
    float2 uv = CSSpectralTransmittanceParamsToUv(height, grazingCos);
    uv = uv * (1.0 - _SpectralTransmittanceLUT_TexelSize.xy)
        + 0.5 * _SpectralTransmittanceLUT_TexelSize.xy;
    return CS_SAMPLE_SKY_LUT(_SpectralTransmittanceLUT, uv) * penumbra;
}

float4 CSSpectralIntegrateTransmittanceUnoccluded(float heightKm, float cosine, int samples)
{
    cosine = clamp(cosine, -1.0, 1.0);
    float3 origin = float3(0.0, CSSpectralPlanetRadius + max(heightKm, 0.001), 0.0);
    // At the LUT pole, reciprocal/FMA rounding can produce cosine > 1.
    // A positive radicand also avoids the DX11 fast-sqrt zero/NaN path.
    float horizontal = sqrt(max((1.0 - cosine) * (1.0 + cosine), 1e-8));
    float3 direction = normalize(float3(horizontal, cosine, 0.0));
    float distanceKm = CSSpectralRayExit(origin, direction);
    float4 opticalDepth = 0.0;
    [loop]
    for (int sampleIndex = 0; sampleIndex < 64; ++sampleIndex)
    {
        if (sampleIndex >= samples)
            break;
        float start = (float)sampleIndex / samples;
        float end = (sampleIndex + 1.0) / samples;
        start *= start * distanceKm;
        end *= end * distanceKm;
        float3 position = origin + direction * ((start + end) * 0.5);
        float4 molecular;
        float4 aerosol;
        float4 extinction;
        CSSpectralMedium(length(position) - CSSpectralPlanetRadius,
            molecular, aerosol, extinction);
        opticalDepth += extinction * (end - start);
    }
    return exp(-opticalDepth);
}

float4 CSSpectralIntegrateTransmittanceSamples(float heightKm, float cosine, int samples)
{
    if (CSSpectralPlanetOccludes(heightKm, cosine))
        return 0.0;
    return CSSpectralIntegrateTransmittanceUnoccluded(heightKm, cosine, samples);
}

float4 CSSpectralIntegrateTransmittance(float heightKm, float cosine)
{
    return CSSpectralIntegrateTransmittanceSamples(heightKm, cosine, 64);
}

float4 CSSpectralIntegralFactor(float4 tau)
{
    float4 exact = (1.0 - exp(-tau)) / max(tau, 1e-6);
    float4 thin = 1.0 - tau * 0.5 + tau * tau / 6.0;
    return lerp(thin, exact, step(0.001, tau));
}

// Hillaire (2020) 4-wavelength Spectral Multi-Scattering integrator (64 Fibonacci directions x 24 steps).
// Solves exact infinite-order isotropic scattering geometric series F_ms = L_2nd / (1 - f_ms) using real ground albedo.
float4 CSSpectralIntegrateMultiScattering(float heightKm, float sunCosine, float3 groundAlbedoRGB)
{
    float height = clamp(heightKm, 0.001, 99.999);
    float3 origin = float3(0.0, CSSpectralPlanetRadius + height, 0.0);
    float sinSun = sqrt(max(1.0 - sunCosine * sunCosine, 0.0));
    float3 sunDirection = float3(sinSun, sunCosine, 0.0);
    float4 groundAlbedo = CSSpectralRGBTo4Band(groundAlbedoRGB);

    float4 meanLuminance = 0.0;
    float4 meanFeedback = 0.0;
    const float goldenAngle = 2.39996322972865332;
    const float isotropicPhase = 1.0 / (4.0 * CSSpectralPi);
    const int dirCount = 64;
    const int stepCount = 24;

    [loop]
    for (int sampleIdx = 0; sampleIdx < dirCount; ++sampleIdx)
    {
        float y = 1.0 - 2.0 * ((float)sampleIdx + 0.5) / (float)dirCount;
        float radial = sqrt(max(1.0 - y * y, 0.0));
        float phi = (float)sampleIdx * goldenAngle;
        float3 direction = float3(radial * cos(phi), y, radial * sin(phi));

        float rayLength = CSSpectralRayExit(origin, direction);
        float groundDistance;
        bool hitsGround = CSSpectralGroundDistance(origin, direction, groundDistance);
        if (hitsGround)
            rayLength = min(rayLength, groundDistance);

        float stepLength = rayLength / (float)stepCount;
        float4 viewTransmittance = 1.0;
        float4 luminance = 0.0;
        float4 feedback = 0.0;

        [loop]
        for (int s = 0; s < stepCount; ++s)
        {
            float3 position = origin + direction * (((float)s + 0.5) * stepLength);
            float radius = length(position);
            float h = max(radius - CSSpectralPlanetRadius, 0.0);
            float localSunMu = dot(position / radius, sunDirection);
            float4 molecular, aerosol, extinction;
            CSSpectralMedium(h, molecular, aerosol, extinction);
            float4 scattering = molecular + aerosol;
            float4 sunTransmittance = CSSpectralLookupSolarTransmittance(h, localSunMu);
            float4 tau = extinction * stepLength;
            float4 scatteringIntegral = scattering * stepLength * CSSpectralIntegralFactor(tau);
            feedback += viewTransmittance * scatteringIntegral;
            luminance += viewTransmittance * scatteringIntegral * sunTransmittance * isotropicPhase;
            viewTransmittance *= exp(-tau);
        }

        if (hitsGround)
        {
            float3 normal = normalize(origin + direction * rayLength);
            float groundSunMu = dot(normal, sunDirection);
            float4 groundDirect = CSSpectralLookupSolarTransmittance(0.001, groundSunMu)
                * (max(groundSunMu, 0.0) / CSSpectralPi);
            luminance += viewTransmittance * groundAlbedo * groundDirect;
            feedback += viewTransmittance * groundAlbedo;
        }

        meanLuminance += luminance * (1.0 / (float)dirCount);
        meanFeedback += feedback * (1.0 / (float)dirCount);
    }

    float4 denominator = max(1.0 - meanFeedback, 0.02);
    return max(meanLuminance / denominator, 0.0);
}

float4 CSSpectralMultipleScattering(float heightKm, float sunCosine)
{
    if (_SpectralMultiScatteringLUT_TexelSize.z > 4.0)
    {
        float2 uv = float2(CSSpectralSunCosineToMultiScatteringU(sunCosine),
            saturate(sqrt(max(heightKm, 0.0) / 100.0)));
        uv = uv * (1.0 - _SpectralMultiScatteringLUT_TexelSize.xy)
            + 0.5 * _SpectralMultiScatteringLUT_TexelSize.xy;
        return CS_SAMPLE_SKY_LUT(_SpectralMultiScatteringLUT, uv);
    }
    // Fallback only before GPU Multi-Scattering LUT is attached.
    float radius = CSSpectralPlanetRadius + max(heightKm, 0.001);
    float planetSolidAngle = 2.0 * CSSpectralPi
        * (1.0 - sqrt(saturate(1.0 - CSSpectralPlanetRadius * CSSpectralPlanetRadius
            / (radius * radius))));
    float4 groundToSample = CSSpectralLookupTransmittance(0.0, 1.0)
        / max(CSSpectralLookupTransmittance(heightKm, 1.0), 1e-6);
    float4 ground = (0.3 / CSSpectralPi) * (planetSolidAngle / (4.0 * CSSpectralPi))
        * CSSpectralLookupTransmittance(0.0, sunCosine)
        * groundToSample * max(sunCosine, 0.0);
    float4 atmosphere = 0.02 * float4(0.217, 0.347, 0.594, 1.0)
        / (1.0 + 5.0 * exp(-17.92 * sunCosine));
    return atmosphere + ground;
}

float4 CSSpectralSource(float3 position, float3 sunDirection,
    float molecularPhase, float aerosolPhase, out float4 extinction)
{
    float radius = length(position);
    float heightKm = max(radius - CSSpectralPlanetRadius, 0.0);
    float cosine = dot(position / radius, sunDirection);
    float4 molecular;
    float4 aerosol;
    CSSpectralMedium(heightKm, molecular, aerosol, extinction);
    float4 direct = CSSpectralLookupSolarTransmittance(heightKm, cosine);
    float4 multiple = CSSpectralMultipleScattering(heightKm, cosine);
    return molecular * (molecularPhase * direct + multiple)
        + aerosol * (aerosolPhase * direct + multiple);
}

float CSSpectralPhaseHG(float mu, float g)
{
    float g2 = g * g;
    float denom = max(1.0 + g2 - 2.0 * g * mu, 1e-4);
    return (1.0 - g2) / (4.0 * CSSpectralPi * denom * sqrt(denom));
}

float CSSpectralPhaseDraine(float mu, float g, float alpha)
{
    float g2 = g * g;
    float denom = max(1.0 + g2 - 2.0 * g * mu, 1e-4);
    float hg = (1.0 - g2) / (4.0 * CSSpectralPi * denom * sqrt(denom));
    return hg * (1.0 + alpha * mu * mu) / (1.0 + alpha * (1.0 + 2.0 * g2) / 3.0);
}

void CSSpectralPhases(float cosine, out float molecularPhase, out float aerosolPhase)
{
    // Chandrasekhar (1960) / Bucholtz (1995) anisotropic N2/O2 Rayleigh phase with King depolarization factor (rho_n = 0.0279),
    // strictly normalized over 4*pi sr:
    molecularPhase = 3.0 * (1.01415 + 0.98585 * cosine * cosine) / (16.0 * CSSpectralPi);
    // Jendersie & d'Eon (2023) HG-Draine atmospheric aerosol phase (strictly normalized over 4*pi):
    aerosolPhase = lerp(CSSpectralPhaseHG(cosine, 0.82), CSSpectralPhaseDraine(cosine, 0.52, 1.6), 0.38);
}

float CSSpectralRayWarp(float u)
{
    // Hybrid troposphere-stratosphere quadrature: preserves fine near-camera boundary-layer sampling
    // while tightening 500..900 km stratospheric ozone / Belt-of-Venus step spacing by ~40% vs pure u^2.
    return u * (0.38 + 0.62 * u);
}

float3 CSSpectralEvaluateAtmosphereJittered(float3 direction, float3 sunDirection,
    float observerHeightKm, int sampleCount, float3 groundAlbedo, float stepJitter)
{
    direction = normalize(direction);
    sunDirection = normalize(sunDirection);
    float3 origin = float3(0.0,
        CSSpectralPlanetRadius + clamp(observerHeightKm, 0.001, 99.0), 0.0);
    float rayLength = CSSpectralRayExit(origin, direction);
    float groundDistance;
    bool hitsGround = CSSpectralGroundDistance(origin, direction, groundDistance);
    if (hitsGround)
        rayLength = min(rayLength, groundDistance);
    float molecularPhase;
    float aerosolPhase;
    CSSpectralPhases(dot(direction, sunDirection), molecularPhase, aerosolPhase);
    int steps = clamp(sampleCount, 4, 64);
    float invSteps = 1.0 / (float)steps;
    float jitter = clamp(stepJitter, 0.08, 0.92);
    float4 radiance = 0.0;
    float4 transmission = 1.0;
    [loop]
    for (int sampleIndex = 0; sampleIndex < 64; ++sampleIndex)
    {
        if (sampleIndex >= steps)
            break;
        float u0 = (float)sampleIndex * invSteps;
        float u1 = ((float)sampleIndex + 1.0) * invSteps;
        float uMid = ((float)sampleIndex + jitter) * invSteps;
        float start = CSSpectralRayWarp(u0) * rayLength;
        float end = CSSpectralRayWarp(u1) * rayLength;
        float mid = CSSpectralRayWarp(uMid) * rayLength;
        float stepLength = end - start;
        float3 position = origin + direction * mid;
        float4 extinction;
        float4 source = CSSpectralSource(position, sunDirection,
            molecularPhase, aerosolPhase, extinction);
        float4 tau = extinction * stepLength;
        radiance += transmission * source * stepLength * CSSpectralIntegralFactor(tau);
        transmission *= exp(-tau);
    }
    float3 result = CSSpectralUnitSolarRGB(radiance);
    if (hitsGround)
    {
        float3 normal = normalize(origin + direction * rayLength);
        float sunCosine = dot(normal, sunDirection);
        float4 direct = CSSpectralLookupSolarTransmittance(0.001, sunCosine)
            * (max(sunCosine, 0.0) / CSSpectralPi);
        float4 ambient = 0.0;
        if (_AirDensity > 0.0 || _AerosolDensity > 0.0)
            ambient = CSSpectralMultipleScattering(0.001, sunCosine);
        result += groundAlbedo * CSSpectralUnitSolarRGB(transmission * (direct + ambient));
    }
    return max(result, 0.0);
}

float3 CSSpectralEvaluateAtmosphere(float3 direction, float3 sunDirection,
    float observerHeightKm, int sampleCount, float3 groundAlbedo)
{
    return CSSpectralEvaluateAtmosphereJittered(direction, sunDirection,
        observerHeightKm, sampleCount, groundAlbedo, 0.5);
}

void CSSpectralAerialPerspective(float3 originWS, float3 direction, float3 sunDirection,
    float atmosphereOriginAltitudeMeters, float distanceMeters, float strength,
    out float3 transmissionRGB, out float3 radianceRGB)
{
    transmissionRGB = 1.0;
    radianceRGB = 0.0;
    strength = clamp(strength, 0.0, 4.0);
    if (strength <= 0.0 || distanceMeters <= 0.0)
        return;
    direction = normalize(direction);
    sunDirection = normalize(sunDirection);
    float3 origin = originWS * 0.001 + float3(0.0,
        CSSpectralPlanetRadius + atmosphereOriginAltitudeMeters * 0.001, 0.0);
    float rayLength = min(distanceMeters * 0.001, CSSpectralRayExit(origin, direction));
    float groundDistance;
    if (CSSpectralGroundDistance(origin, direction, groundDistance))
        rayLength = min(rayLength, groundDistance);
    if (rayLength <= 0.0)
        return;
    float molecularPhase;
    float aerosolPhase;
    CSSpectralPhases(dot(direction, sunDirection), molecularPhase, aerosolPhase);
    float4 transmission = 1.0;
    float4 radiance = 0.0;
    [unroll]
    for (int sampleIndex = 0; sampleIndex < 8; ++sampleIndex)
    {
        float u0 = sampleIndex / 8.0;
        float u1 = (sampleIndex + 1.0) / 8.0;
        float start = CSSpectralRayWarp(u0) * rayLength;
        float end = CSSpectralRayWarp(u1) * rayLength;
        float stepLength = end - start;
        float3 position = origin + direction * ((start + end) * 0.5);
        float4 extinction;
        float4 source = CSSpectralSource(position, sunDirection,
            molecularPhase, aerosolPhase, extinction) * strength;
        float4 tau = extinction * strength * stepLength;
        radiance += transmission * source * stepLength * CSSpectralIntegralFactor(tau);
        transmission *= exp(-tau);
    }
    transmissionRGB = saturate(CSSpectralUnitSolarRGB(transmission));
    radianceRGB = CSSpectralUnitSolarRGB(radiance);
}

// Single-pass 4-band spectral dual-source (Sun + Moon) aerial perspective:
// Evaluates medium geometry & transmittance ONCE per layer instead of twice at dusk/night,
// and skips solar LUT lookups when the sun is deep below Earth's twilight horizon.
void CSSpectralAerialPerspectiveDual(float3 originWS, float3 direction,
    float atmosphereOriginAltitudeMeters, float distanceMeters, float strength,
    float3 sunDirection, float3 sunColor, float3 moonDirection, float3 moonColor,
    out float3 transmissionRGB, out float3 totalInscatterRGB)
{
    transmissionRGB = 1.0;
    totalInscatterRGB = 0.0;
    strength = clamp(strength, 0.0, 4.0);
    if (strength <= 0.0 || distanceMeters <= 0.0)
        return;
    direction = normalize(direction);
    float3 origin = originWS * 0.001 + float3(0.0,
        CSSpectralPlanetRadius + atmosphereOriginAltitudeMeters * 0.001, 0.0);
    float rayLength = min(distanceMeters * 0.001, CSSpectralRayExit(origin, direction));
    float groundDistance;
    if (CSSpectralGroundDistance(origin, direction, groundDistance))
        rayLength = min(rayLength, groundDistance);
    if (rayLength <= 0.0)
        return;

    bool evalSun = any(sunColor > 0.0) && (sunDirection.y > -0.24);
    bool evalMoon = any(moonColor > 0.0) && (moonDirection.y > -0.18);
    float sunMolPhase = 0.0, sunAeroPhase = 0.0;
    float moonMolPhase = 0.0, moonAeroPhase = 0.0;
    if (evalSun)
        CSSpectralPhases(dot(direction, sunDirection), sunMolPhase, sunAeroPhase);
    if (evalMoon)
        CSSpectralPhases(dot(direction, moonDirection), moonMolPhase, moonAeroPhase);

    float4 transmission = 1.0;
    float4 sunRadiance4 = 0.0;
    float4 moonRadiance4 = 0.0;
    [loop]
    for (int sampleIndex = 0; sampleIndex < 8; ++sampleIndex)
    {
        float u0 = sampleIndex / 8.0;
        float u1 = (sampleIndex + 1.0) / 8.0;
        float start = CSSpectralRayWarp(u0) * rayLength;
        float end = CSSpectralRayWarp(u1) * rayLength;
        float stepLength = end - start;
        float3 position = origin + direction * ((start + end) * 0.5);
        float radius = length(position);
        float heightKm = max(radius - CSSpectralPlanetRadius, 0.0);
        float3 upUnit = position / radius;

        float4 molecular, aerosol, extinction;
        CSSpectralMedium(heightKm, molecular, aerosol, extinction);
        float4 tau = extinction * strength * stepLength;
        float4 segWeight = transmission * (strength * stepLength) * CSSpectralIntegralFactor(tau);

        if (evalSun)
        {
            float sunCos = dot(upUnit, sunDirection);
            float4 sunDirT = CSSpectralLookupSolarTransmittance(heightKm, sunCos);
            float4 sunMulti = CSSpectralMultipleScattering(heightKm, sunCos);
            sunRadiance4 += segWeight * (molecular * (sunMolPhase * sunDirT + sunMulti)
                + aerosol * (sunAeroPhase * sunDirT + sunMulti));
        }
        if (evalMoon)
        {
            float moonCos = dot(upUnit, moonDirection);
            float4 moonDirT = CSSpectralLookupSolarTransmittance(heightKm, moonCos);
            float4 moonMulti = CSSpectralMultipleScattering(heightKm, moonCos);
            moonRadiance4 += segWeight * (molecular * (moonMolPhase * moonDirT + moonMulti)
                + aerosol * (moonAeroPhase * moonDirT + moonMulti));
        }
        transmission *= exp(-tau);
    }
    transmissionRGB = saturate(CSSpectralUnitSolarRGB(transmission));
    totalInscatterRGB = CSSpectralUnitSolarRGB(sunRadiance4) * sunColor
                      + CSSpectralUnitSolarRGB(moonRadiance4) * moonColor;
}

#endif
