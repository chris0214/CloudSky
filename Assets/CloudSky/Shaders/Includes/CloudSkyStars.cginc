#ifndef CLOUDSKY_STARS_INCLUDED
#define CLOUDSKY_STARS_INCLUDED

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
float _StarDensity;
float _StarSize;
float _StarScintillation;
float _StarSeed;
float4 _StarRotation;
float _GalaxyWidth;
float _GalaxyDust;
float _GalaxyDetail;
float _StarSource;
#if defined(SHADER_API_D3D11)
Texture2D _RealStarData;
#else
sampler2D _RealStarData;
#endif
float4 _RealStarData_TexelSize;
float _StarLimitMagnitude;
float _GalaxySource;
sampler2D _ObservedGalaxyTex;
float _GalaxySaturation;
float _GalaxyContrast;
float _GalaxyFineDetail;

static const float CSStarsPi = 3.14159265359;
static const float CSStarsShellRadius = 48.0;
static const float CSStarsReferenceSigma = 0.000436332313;

uint CSStarsHash(uint value)
{
    value ^= value >> 16;
    value *= 0x7FEB352Du;
    value ^= value >> 15;
    value *= 0x846CA68Bu;
    value ^= value >> 16;
    return value;
}

float CSStarsUnit(uint value)
{
    return (value & 0x00FFFFFFu) * (1.0 / 16777216.0);
}

uint CSStarsCellHash(int3 cell, uint seed)
{
    uint3 key = asuint(cell);
    return CSStarsHash(key.x * 0x8DA6B343u ^ key.y * 0xD8163841u
        ^ key.z * 0xCB1AB31Fu ^ seed * 0x9E3779B9u);
}

float3 CSStarsDirection(float3 direction)
{
    // Inverse of Unity's Quaternion.Euler: world Y, then X, then local Z.
    float3 angle = -_StarRotation.xyz * (CSStarsPi / 180.0);
    float3 sine;
    float3 cosine;
    sincos(angle, sine, cosine);
    direction.xz = float2(cosine.y * direction.x + sine.y * direction.z,
                          -sine.y * direction.x + cosine.y * direction.z);
    direction.yz = float2(cosine.x * direction.y - sine.x * direction.z,
                          sine.x * direction.y + cosine.x * direction.z);
    direction.xy = float2(cosine.z * direction.x - sine.z * direction.y,
                          sine.z * direction.x + cosine.z * direction.y);
    return direction;
}

float CSStarsBrightness(float value)
{
    if (value > 0.997)
    {
        float bright = (value - 0.997) / 0.003;
        return 0.9 + 5.0 * bright * bright;
    }
    if (value > 0.94)
    {
        float medium = (value - 0.94) / 0.057;
        return 0.08 + 0.72 * medium * medium;
    }
    return 0.008 + 0.052 * value * value;
}

float3 CSStarsColor(float value)
{
    float3 color = value < 0.7
        ? lerp(float3(0.72, 0.83, 1.0), float3(1.0, 0.98, 0.95), value / 0.7)
        : lerp(float3(1.0, 0.98, 0.95), float3(1.0, 0.81, 0.61), (value - 0.7) / 0.3);
    return color / dot(color, float3(0.2126, 0.7152, 0.0722));
}

float3 CSRealEquatorial(float3 direction)
{
    return normalize(float3(dot(direction, _WorldToEquatorial0.xyz),
        dot(direction, _WorldToEquatorial1.xyz), dot(direction, _WorldToEquatorial2.xyz)));
}

float4 CSRealData(float index)
{
#if defined(SHADER_API_D3D11)
    int idx = max((int)index, 0);
    int width = max((int)_RealStarData_TexelSize.z, 1);
    int2 cell = int2(idx % width, idx / width);
    return _RealStarData.Load(int3(cell, 0));
#else
    float2 cell = float2(fmod(index, _RealStarData_TexelSize.z),
        floor(index / _RealStarData_TexelSize.z));
    return tex2Dlod(_RealStarData, float4((cell + 0.5) * _RealStarData_TexelSize.xy, 0, 0));
#endif
}

