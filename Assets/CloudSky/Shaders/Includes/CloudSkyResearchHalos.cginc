#ifndef CLOUDSKY_RESEARCH_HALOS_INCLUDED
#define CLOUDSKY_RESEARCH_HALOS_INCLUDED

UNITY_DECLARE_TEX2DARRAY(_ResearchHaloAtlas);
float4 _ResearchHaloUv;
float4 _ResearchHaloGain;
float4 _ResearchHaloRareGain;
float4 _ResearchHaloDiffuseGain;
float4 _IceHaloRingRotation;

float2 CSResearchHaloAtlasUv(float2 disk, float vertical)
{
    float radius = acos(saturate(abs(vertical))) * (2.0 / UNITY_PI);
    return _ResearchHaloUv.yz + disk * (radius * _ResearchHaloUv.x / max(length(disk), 1e-5));
}

float3 CSResearchHaloRadiance(float3 direction, float3 sunDirection)
{
    if (!any(_ResearchHaloGain) && !any(_ResearchHaloRareGain) && !any(_ResearchHaloDiffuseGain))
        return 0;

    float2 forward = dot(sunDirection.xz, sunDirection.xz) > 1e-8
        ? normalize(sunDirection.xz) : float2(0, 1);
    float2 disk = float2(dot(direction.xz, float2(forward.y, -forward.x)), dot(direction.xz, forward));
    float2 uv = CSResearchHaloAtlasUv(disk, direction.y);
    float cosine = _IceHaloRingRotation.x;
    float sine = _IceHaloRingRotation.y;
    bool freeRotateRare = _IceHaloRingRotation.z > 0.5;
    float vertical = direction.y * cosine + disk.y * sine;
    float2 ringUv = CSResearchHaloAtlasUv(float2(disk.x, disk.y * cosine - direction.y * sine), vertical);
    float2 rareUv = freeRotateRare ? ringUv : uv;
    float rareVertical = freeRotateRare ? vertical : direction.y;
    float3 radiance = 0;
    [branch] if (direction.y >= 0 && _ResearchHaloGain.x > 0)
    {
        if (vertical >= 0)
            radiance += UNITY_SAMPLE_TEX2DARRAY_LOD(_ResearchHaloAtlas, float3(ringUv, 0), 0).rgb * _ResearchHaloGain.x;
    }
    [unroll]
    for (int arc0 = 1; arc0 < 4; ++arc0)
    {
        [branch] if (rareVertical >= 0 && _ResearchHaloGain[arc0] > 0)
            radiance += UNITY_SAMPLE_TEX2DARRAY_LOD(_ResearchHaloAtlas, float3(rareUv, arc0), 0).rgb
                * _ResearchHaloGain[arc0];
    }
    [branch] if (_ResearchHaloUv.w > 0)
    {
        float lowerOffset = rareVertical < 0 ? 7 : 0;
        [unroll]
        for (int arc1 = 0; arc1 < 4; ++arc1)
        {
            [branch] if (_ResearchHaloRareGain[arc1] > 0)
                radiance += UNITY_SAMPLE_TEX2DARRAY_LOD(_ResearchHaloAtlas, float3(rareUv, arc1 + 4 + lowerOffset), 0).rgb
                    * _ResearchHaloRareGain[arc1];
        }
        [unroll]
        for (int arc2 = 0; arc2 < 3; ++arc2)
        {
            [branch] if (_ResearchHaloDiffuseGain[arc2] > 0)
                radiance += UNITY_SAMPLE_TEX2DARRAY_LOD(_ResearchHaloAtlas, float3(rareUv, arc2 + 8 + lowerOffset), 0).rgb
                    * _ResearchHaloDiffuseGain[arc2];
        }
    }
    return radiance;
}

#endif
