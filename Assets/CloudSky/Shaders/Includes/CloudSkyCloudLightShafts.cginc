#ifndef CLOUDSKY_CLOUD_LIGHT_SHAFTS_INCLUDED
#define CLOUDSKY_CLOUD_LIGHT_SHAFTS_INCLUDED

float _CloudLightShafts;

float CSCloudShaftSunOcclusion(float3 position, float3 sunDirection, float time, int sunSteps)
{
    float entry, exit;
    if (!CSCloudCombinedRange(position, sunDirection, entry, exit))
        return 0.0;

    // Cap march span to 16 km so crepuscular rays resolve 1..2 km cumulus gaps cleanly at low sun angles.
    float span = min(exit - entry, 16000.0);
    float stepLength = span / max(sunSteps, 1);
    float opticalDepth = 0.0;
    [loop] for (int index = 0; index < sunSteps; ++index)
    {
        float distance = entry + (index + 0.5) * stepLength;
        float3 samplePosition = position + sunDirection * distance;
        float density = CSCloudDensity(samplePosition, time, 1.0, false);
        opticalDepth += max(density * _Extinction, 0.0) * stepLength;
        if (opticalDepth >= 8.0)
            break;
    }
    return 1.0 - exp(-opticalDepth);
}

float3 CSCloudShaftRadianceLoss(float3 originWS, float3 direction, float3 sunDirection,
    CSCloudResult clouds, float highDistance, float highTransmission)
{
    float3 originKm = originWS * 0.001 + float3(0.0,
        CSSpectralPlanetRadius + _AtmosphereAltitude * 0.001, 0.0);
    float rayLength = min(CSSpectralRayExit(originKm, direction), 75.0);
    float groundDistance;
    if (CSSpectralGroundDistance(originKm, direction, groundDistance))
        rayLength = min(rayLength, groundDistance);
    if (rayLength <= 0.0)
        return 0.0;

    float molecularPhase, aerosolPhase;
    CSSpectralPhases(clamp(dot(direction, sunDirection), -1.0, 1.0), molecularPhase, aerosolPhase);
    float time = CSCloudTime();
    float shaftQual = (_VRChatMirrorMode > 0.5) ? 0.5 : 1.0;
    int viewSteps = (int)clamp(_ViewSteps * 0.25 * shaftQual, 8.0, 32.0);
    int sunSteps = (int)clamp(_LightSteps * shaftQual, 4.0, 12.0);
    float4 lost = 0.0;
    float4 transmission = 1.0;
    [loop] for (int index = 0; index < viewSteps; ++index)
    {
        float t0 = (float)index / viewSteps;
        float t1 = (float)(index + 1) / viewSteps;
        float start = t0 * t0 * rayLength;
        float end = t1 * t1 * rayLength;
        float stepLength = end - start;
        float distance = (start + end) * 0.5;
        float metres = distance * 1000.0;
        float3 position = originKm + direction * distance;
        float radius = length(position);
        float height = max(radius - CSSpectralPlanetRadius, 0.0);
        float mu = dot(position / radius, sunDirection);
        float4 molecular, aerosol, extinction;
        CSSpectralMedium(height, molecular, aerosol, extinction);
        float4 tau = extinction * stepLength;

        // The cloud renderer currently provides one representative depth for each layer.
        float depthFeather = max(stepLength * 500.0, 100.0);
        float visibility = lerp(1.0, clouds.transmittance,
            smoothstep(-depthFeather, depthFeather, metres - clouds.meanDistance));
        visibility *= lerp(1.0, highTransmission,
            smoothstep(-depthFeather, depthFeather, metres - highDistance));
        if (visibility > 0.001 && !CSSpectralPlanetOccludes(height, mu))
        {
            float shadow = CSCloudShaftSunOcclusion(originWS + direction * metres,
                sunDirection, time, sunSteps);
            if (shadow > 0.0)
            {
                float4 direct = CSSpectralLookupTransmittance(height, mu)
                    * (molecular * molecularPhase + aerosol * aerosolPhase);
                // Attenuate direct solar scattering. The existing diffuse sky still fills the shadows.
                float fade = 1.0 - smoothstep(60.0, 75.0, distance);
                lost += transmission * direct * (visibility * shadow * fade) * stepLength
                    * CSSpectralIntegralFactor(tau);
            }
        }
        transmission *= exp(-tau);
    }
    return _CloudLightShafts * CSSpectralUnitSolarRGB(lost);
}

#endif