float CSRealBucket(float3 direction)
{
    float3 absolute = abs(direction);
    float face;
    float2 uv;
    if (absolute.x >= absolute.y && absolute.x >= absolute.z)
    {
        face = direction.x >= 0.0 ? 0.0 : 1.0;
        uv = direction.zy / absolute.x;
    }
    else if (absolute.y >= absolute.z)
    {
        face = direction.y >= 0.0 ? 2.0 : 3.0;
        uv = direction.xz / absolute.y;
    }
    else
    {
        face = direction.z >= 0.0 ? 4.0 : 5.0;
        uv = direction.xy / absolute.z;
    }
    float2 cell = clamp(floor((uv * 0.5 + 0.5) * 32.0), 0.0, 31.0);
    return face * 1024.0 + cell.y * 32.0 + cell.x;
}

// Relative optical air mass X(theta) toward sine elevation y (Kasten & Young 1989).
float CSStarAirMass(float y)
{
    float elevDeg = asin(clamp(y, 0.0, 1.0)) * (180.0 / CSStarsPi);
    return rcp(max(y, 0.0) + 0.50572 * pow(elevDeg + 6.07995, -1.6364));
}

float CSStarTwinkleHash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

// Unit-variance temporal turbulence wave adapted from Godot-RealisticEnvironments (MIT):
// Three harmonic sines in [1.5..7.0] Hz quantized to a 3600s period so time wraps seamlessly.
float CSStarTwinkleWave(float3 seed, float animTime)
{
    float wrappedTime = fmod(max(animTime, 0.0), 3600.0);
    float sum = 0.0;
    [unroll]
    for (int i = 0; i < 3; ++i)
    {
        float3 s = seed + (float)i * 17.31;
        float freq = round(lerp(1.5, 7.0, CSStarTwinkleHash13(s)) * 3600.0) / 3600.0;
        sum += sin(6.2831853 * (freq * wrappedTime + CSStarTwinkleHash13(s.zxy + 4.7)));
    }
    return sum * 0.8164966;
}

// Energy-conserving log-normal scintillation with low-horizon atmospheric dispersion RGB split (Young 1967):
// Zenith stars twinkle gently in white; near the horizon (airMass > 2) dispersion separates R/G/B light paths.
float3 CSStarScintillationMod(float3 starSeed, float worldElevY, float animTime)
{
    float scint = max(_StarScintillation, 0.0);
    if (scint <= 0.001)
        return 1.0;
    float airMass = CSStarAirMass(worldElevY);
    float spread = min(scint * pow(airMass, 1.5), 0.78);
    float mono = CSStarTwinkleWave(starSeed, animTime);
    float chromaBlend = saturate((airMass - 2.0) / 10.0);
    float3 wave = mono.xxx;
    if (chromaBlend > 0.001)
    {
        float3 rgbWave = float3(
            CSStarTwinkleWave(starSeed + 1.1, animTime),
            CSStarTwinkleWave(starSeed + 2.3, animTime),
            CSStarTwinkleWave(starSeed + 3.7, animTime));
        wave = lerp(mono.xxx, rgbWave, chromaBlend);
    }
    return exp(spread * wave - 0.5 * spread * spread);
}

