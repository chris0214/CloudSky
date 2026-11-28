#ifndef CLOUDSKY_NEAR_SHAFTS_INCLUDED
#define CLOUDSKY_NEAR_SHAFTS_INCLUDED

float _CloudSkyShaftHaze;
static const float CSNearShaftRangeKm = 12.0;

float3 CSNearShafts(float3 origin, float3 ray, float3 sun, float reach,
    float2 cloudDistanceKm, float2 cloudTransmission, out float surface)
{
    surface = 1.0;
    reach = min(reach, CSNearShaftRangeKm);
    if (_CloudSkyShaftHaze <= 0.0 || reach <= 0.0 || sun.y <= 0.0)
        return 0.0;

    float3 planetOrigin = origin * 0.001 + float3(0.0,
        CSSpectralPlanetRadius + _AtmosphereAltitude * 0.001, 0.0);
    float ground;
    if (CSSpectralGroundDistance(planetOrigin, ray, ground))
        reach = min(reach, ground);

    // Use a broader phase for the low-altitude mist than for the background aerosol.
    sun = normalize(sun + float3(0.0, 1e-6, 0.0));
    const float g = 0.62;
    float phaseDenominator = max(1.0 + g * g - 2.0 * g * dot(ray, sun), 1e-4);
    float mistPhase = (1.0 - g * g) / (4.0 * CSSpectralPi * phaseDenominator * sqrt(phaseDenominator));
    float4 radiance = 0.0;
    float4 airTransmission = 1.0;
    float hazeTransmission = 1.0;
    const int steps = 56;
    [loop] for (int i = 0; i < steps; ++i)
    {
        float start = reach * (i * i) / (steps * steps);
        float end = reach * ((i + 1) * (i + 1)) / (steps * steps);
        float segment = end - start;
        float distance = 0.5 * (start + end);
        float3 p = planetOrigin + ray * distance;
        float radius = length(p);
        float height = max(radius - CSSpectralPlanetRadius, 0.0);
        float mu = dot(p / radius, sun);
        float4 molecular, aerosol, extinction;
        CSSpectralMedium(height, molecular, aerosol, extinction);
        float haze = 0.12 * _CloudSkyShaftHaze * exp(-height / 1.0)
            * (1.0 - smoothstep(6.0, CSNearShaftRangeKm, distance));
        float hazeTau = haze * segment;
        // A cloud between the camera and this segment attenuates its contribution.
        float2 cloudWeight = smoothstep(-0.5 * segment, 0.5 * segment, distance - cloudDistanceKm);
        float2 visibility = lerp(1.0, cloudTransmission, cloudWeight);
        float sliceTransmission = exp(-hazeTau);
        float weight = visibility.x * visibility.y * (1.0 - sliceTransmission);
        if (weight > 0.00001 && !CSSpectralPlanetOccludes(height, mu))
        {
            float sunlight = CS_NEAR_CLOUD_TRANSMISSION(origin + ray * (distance * 1000.0), sun);
            float4 direct = CSSpectralLookupTransmittance(height, mu);
            radiance += airTransmission * direct * (hazeTransmission * weight * sunlight * mistPhase * 0.95);
        }
        surface -= weight * hazeTransmission;
        hazeTransmission *= sliceTransmission;
        airTransmission *= exp(-extinction * segment);
    }
    surface = saturate(surface);
    return CSSpectralUnitSolarRGB(radiance);
}

#endif
