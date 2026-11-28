#ifndef CLOUDSKY_REFERENCE_CLOUDS_INCLUDED
#define CLOUDSKY_REFERENCE_CLOUDS_INCLUDED

UNITY_DECLARE_TEX3D(_ReferenceShapeTex);
UNITY_DECLARE_TEX3D_NOSAMPLER(_ReferenceDetailTex);
UNITY_DECLARE_TEX2D_NOSAMPLER(_ReferenceCloudMap);
UNITY_DECLARE_TEX2D_NOSAMPLER(_ReferenceVariationMap);
UNITY_DECLARE_TEX2D_NOSAMPLER(_ReferenceTurbulenceMap);
UNITY_DECLARE_TEX2D(_ReferenceHeightLayers);
UNITY_DECLARE_TEX2D_NOSAMPLER(_ReferenceHeightParameters);
float4 _ReferenceCoverage;
float4 _ReferenceCoverageVariation;
float4 _ReferenceHeightVariation;
float4 _ReferenceShapeWeights;
float4 _ReferenceDetailWeights;
float4 _ReferenceDensityHeight;
float4 _ReferenceScales;
float4 _ReferenceMapOffset;
float _ReferenceAnvil;
float _ReferenceTurbulence;
float _ReferenceWindSkew;
float _ReferenceDetailStrength;
float4 _ReferenceStormBody;
float4 _ReferenceStormRegion;
float4 _ReferenceSculpt;
float4 _ReferenceVolume;
float4 _ReferenceFairWeather;
float4 _ReferenceFairWeatherScales;
float _ReferenceShapeResolution;
float _ReferenceDetailResolution;

float CSReferenceRemap(float value, float low)
{
    return saturate((value - low) / max(1.0 - low, 0.0001));
}

float2 CSReferenceCurveUV(float height)
{
    // Tables include both endpoints, with 512 samples at texel centres.
    return float2((saturate(height) * 511.0 + 0.5) / 512.0, 0.5);
}

#if defined(_CLOUDSKY_REFERENCE_ART)
float CSReferenceStormTower(float3 positionWS, float time, float h, float region,
                           float2 mapPosition, float2 warp, float localTop,
                           float mip, float detailMip, bool detailed)
{
    float height = min(max(_ReferenceStormBody.y, 0.45), max(localTop - 0.02, 0.45));
    if (_ReferenceStormBody.x <= 0.0 || region <= 0.0 || h >= height)
        return 0.0;
    float width = lerp(_ReferenceStormBody.z, 1.0, smoothstep(0.25, 0.65, h));
    float2 delta = (mapPosition - _ReferenceStormRegion.xy) / max(_ReferenceStormRegion.zw, 100.0);
    delta = delta / max(width, 0.15) + (warp - 0.5) * _ReferenceTurbulence * 0.3;
    float support = smoothstep(0.0, 0.18, region)
        * (1.0 - smoothstep(0.72, 1.1, length(delta)));
    if (support <= 0.0)
        return 0.0;
    // Stretch the accepted cumulus field upward inside the crown's own region.
    float3 samplePosition = positionWS;
    samplePosition.y += h * _CloudThickness * (1.0 / height - 1.0);
    float4 weather = float4(lerp(0.74, 0.98, smoothstep(0.25, 0.65, h)), 0.5, 0.9, 1.0);
    float shapeMip = mip + log2(max(_ShapeResolution, 1.0) / max(_ReferenceShapeResolution, 1.0));
    float fineMip = detailMip + log2(max(_DetailResolution, 1.0) / max(_ReferenceDetailResolution, 1.0));
    return CSCloudFairWeatherDensity(samplePosition, weather, time, shapeMip, fineMip, detailed)
        * support * _ReferenceStormBody.x;
}
#endif