float3 CSRealStarsRadiance(float3 direction, float rayFootprint, float skyBackground)
{
    if (_RealStarData_TexelSize.z < 4.0)
        return 0.0;
    float3 worldDir = normalize(direction);
    direction = CSRealEquatorial(worldDir);
    float animTime = (_CloudTime >= 0.0) ? _CloudTime : _Time.y;
    float4 bucket = CSRealData(CSRealBucket(direction));
    float size = clamp(_StarSize, 0.008, 0.08) * (CSStarsPi / 180.0);
    // Expanded catalog buckets cover a 0.025-radian support margin.
    float pixelSigma = min(max(rayFootprint, 1e-6) * 0.5, 0.005);
    float variance = size * size + pixelSigma * pixelSigma;
    float3 radiance = 0.0;
    [loop] for (int index = 0; index < min((int)bucket.y, 512); ++index)
    {
        float4 star = CSRealData(bucket.x + index * 2);
        if (star.w > _StarLimitMagnitude)
            break;
        float3 difference = direction - star.xyz;
        float squaredDistance = dot(difference, difference);
        if (squaredDistance > 16.0 * variance)
            continue;
        float3 color = CSRealData(bucket.x + index * 2 + 1).rgb
            * CSStarScintillationMod(star.xyz * 1000.0, worldDir.y, animTime);
        float flux = CSStarsReferenceSigma * CSStarsReferenceSigma
            * 24.0 * pow(10.0, -0.4 * star.w);
    #if defined(_CLOUDSKY_NIGHT_EFFECTS)
        // Per-star contrast control preserves bright stars before faint ones.
        float visibleFlux = flux * max(_StarIntensity, 0.0);
        flux *= visibleFlux / max(visibleFlux + skyBackground * 6e-6, 1e-15);
    #endif
        radiance += color * exp(-0.5 * squaredDistance / variance) * flux / variance;
    }
    return max(radiance * _StarIntensity, 0.0);
}

float3 CSStarsRadiance(float3 direction, float rayFootprint, float skyBackground)
{
    if (_StarsEnabled < 0.5 || _StarIntensity <= 0.0)
        return 0.0;
    if (_StarSource > 0.5)
        return CSRealStarsRadiance(direction, rayFootprint, skyBackground);
    if (_StarDensity <= 0.0)
        return 0.0;

    float3 worldDir = normalize(direction);
    float animTime = (_CloudTime >= 0.0) ? _CloudTime : _Time.y;
    direction = CSStarsDirection(worldDir);
    float3 shellPoint = direction * CSStarsShellRadius;
    int3 center = (int3)floor(shellPoint);
    uint seed = (uint)max(_StarSeed, 0.0);
    float probability = saturate(_StarDensity * 0.32);
    float size = clamp(_StarSize, 0.001, 0.2) * (CSStarsPi / 180.0);
    float pixelVariance = max(rayFootprint * rayFootprint, 1e-12) * 0.25;
    float maximumSigma = 0.2 / CSStarsShellRadius;
    float maximumVariance = maximumSigma * maximumSigma;
    float3 radiance = 0.0;

    // A stationary random volume restricted to a one-unit spherical shell has
    // uniform expected solid-angle density. Projection removes radial parallax.
    [loop]
    for (int z = -1; z <= 1; ++z)
    {
        [loop]
        for (int y = -1; y <= 1; ++y)
        {
            [loop]
            for (int x = -1; x <= 1; ++x)
            {
                int3 cell = center + int3(x, y, z);
                uint key = CSStarsCellHash(cell, seed);
                uint keyY = CSStarsHash(key ^ 0xA341316Cu);
                uint keyZ = CSStarsHash(key ^ 0xC8013EA4u);
                uint selection = CSStarsHash(key ^ 0xAD90777Du);
                if (CSStarsUnit(selection) >= probability)
                    continue;
                float3 candidate = (float3)cell
                    + float3(CSStarsUnit(key), CSStarsUnit(keyY), CSStarsUnit(keyZ));
                float radius = length(candidate);
                if (abs(radius - CSStarsShellRadius) > 0.5)
                    continue;

                float3 starDirection = candidate / radius;
                float3 difference = direction - starDirection;
                float distanceSquared = dot(difference, difference);
                float rank = CSStarsUnit(CSStarsHash(key ^ 0x7E95761Eu));
                float brightness = CSStarsBrightness(rank);
                float spread = lerp(0.8, 1.2, CSStarsUnit(keyZ ^ selection))
                    * (rank > 0.997 ? 1.2 : 1.0);
                float intrinsicVariance = size * size * spread * spread;
                float variance = min(intrinsicVariance + pixelVariance, maximumVariance);
                if (distanceSquared > 16.0 * variance)
                    continue;

                // Broadening the Gaussian lowers its peak by the same area
                // factor, retaining integrated flux through pixel filtering.
                float gaussian = exp(-0.5 * distanceSquared / max(variance, 1e-12));
                float flux = CSStarsReferenceSigma * CSStarsReferenceSigma * brightness;
            #if defined(_CLOUDSKY_NIGHT_EFFECTS)
                float visibleFlux = flux * max(_StarIntensity, 0.0);
                flux *= visibleFlux / max(visibleFlux + skyBackground * 6e-6, 1e-15);
            #endif
                float3 color = CSStarsColor(CSStarsUnit(CSStarsHash(key ^ 0x6C8E9CF5u)))
                    * CSStarScintillationMod(starDirection * 1000.0, worldDir.y, animTime);
                radiance += color * gaussian * flux / max(variance, 1e-12);
            }
        }
    }

    // At very small output sizes the 27-cell footprint cannot retain isolated
    // stars. Fade to their expected unresolved radiance instead of clipping
    // the neighborhood or allowing an unbounded sample count.
    float rawVariance = size * size + pixelVariance;
    float resolvedWeight = min(1.0, maximumVariance * maximumVariance
        / max(rawVariance * rawVariance, 1e-12));
    float meanBrightness = 0.047856;
    float meanRadiance = CSStarsShellRadius * CSStarsShellRadius * probability
        * (2.0 * CSStarsPi) * CSStarsReferenceSigma * CSStarsReferenceSigma * meanBrightness;
    radiance = lerp(meanRadiance * float3(0.986, 0.994, 1.097), radiance, resolvedWeight);
    return max(radiance * _StarIntensity, 0.0);
}

