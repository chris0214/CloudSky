#ifndef CLOUDSKY_CLOUD_BODY_INCLUDED
#define CLOUDSKY_CLOUD_BODY_INCLUDED

sampler3D _CloudBodyTex;
float4 _CloudBodyCenter;
float4 _CloudBodySize;
float4 _CloudBodyYaw;
float4 _CloudBodyResolution;
float _CloudBodyDensity;
float _CloudBodyTopAltitude;

float3 CSCloudBodyInverseRotate(float3 value)
{
    return float3(value.x * _CloudBodyYaw.x - value.z * _CloudBodyYaw.y,
                  value.y, value.x * _CloudBodyYaw.y + value.z * _CloudBodyYaw.x);
}

float3 CSCloudBodyUV(float3 positionWS)
{
    return CSCloudBodyInverseRotate(positionWS - _CloudBodyCenter.xyz)
        / max(_CloudBodySize.xyz, 1.0) + 0.5;
}

bool CSCloudBodySlab(float origin, float direction, float halfSize,
                     inout float entry, inout float exit)
{
    if (abs(direction) < 1e-8)
        return abs(origin) <= halfSize;
    float a = (-halfSize - origin) / direction;
    float b = (halfSize - origin) / direction;
    entry = max(entry, min(a, b));
    exit = min(exit, max(a, b));
    return exit > entry;
}

bool CSCloudBodyRange(float3 originWS, float3 direction, float maximumDistance,
                      out float entry, out float exit)
{
    float3 origin = CSCloudBodyInverseRotate(originWS - _CloudBodyCenter.xyz);
    // Rotation preserves world metres. Do not normalize a size-scaled ray.
    float3 ray = CSCloudBodyInverseRotate(direction);
    float3 halfSize = _CloudBodySize.xyz * 0.5;
    entry = 0.0;
    exit = maximumDistance;
    if (!CSCloudBodySlab(origin.x, ray.x, halfSize.x, entry, exit)
        || !CSCloudBodySlab(origin.y, ray.y, halfSize.y, entry, exit)
        || !CSCloudBodySlab(origin.z, ray.z, halfSize.z, entry, exit))
        return false;
    float3 originPS = originWS + float3(0.0, CS_EARTH_RADIUS, 0.0);
    float groundFloorY = min(_WeatherSpecialAtmos.w, originWS.y - 8.0);
    float groundRadius = max(CS_EARTH_RADIUS + groundFloorY, 1000.0);
    float2 ground = CSCloudSphereIntersection(originPS, direction, groundRadius);
    if (ground.x > 0.0)
        exit = min(exit, ground.x);
    return exit > entry;
}

float CSCloudBodyMip(float footprint)
{
    float3 texelsPerMeter = _CloudBodyResolution.xyz / max(_CloudBodySize.xyz, 1.0);
    float finest = max(texelsPerMeter.x, max(texelsPerMeter.y, texelsPerMeter.z));
    return clamp(log2(max(footprint * finest, 1.0)), 0.0, _CloudBodyResolution.w);
}

float CSCloudBodyDensityAt(float3 positionWS, float mip)
{
    float3 uv = CSCloudBodyUV(positionWS);
    if (any(uv <= 0.0) || any(uv >= 1.0))
        return 0.0;
    return max(tex3Dlod(_CloudBodyTex,
        float4(uv, clamp(mip, 0.0, _CloudBodyResolution.w))).r, 0.0)
        * _Density * _CloudBodyDensity;
}

#endif
