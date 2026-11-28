#ifndef CLOUD_SKY_CLOUD_CORE_INCLUDED
#define CLOUD_SKY_CLOUD_CORE_INCLUDED

float CSCloudCoreResidualScale(float3 positionWS, float3 sunDirection, float time,
    float mip, float sunOpticalDepth, float amount)
{
    if (amount <= 0.0 || sunOpticalDepth <= 2.0) return 1.0;

    const float pathLength = 300.0;
    const float radius = 120.0;
    const int taps = 12;
    const float stepLength = pathLength / taps;
    float receiverDepth = CS_CLOUD_CORE_SIGMA(positionWS, time, mip) * pathLength;
    float mask = smoothstep(0.18, 0.7, receiverDepth) * smoothstep(2.0, 6.0, sunOpticalDepth);
    if (mask <= 0.0) return 1.0;

    // Remove the broad light slope using four neighboring paths parallel to the sun ray.
    float signZ = sunDirection.z < 0.0 ? -1.0 : 1.0;
    float basisScale = -1.0 / (signZ + sunDirection.z);
    float crossTerm = sunDirection.x * sunDirection.y * basisScale;
    float3 tangent = radius * float3(1.0 + signZ * sunDirection.x * sunDirection.x * basisScale,
        signZ * crossTerm, -signZ * sunDirection.x);
    float3 bitangent = radius * float3(crossTerm, signZ + sunDirection.y * sunDirection.y * basisScale,
        -sunDirection.y);
    float3 stepVector = sunDirection * stepLength;
    float centerDepth = 0.0, sideDepthSum = 0.0;
    [loop] for (int ray = 0; ray < 5; ++ray)
    {
        float3 rayStart = positionWS;
        if (ray > 0)
        {
            float3 offset = ray <= 2 ? tangent : bitangent;
            rayStart += (ray == 1 || ray == 3) ? offset : -offset;
        }
        float sigmaSum = 0.0;
        [loop] for (int tap = 0; tap < taps; ++tap)
            sigmaSum += CS_CLOUD_CORE_SIGMA(rayStart + (tap + 0.5) * stepVector, time, mip);
        float depth = sigmaSum * stepLength;
        if (ray == 0) centerDepth = depth;
        else sideDepthSum += depth;
    }

    float residual = centerDepth - 0.25 * sideDepthSum;
    float logContrast = clamp(-0.035 * residual, -0.55, 0.55);
    // Balance the shade retained in the recesses against the lifted neighboring lobes.
    return lerp(1.0, exp(logContrast + 0.05), mask * saturate(amount));
}

#endif