float CSReferenceCloudDensity(float3 positionWS, float time, float mip, float detailMip, bool detailed)
{
    float h = (CSCloudAltitude(positionWS) - _CloudBase) / max(_CloudThickness, 1.0);
    if (h <= 0.0 || h >= 1.0 || _Coverage <= 0.0)
        return 0.0;

    // UE coordinates are X/Y horizontal and Z vertical; Unity uses X/Z and Y.
    float3 p = (positionWS + _CloudSeedOffset.xyz).xzy;
    float2 drift = CSCloudWind(time);
    float2 heading = _Wind.xy / max(length(_Wind.xy), 0.001);
    float2 mapUV = (p.xy + drift) / max(_ReferenceScales.x, 1000.0)
                 + _ReferenceMapOffset.xy + heading * _ReferenceWindSkew * h;
    float4 map = UNITY_SAMPLE_TEX2D_SAMPLER_LOD(_ReferenceCloudMap, _ReferenceShapeTex, mapUV, 0);
    float4 variation = UNITY_SAMPLE_TEX2D_SAMPLER_LOD(_ReferenceVariationMap, _ReferenceShapeTex,
        (p.xy + drift) / max(_ReferenceScales.y, 1000.0) + _ReferenceMapOffset.xy, 0);
    float4 coverage = max(_ReferenceCoverage, 0.0);
    float4 heightVariation = max(_ReferenceHeightVariation, 0.0);
    float3 shapeUV = (p + float3(drift, 0.0)) / max(_BaseScale, 100.0);
    float4 shape = UNITY_SAMPLE_TEX3D_LOD(_ReferenceShapeTex, shapeUV, max(mip, 0.0));
    float4 layerHeight = h;
    float bodyHeight = h;
    float lobe = 1.0;
#if defined(_CLOUDSKY_REFERENCE_ART)
    if (_ReferenceVolume.x > 0.0 || _ReferenceVolume.y > 0.0)
    {
        float scale = max(_ReferenceVolume.z, 100.0);
        float volumeMip = max(mip + log2(max(_BaseScale, 100.0) / scale), 0.0);
        float2 horizontal = (p.xy + drift) / scale;
        float4 broad = UNITY_SAMPLE_TEX3D_LOD(_ReferenceShapeTex,
            float3(horizontal * 0.317, 0.371), volumeMip);
        float baseShift = _ReferenceVolume.y * lerp(0.1, 1.0, broad.g);
        float localRoof = 1.0 - _ReferenceVolume.x * lerp(0.05, 0.25, broad.b);
        bodyHeight = (h - baseShift) / max(localRoof - baseShift, 0.35);
        layerHeight.rgb = bodyHeight;
        float3 lobeUV = (p + float3(drift, 0.0)) / scale
            + (shape.gba - 0.5) * _ReferenceTurbulence * 0.6;
        float3 lobes = UNITY_SAMPLE_TEX3D_LOD(_ReferenceShapeTex, lobeUV, volumeMip).gba;
        lobe = dot(lobes, float3(0.625, 0.25, 0.125));
    }
#endif
    // Reuse the body noise for a varying storm crown, keeping the original
    // footprint while avoiding a height curve extruded into an opaque slab.
    float crown = saturate(dot(shape.gba, float3(0.65, 0.25, 0.10)));
    float localTop = lerp(1.0, lerp(0.60, 0.98, crown),
        saturate(heightVariation.a * 2.0));
    float crownHeight = h;
    float crownTop = localTop;
#if defined(_CLOUDSKY_REFERENCE_ART)
    crownHeight = (h - _ReferenceStormBody.w) / max(1.0 - _ReferenceStormBody.w, 0.25);
    crownTop = _ReferenceStormBody.w + (1.0 - _ReferenceStormBody.w) * localTop;
#endif
    layerHeight.a = crownHeight / localTop;
    heightVariation.a *= 1.0 - saturate(_ReferenceAnvil);
    float4 threshold = 1.0 - lerp(coverage, 1.0 - heightVariation, layerHeight);
    float4 potential = float4(map.rgb * lerp(1.0, variation.rgb,
        saturate(_ReferenceCoverageVariation.rgb)), map.a * coverage.a) - threshold;
#if defined(_CLOUDSKY_REFERENCE_ART)
    if (_ReferenceVolume.w > 0.0)
    {
        float2 delta = (mapUV * max(_ReferenceScales.x, 1000.0) - _ReferenceStormRegion.xy)
            / max(_ReferenceStormRegion.zw, 100.0);
        float crownSupport = 1.0 - smoothstep(0.85, 1.6, length(delta));
        potential.a *= lerp(1.0, crownSupport, _ReferenceVolume.w);
    }
#endif
    potential.a -= saturate(_ReferenceAnvil) * 0.65
        * (1.0 - smoothstep(0.10, 0.55, layerHeight.a));
    potential *= step(0.00001, coverage);
    float2 curveUV = CSReferenceCurveUV(bodyHeight);
    float4 layers = max(UNITY_SAMPLE_TEX2D_LOD(_ReferenceHeightLayers, curveUV, 0), 0.0);
    float2 parameterUV = curveUV;
#if defined(_CLOUDSKY_REFERENCE_ART)
    if (_ReferenceStormBody.w > 0.0)
    {
        float2 stormUV = CSReferenceCurveUV(crownHeight);
        layers.a = max(UNITY_SAMPLE_TEX2D_LOD(_ReferenceHeightLayers, stormUV, 0).a, 0.0)
            * smoothstep(_ReferenceStormBody.w, _ReferenceStormBody.w + 0.025, h);
        if (potential.a * layers.a > max(max(potential.r * layers.r,
            potential.g * layers.g), potential.b * layers.b))
            parameterUV = stormUV;
    }
#endif
    layers.a *= 1.0 - smoothstep(localTop - 0.14, localTop, crownHeight);
    float4 baseLayers = potential * layers;
#if defined(_CLOUDSKY_REFERENCE_ART)
    if (_ReferenceVolume.x > 0.0)
        baseLayers.rgb = max(potential.rgb - (1.0 - lobe) * _ReferenceVolume.x * 0.65, 0.0) * layers.rgb;
#endif
    float baseDensity = max(max(baseLayers.r, baseLayers.g), max(baseLayers.b, baseLayers.a));
    float towerDensity = 0.0;
#if defined(_CLOUDSKY_REFERENCE_ART)
    towerDensity = CSReferenceStormTower(positionWS, time, h, map.a * saturate(coverage.a),
        mapUV * max(_ReferenceScales.x, 1000.0), shape.gb, crownTop, mip, detailMip, detailed);
    if (baseDensity > 0.0 && _ReferenceSculpt.x > 0.0)
    {
        float scale = max(_ReferenceSculpt.y, 100.0);
        float structureMip = mip + log2(max(_BaseScale, 100.0) / scale);
        float3 structureUV = (p + float3(drift, 0.0)) / scale
            + (shape.gba - 0.5) * _ReferenceTurbulence * 0.3;
        float3 structure = UNITY_SAMPLE_TEX3D_LOD(_ReferenceShapeTex,
            structureUV, max(structureMip, 0.0)).gba;
        float recess = 1.0 - dot(structure, float3(0.65, 0.25, 0.10));
        baseDensity -= recess * _ReferenceSculpt.x * 0.12 * smoothstep(0.02, 0.2, h);
    }
#endif
    if (baseDensity <= 0.0)
        return towerDensity;

    float4 parameters = UNITY_SAMPLE_TEX2D_SAMPLER_LOD(_ReferenceHeightParameters, _ReferenceHeightLayers, parameterUV, 0);
    float low = -(1.0 - dot(shape.gba, _ReferenceShapeWeights.gba));
    float shapeRemap = saturate((shape.r * (_ReferenceShapeWeights.r - 0.5) - low)
        / max(1.0 - low, 0.0001));
    float body = CSReferenceRemap(baseDensity,
        shapeRemap * lerp(1.0, parameters.r, saturate(_ReferenceAnvil)));
    if (detailed && body > 0.0)
    {
        float2 turbulenceUV = p.xy / max(_ReferenceScales.z, 100.0);
        float3 turbulence = (UNITY_SAMPLE_TEX2D_SAMPLER_LOD(_ReferenceTurbulenceMap,
            _ReferenceShapeTex, turbulenceUV, 0).rgb * 2.0 - 1.0)
            * _ReferenceTurbulence * parameters.b;
        float3 detailUV = (p + float3(0, 0, time * _Wind.w)) / max(_DetailScale, 25.0) + turbulence;
        float3 detailSample = UNITY_SAMPLE_TEX3D_SAMPLER_LOD(_ReferenceDetailTex,
            _ReferenceShapeTex, detailUV, max(detailMip, 0.0)).rgb;
        float detail = dot(detailSample, _ReferenceDetailWeights.rgb);
        detail = lerp(detail, 1.0 - detail, saturate(h * 20.0));
        float erosion = detail * 0.2 * lerp(1.0, parameters.g, saturate(_ReferenceAnvil));
        body = CSReferenceRemap(body, erosion * saturate(_ReferenceDetailStrength));
#if defined(_CLOUDSKY_REFERENCE_ART)
        if (_ReferenceSculpt.z > 0.0 && body > 0.0)
        {
            float scale = max(_ReferenceSculpt.w, 25.0);
            float fineMip = detailMip + log2(max(_DetailScale, 25.0) / scale);
            float3 fineUV = (p + float3(drift, time * _Wind.w)) / scale + turbulence;
            float3 fine = UNITY_SAMPLE_TEX3D_SAMPLER_LOD(_ReferenceDetailTex,
                _ReferenceShapeTex, fineUV, max(fineMip, 0.0)).rgb;
            float boundary = 1.0 - smoothstep(0.12, 0.45, body);
            body = CSReferenceRemap(body, dot(fine, float3(0.625, 0.25, 0.125))
                * _ReferenceSculpt.z * 0.12 * boundary);
        }
#endif
    }
    float alpha = saturate(parameters.a) * 2.0;
    float extinction = lerp(lerp(_ReferenceDensityHeight.x, _ReferenceDensityHeight.y,
        saturate(alpha)), _ReferenceDensityHeight.z, saturate(alpha - 1.0));
    // UE supplies extinction per metre. The shared integrator multiplies by
    // _Extinction, so divide here rather than applying it twice.
    float density = body * max(extinction, 0.0) * max(_Density, 0.0) * saturate(_Coverage)
        / max(_Extinction, 0.0001);
#if defined(_CLOUDSKY_REFERENCE_ART)
    // Union in density space: one integration and one shared shadow field.
    return max(density, towerDensity);
#else
    return density;
#endif
}

#if defined(_CLOUDSKY_REFERENCE_ART)
float CSReferenceFairWeatherDensity(float3 positionWS, float time, float mip, float detailMip, bool detailed)
{
    if (_ReferenceFairWeather.x <= 0.0 || _ReferenceFairWeather.w <= 0.0 || _Coverage <= 0.0)
        return 0.0;
    float shapeMip = mip + log2(max(_BaseScale, 100.0) * _ShapeResolution
        / max(_ReferenceFairWeatherScales.x * _ReferenceShapeResolution, 1.0));
    float fineMip = detailMip + log2(max(_DetailScale, 25.0) * _DetailResolution
        / max(_ReferenceFairWeatherScales.y * _ReferenceDetailResolution, 1.0));
    float4 weather = CSFairWeatherMap(positionWS, time, _ReferenceFairWeatherScales.z);
    return CSCloudFairWeatherField(positionWS, weather, time, shapeMip, fineMip, detailed,
        _ReferenceFairWeather, _ReferenceFairWeatherScales.xy) * saturate(_Coverage) * max(_Density, 0.0);
}
#endif
#endif