float CSStarsValueNoise(float3 position, uint seed)
{
    int3 cell = (int3)floor(position);
    float3 weight = frac(position);
    weight = weight * weight * (3.0 - 2.0 * weight);
    float x00 = lerp(CSStarsUnit(CSStarsCellHash(cell, seed)),
        CSStarsUnit(CSStarsCellHash(cell + int3(1, 0, 0), seed)), weight.x);
    float x10 = lerp(CSStarsUnit(CSStarsCellHash(cell + int3(0, 1, 0), seed)),
        CSStarsUnit(CSStarsCellHash(cell + int3(1, 1, 0), seed)), weight.x);
    float x01 = lerp(CSStarsUnit(CSStarsCellHash(cell + int3(0, 0, 1), seed)),
        CSStarsUnit(CSStarsCellHash(cell + int3(1, 0, 1), seed)), weight.x);
    float x11 = lerp(CSStarsUnit(CSStarsCellHash(cell + int3(0, 1, 1), seed)),
        CSStarsUnit(CSStarsCellHash(cell + int3(1, 1, 1), seed)), weight.x);
    return lerp(lerp(x00, x10, weight.y), lerp(x01, x11, weight.y), weight.z);
}

float CSStarsFilteredNoise(float3 position, float footprint, uint seed)
{
    float resolved = 1.0 - smoothstep(0.35, 1.0, footprint);
    return lerp(0.5, CSStarsValueNoise(position, seed), resolved);
}

float3 CSGalacticDirection(float3 direction)
{
    float3 equatorial = CSRealEquatorial(normalize(direction));
    // Exact IAU J2000 Equatorial-to-Galactic orthonormal matrix:
    // +X = Galactic Center Sgr A* (l=0, b=0 in Sagittarius/Scorpius), +Y = Cygnus (l=90), +Z = North Galactic Pole (b=+90).
    return normalize(float3(
        dot(equatorial, float3(-0.0548755604, -0.8734370902, -0.4838350155)),
        dot(equatorial, float3(0.4941094279, -0.4448296300, 0.7469822445)),
        dot(equatorial, float3(-0.8676661490, -0.1980763734, 0.4559837762))));
}

