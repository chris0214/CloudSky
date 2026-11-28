#ifndef CLOUDSKY_ANVIL_INCLUDED
#define CLOUDSKY_ANVIL_INCLUDED

#if defined(SHADER_API_D3D11)
Texture3D _AnvilSigma;
#else
sampler3D _AnvilSigma;
#endif
float4 _AnvilVolumeMin;
float4 _AnvilVolumeSize;
float _AnvilDensity;
float _AnvilUdsEnabled;
float4 _AnvilScatter;

bool CSAnvilUsesUds()
{
    return _AnvilUdsEnabled > 0.5 && NnkHasAnyActiveClouds();
}

float CSAnvilCellSize(float cells)
{
    return max(_AnvilScatter.x / cells, _AnvilVolumeSize.x * 1.12);
}

float3 CSAnvilVolumeUV(float3 position)
{
    float3 p = float3(position.x, CSCloudAltitude(position), position.z);
    float3 uv = (p - _AnvilVolumeMin.xyz) / max(_AnvilVolumeSize.xyz, 1.0);
    [branch] if (_AnvilScatter.y <= 1.0) return uv;

    float cells = ceil(sqrt(_AnvilScatter.y));
    float cellSize = CSAnvilCellSize(cells);
    float2 relative = p.xz - (_AnvilVolumeMin.xz + 0.5 * _AnvilVolumeSize.xz)
        + 0.5 * cells * cellSize;
    float2 cell = floor(relative / cellSize);
    if (any(cell < 0.0) || any(cell >= cells)) return -1.0;
    float slot = fmod(cell.x + cell.y * cells + _AnvilScatter.z, cells * cells);
    if (slot >= _AnvilScatter.y) return -1.0;

    float3 random = frac(sin((slot + _AnvilScatter.z * 3.19) * float3(12.9898, 78.233, 45.164))
        * 43758.5453);
    float2 offset = (random.xy - 0.5) * 0.85 * (cellSize - _AnvilVolumeSize.x);
    float widthScale = lerp(0.72, 1.0, random.x);
    float heightScale = lerp(0.78, 1.0, random.y);
    float2 local = (relative - (cell + 0.5) * cellSize - offset) / (_AnvilVolumeSize.xz * widthScale);
    if (random.z < 0.5) local = local.yx;
    local.x = frac(random.z * 2.0) < 0.5 ? -local.x : local.x;
    uv.xz = local + 0.5;
    uv.y /= heightScale;
    return uv;
}

float CSAnvilDensity(float3 position)
{
    float3 uv = CSAnvilVolumeUV(position);
    [branch] if (any(uv <= 0.0) || any(uv >= 1.0)) return 0.0;
#if defined(SHADER_API_D3D11)
    float sigma = _AnvilSigma.SampleLevel(cloudSky_Linear_Clamp_sampler, uv, 0.0).r;
#else
    float sigma = tex3Dlod(_AnvilSigma, float4(uv, 0.0)).r;
#endif
    return max(sigma, 0.0) * _AnvilDensity / max(_Extinction, 0.000001);
}

bool CSAnvilRange(float3 origin, float3 direction, out float start, out float end)
{
    float top = _AnvilVolumeMin.y + _AnvilVolumeSize.y;
    if (!CSCloudLayerRange(origin, direction, max(0.0, _AnvilVolumeMin.y), top, start, end))
        return false;
    float2 lower = _AnvilVolumeMin.xz - origin.xz;
    float2 upper = lower + _AnvilVolumeSize.xz;
    [branch] if (_AnvilScatter.y > 1.0)
    {
        float cells = ceil(sqrt(_AnvilScatter.y));
        float2 center = 0.5 * (lower + upper);
        float extent = 0.5 * cells * CSAnvilCellSize(cells);
        lower = center - extent;
        upper = center + extent;
    }
    float2 slopeXZ = direction.xz;
    [unroll] for (int axis = 0; axis < 2; ++axis)
    {
        float slope = slopeXZ[axis];
        if (abs(slope) < 0.000001)
        {
            if (lower[axis] > 0.0 || upper[axis] < 0.0) return false;
        }
        else
        {
            float a = lower[axis] / slope;
            float b = upper[axis] / slope;
            start = max(start, min(a, b));
            end = min(end, max(a, b));
        }
    }
    return end > start;
}
#endif