float3 CSGalaxyRadiance(float3 direction, float rayFootprint)
{
    if (_GalaxyEnabled < 0.5 || _GalaxyIntensity <= 0.0)
        return 0.0;

    float galMip = clamp(log2(max(rayFootprint * 325.0, 1.0)), 0.0, 8.0);

    // Mode 2: NASA SVS Deep Star Maps 2020 / ESA Gaia DR2 Star-Subtracted Clean HDR Milky Way (milky_way.exr, J2000 Equatorial RA/Dec, ucd/m^2)
    if (_GalaxySource > 1.5)
    {
        float3 eq = CSRealEquatorial(normalize(direction));
        float2 uvEq = float2(frac(atan2(eq.y, eq.x) / (2.0 * CSStarsPi)),
                             0.5 + asin(clamp(eq.z, -1.0, 1.0)) / CSStarsPi);
        // Filter sparse high-latitude V>8 Gaia star Poisson shot-noise via broad scotopic mip (2.40),
        // while blending crisp dust-lane detail mip (1.20) inside dense star clouds (Pipe Nebula / Great Rift):
        float3 nasaBroad = max(tex2Dlod(_ObservedGalaxyTex, float4(uvEq, 0.0, max(galMip, 2.40))).rgb, 0.0);
        float3 nasaDetail = max(tex2Dlod(_ObservedGalaxyTex, float4(uvEq, 0.0, max(galMip, 1.20))).rgb, 0.0);
        float denseBand = smoothstep(95.0, 260.0, dot(nasaBroad, float3(0.2126, 0.7152, 0.0722)));
        float3 nasaUcd = lerp(nasaBroad, nasaDetail, denseBand);
        // Subtract isotropic faint-field star & extragalactic floor (~42 ucd/m^2) so high-latitude space is velvet-black,
        // and normalize into HDR radiance with smooth Sagittarius bulge highlight retention (zero white blowout):
        float3 nasaObs = max(nasaUcd - 42.0, 0.0) * (1.0 / 1750.0);
        nasaObs = nasaObs / (1.0 + nasaObs * 0.68);
        float nasaLum = dot(nasaObs, float3(0.2126, 0.7152, 0.0722));
        nasaObs = max(lerp(nasaLum.xxx, nasaObs, _GalaxySaturation), 0.0);
        return pow(max(nasaObs, 1e-6), max(_GalaxyContrast, 0.01)) * (0.40 * _GalaxyIntensity);
    }

    // Mode 1 (and fallback): ESO Observed Milky Way Panorama in J2000 Galactic coordinates (l, b)
    float3 galactic = CSGalacticDirection(direction);
    float2 uv = float2(frac(0.5 - atan2(galactic.y, galactic.x) / (2.0 * CSStarsPi)),
        0.5 + asin(clamp(galactic.z, -1.0, 1.0)) / CSStarsPi);
    float3 observed = tex2Dlod(_ObservedGalaxyTex, float4(uv, 0.0, galMip)).rgb;
    float luminance = dot(observed, float3(0.2126, 0.7152, 0.0722));
    observed = max(lerp(luminance.xxx, observed, _GalaxySaturation), 0.0);
    [branch] if (_GalaxyFineDetail > 0.0)
    {
        float fine = CSStarsFilteredNoise(galactic * 360.0, rayFootprint * 360.0, 821u)
            + 0.5 * CSStarsFilteredNoise(galactic.yzx * 1100.0, rayFootprint * 1100.0, 907u)
            + 0.25 * CSStarsFilteredNoise(galactic.zxy * 2700.0, rayFootprint * 2700.0, 523u);
        observed *= max(0.0, 1.0 + (fine - 0.875) * _GalaxyFineDetail * 0.35);
    }
    return pow(max(observed, 1e-6), max(_GalaxyContrast, 0.01)) * (0.4 * _GalaxyIntensity);
}

#endif
