#ifndef CLOUDSKY_CLOUD_FAMILIES_INCLUDED
#define CLOUDSKY_CLOUD_FAMILIES_INCLUDED

sampler2D _CloudFamilyProfileTex;
float _CloudFamilyProfileValid;
float _LayerConnectivity;
float _LayerUndulation;
float _CloudBaseVariation;
float _ScudAmount;
float _TowerSpread;
float _FairWeatherRefinement;
float _CloudDetailCarving;
#if defined(_CLOUDSKY_DETAIL_WARP)
float _CloudDetailWarp;
#endif
#if defined(_CLOUDSKY_MEDIUM_RECESS)
float _CloudMediumRecess;
#endif

#if defined(_CLOUDSKY_STORM_CLOUDS)
float4 CSFamilyRandom(float2 cell)
{
    float4 n = float4(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)),
                     dot(cell, float2(419.2, 371.9)), dot(cell, float2(173.8, 589.1)));
    return frac(sin(n + float4(0.31, 1.73, 2.59, 3.97)) * 43758.5453);
}
#endif

#if defined(_CLOUDSKY_LAYERED_CLOUDS) || defined(_CLOUDSKY_STORM_CLOUDS)
float CSFamilyLayoutNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float4 corners = float4(dot(cell, float2(127.1, 311.7)),
        dot(cell + float2(1, 0), float2(127.1, 311.7)),
        dot(cell + float2(0, 1), float2(127.1, 311.7)),
        dot(cell + float2(1, 1), float2(127.1, 311.7)));
    float4 values = frac(sin(corners + 0.31) * 43758.5453);
    return lerp(lerp(values.x, values.y, f.x), lerp(values.z, values.w, f.x), f.y);
}

float2 CSFamilyLayoutPosition(float2 p)
{
    p = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
    float2 warp = float2(CSFamilyLayoutNoise(p * 0.47 + float2(3.1, 7.9)),
                        CSFamilyLayoutNoise(p * 0.47 + float2(11.7, 2.3)));
    return p + (warp - 0.5) * (0.65 + saturate(_Turbulence) * 1.4);
}

float CSFamilyRegion(float2 p)
{
    float2 rotated = float2(p.x * 0.6 + p.y * 0.8, -p.x * 0.8 + p.y * 0.6);
    float field = CSFamilyLayoutNoise(p) * 0.62
        + CSFamilyLayoutNoise(rotated * 2.13 + float2(7.3, 19.1)) * 0.28
        + CSFamilyLayoutNoise(p * 4.31 + float2(23.7, 5.9)) * 0.10;
    return saturate((field - 0.16) / 0.68);
}

float3 CSFamilyProfile(float height, float coverage, float shape)
{
    if (_CloudFamilyProfileValid > 0.5)
    {
        float u = saturate(coverage);
#if defined(_CLOUDSKY_MIXED_CLOUDS)
        // Clamp within a family tile so bilinear filtering cannot sample its neighbor.
        u = ((shape - 7.0) * 64.0 + clamp(u * 64.0, 0.5, 63.5)) / 320.0;
#endif
        return tex2Dlod(_CloudFamilyProfileTex,
            float4(u, saturate(height), 0, 0)).rgb;
    }
    float bottom = smoothstep(0.0, max(_BaseSoftness, 0.005), height);
    float top = 1.0 - smoothstep(1.0 - max(_TopSoftness, 0.02), 1.0, height);
    return float3(bottom * top, 1.0, lerp(0.35, 1.0, height));
}
#endif

#if defined(_CLOUDSKY_LAYERED_CLOUDS) || defined(_CLOUDSKY_STORM_CLOUDS) || defined(_CLOUDSKY_DEFAULT_CLOUDS)
float4 CSFamilyShape(float3 relative, float altitude, float localHeight, float mip)
{
    float scale = max(_BaseScale, 100.0);
    float3 uv = relative / scale;
    uv.y = altitude / (scale * max(_VerticalStretch, 0.25)) + 0.379;
    float bottomNoise = 1.0 - saturate(_BottomFlattening)
        * (1.0 - smoothstep(0.06, 0.34, localHeight));
    uv.y = lerp(0.379, uv.y, bottomNoise);
    float2 wind = normalize(_Wind.xy + float2(0.00001, 0));
    uv.xz += wind * localHeight * localHeight * _HeightShear;
    float3 warp = tex3Dlod(_ShapeTex,
        float4(uv * 0.43 + float3(0.13, 0.71, 0.29), max(mip - 1.0, 0.0))).gba - 0.5;
    uv += warp * _Turbulence * lerp(0.14, 0.45, localHeight);
    return tex3Dlod(_ShapeTex, float4(uv, max(mip, 0.0)));
}

float CSFamilyDetail(float density, float3 relative, float time, float height, float mip,
                     float erosionScale, bool detailed, float4 field)
{
    if (density <= 0.0 || !detailed || _DetailStrength <= 0.001)
        return density;
    float3 uv = relative / max(_DetailScale, 25.0);
    uv.y += time * _Wind.w / max(_DetailScale, 25.0);
#if defined(_CLOUDSKY_DETAIL_WARP)
    float3 displacement = 0.0;
    bool warpDetail = _CloudDetailWarp > 0.0 && field.w > 0.5;
    if (warpDetail)
    {
        float scale = max(_DetailScale, 25.0);
        float period = scale * 4.0;
        float strength = saturate(_CloudDetailWarp);
        float3 advected = relative;
        advected.y += time * _Wind.w;
        float resolution = max(max(_WeatherTex_TexelSize.z, _WeatherTex_TexelSize.w), 1.0);
        float warpMip = max(mip + log2(scale * resolution
            / (max(_DetailResolution, 1.0) * period)), 0.0);
        float2 xy = tex2Dlod(_WeatherTex,
            float4(advected.xy / period + float2(0.17, 0.63), 0.0, warpMip)).gb;
        float2 xz = tex2Dlod(_WeatherTex,
            float4(advected.xz / period + float2(0.71, 0.29), 0.0, warpMip)).gb;
        // Reuse the weather channels as bounded displacement, not as a curl field.
        xy = clamp((xy - float2(0.5, 0.625)) * float2(2.0, 8.0 / 3.0), -1.0, 1.0);
        xz = clamp((xz - float2(0.5, 0.625)) * float2(2.0, 8.0 / 3.0), -1.0, 1.0);
        displacement = float3(xy.x + xz.x, xy.y, xz.y) * (0.04 * scale * strength);
        uv += displacement / scale;
        mip += log2(1.0 + strength);
    }
#endif
    float4 detail = tex3Dlod(_DetailTex, float4(uv + float3(0.19, 0.47, 0.73),
                                             max(mip, 0.0)));
    float erosion = dot(detail.rgb, float3(0.60, 0.28, 0.12));
    if (_WispyStrength > 0.001)
    {
        float2 wind = normalize(_Wind.xy + float2(0.00001, 0));
        float2 across = float2(-wind.y, wind.x);
        float3 fiberUV = float3(dot(relative.xz, wind) * 0.32,
            relative.y * 1.15 + time * _Wind.w, dot(relative.xz, across) * 2.1)
            / max(_DetailScale, 25.0);
#if defined(_CLOUDSKY_DETAIL_WARP)
        if (warpDetail)
            fiberUV += float3(dot(displacement.xz, wind) * 0.32,
                displacement.y * 1.15, dot(displacement.xz, across) * 2.1)
                / max(_DetailScale, 25.0);
#endif
        float fibers = tex3Dlod(_DetailTex, float4(fiberUV, max(mip, 0.0))).g;
        erosion = lerp(erosion, fibers, _WispyStrength * smoothstep(0.18, 0.80, height));
    }
    float boundary = 1.0 - smoothstep(0.12, 0.75, density);
    float amount = (1.0 - erosion) * _DetailStrength * erosionScale * boundary;
    amount *= lerp(0.3, 1.0, smoothstep(0.1, 0.65, height));
    float legacy = max(density - amount, 0.0);
    if (_CloudDetailCarving <= 0.0 || field.w < 0.5)
        return legacy;

    // Carve the unsaturated field before remapping; dense cloud cores stay protected.
    float surface = 1.0 - smoothstep(0.08, 0.30, field.x);
    float carvedAmount = (1.0 - erosion) * _DetailStrength * erosionScale * surface;
    carvedAmount *= lerp(0.3, 1.0, smoothstep(0.1, 0.65, height));
    float carved = saturate((field.x - carvedAmount) / max(field.y, 0.02)) * field.z;
    return lerp(legacy, min(carved, density), saturate(_CloudDetailCarving));
}
#endif

#if defined(_CLOUDSKY_DEFAULT_CLOUDS)
float CSCloudDefaultFieldDensity(float3 positionWS, float time,
                                 float mip, float detailMip, bool detailed)
{
    float altitude = CSCloudAltitude(positionWS) - _CloudBase;
    float height = altitude / max(_CloudThickness, 1.0);
    if (height <= 0.0 || height >= 1.0 || _Coverage <= 0.00001)
        return 0.0;

    float3 relative = positionWS + _CloudSeedOffset.xyz
                    + float3(CSCloudWind(time).x, 0, CSCloudWind(time).y);

    // Two broad, differently oriented weather samples define the composition.
    // The support mask is allowed to reach zero so clear-sky regions are not
    // manufactured later by repeatedly cutting a uniformly cloudy slab.
    float weatherScale = max(_WeatherWorldSize, 1000.0);
    float2 broadUV = relative.xz / weatherScale;
    float2 rotatedUV = float2(broadUV.x * 0.8 - broadUV.y * 0.6,
                              broadUV.x * 0.6 + broadUV.y * 0.8);
    float4 broad = tex2Dlod(_WeatherTex, float4(broadUV, 0.0, 0.0));
    float4 secondaryWeather = tex2Dlod(_WeatherTex,
        float4(rotatedUV * 0.617 + float2(0.37, 0.61), 0.0, 0.0));
    float unionField = broad.r + secondaryWeather.r - broad.r * secondaryWeather.r;
    float weightedField = broad.r * 0.72 + secondaryWeather.r * 0.28;
    float macroField = lerp(weightedField, unionField,
        saturate(_LayerConnectivity) * 0.58);
    float macroVariation = broad.b * 0.62 + secondaryWeather.b * 0.38;
    float threshold = lerp(0.82, 0.22, saturate(_Coverage));
    float presence = smoothstep(threshold - 0.065, threshold + 0.085, macroField);
    if (presence <= 0.0001)
        return 0.0;

    float localCoverage = saturate((macroField - threshold + 0.16) / 0.42);
    localCoverage *= lerp(0.20, 1.0, saturate(_Coverage));
    float baseHeight = 0.018 + _CloudBaseVariation
        * lerp(0.015, 0.16, 1.0 - macroVariation);
    float undulation = lerp(0.72, 1.08, macroVariation);
    float topHeight = lerp(0.42, 1.0, localCoverage)
                    * lerp(0.62, 1.0, saturate(_CloudDevelopment));
    topHeight *= lerp(1.0, undulation, saturate(_LayerUndulation));
    topHeight *= lerp(1.0, lerp(0.76, 1.06, broad.g), saturate(_WeatherVariation));
    topHeight = clamp(topHeight, baseHeight + 0.10, 1.0);
    float localHeight = (height - baseHeight) / max(topHeight - baseHeight, 0.08);
    if (localHeight <= 0.0 || localHeight >= 1.0)
        return 0.0;

    // The generated profile stores crown taper, cloud-floor continuity and
    // height-dependent erosion in R/G/B respectively.
    float3 profile = tex2Dlod(_CloudProfileTex,
        float4(saturate(localCoverage), saturate(localHeight), 0.0, 0.0)).rgb;
    float bottom = lerp(profile.g,
        smoothstep(0.0, max(_BaseSoftness, 0.005), localHeight),
        saturate(_BottomFlattening) * 0.35);
    float top = profile.r
        * (1.0 - smoothstep(1.0 - max(_TopSoftness, 0.02), 1.0, localHeight));
    float vertical = saturate(bottom * top);
    if (vertical <= 0.0001)
        return 0.0;

    float4 coarse = CSFamilyShape(relative, altitude, localHeight, mip);
    float cellular = dot(coarse.gba, float3(0.58, 0.29, 0.13));
    // Shape R owns the large silhouette. Cellular channels add unequal lobes
    // without replacing the field with same-sized cotton-ball clusters.
    float skeleton = lerp(coarse.r,
        coarse.r * 0.72 + cellular * 0.28,
        saturate(_BillowStrength) * 0.62);
    // Perlin-Worley R contains a positive bias. Restore useful empty space
    // before coverage remaps it, rather than cutting holes with fine erosion.
    skeleton = saturate((skeleton - 0.42) / 0.48);

    float billowScale = max(_BillowScale, 100.0);
    float3 billowUV = relative.zxy / billowScale + float3(0.31, 0.73, 0.19);
    billowUV.z = altitude / (billowScale * max(_VerticalStretch, 0.25)) + 0.19;
    float billowMip = max(mip + log2(max(_BaseScale, 100.0) * _DetailResolution
        / max(_ShapeResolution * billowScale, 1.0)), 0.0);
    float billow = tex3Dlod(_DetailTex, float4(billowUV, billowMip)).r;

    float shapeThreshold = lerp(0.64, 0.22, localCoverage)
                         + (1.0 - vertical) * 0.28;
    float potential = skeleton - shapeThreshold;
    potential += (billow - 0.5) * (0.20 + saturate(_BillowStrength) * 0.18);

    // Erosion is restricted to the boundary. Dense cores remain connected as
    // shape/detail strength rises, matching the intended UDS-style workflow.
    float boundary = 1.0 - smoothstep(0.08, 0.30, potential);
    potential -= (1.0 - billow) * max(_ShapeErosion, 0.0)
               * profile.b * 0.20 * boundary;
#if defined(_CLOUDSKY_MEDIUM_RECESS)
    float recess = (1.0 - smoothstep(0.32, 0.68, billow))
                 * saturate(_CloudMediumRecess) * profile.b;
    potential -= recess * 0.18 * boundary;
#endif

    float edgeWidth = max(_CloudEdgeWidth, 0.025);
    float density = saturate(potential / edgeWidth)
                  * vertical * presence;
    density *= lerp(0.70, 1.0, macroVariation);
    density = CSFamilyDetail(density, relative, time, localHeight, detailMip,
        profile.b * 0.24, detailed,
        float4(potential, edgeWidth,
            vertical * presence * lerp(0.70, 1.0, macroVariation), 1.0));
    return max(density, 0.0) * _Density;
}
#endif

#if defined(_CLOUDSKY_LAYERED_CLOUDS)
float CSCloudStratocumulusFamilyDensity(float3 positionWS, float time,
                                       float mip, float detailMip, bool detailed)
{
    float altitude = CSCloudAltitude(positionWS) - _CloudBase;
    float height = altitude / max(_CloudThickness, 1.0);
    if (height <= 0.0 || height >= 1.0 || _Coverage <= 0.00001)
        return 0.0;
    float3 relative = positionWS + _CloudSeedOffset.xyz
                    + float3(CSCloudWind(time).x, 0, CSCloudWind(time).y);
    float2 layout = CSFamilyLayoutPosition(relative.xz / max(_CellScale, 500.0));
    float region = CSFamilyRegion(layout);
    float variation = CSFamilyLayoutNoise(layout * 1.71 + float2(5.3, 11.9));
    float smallBanks = CSFamilyLayoutNoise(layout * 3.17 + float2(17.7, 2.1));
    float organization = lerp(region * 0.66 + smallBanks * 0.34,
                              region, saturate(_LayerConnectivity));
    float threshold = lerp(0.82, 0.18, saturate(_Coverage));
    float presence = smoothstep(threshold - 0.05, threshold + 0.06, organization);
    float baseHeight = 0.025 + _CloudBaseVariation * lerp(0.015, 0.18, variation);
    float topHeight = lerp(0.31, 0.96,
        lerp(0.52, saturate(region * 0.6 + variation * 0.4), saturate(_LayerUndulation)));
    topHeight *= lerp(0.55, 1.0, _CloudDevelopment)
               * lerp(1.0, lerp(0.65, 1.10, variation), _WeatherVariation);
    topHeight = clamp(topHeight, baseHeight + 0.08, 1.0);
    float localHeight = (height - baseHeight) / (topHeight - baseHeight);
    if (localHeight <= 0.0 || localHeight >= 1.0 || presence <= 0.0)
        return 0.0;
    float3 profile = CSFamilyProfile(localHeight, _Coverage, 8.0);
    float4 noise = CSFamilyShape(relative, altitude, localHeight, mip);
    float rounded = dot(noise.gba, float3(0.58, 0.29, 0.13));
    float shape = lerp(noise.r, rounded, saturate(_BillowStrength) * 0.35);
    float billowScale = max(_BillowScale, 100.0);
    float3 secondaryUV = relative.zxy / billowScale + float3(0.31, 0.73, 0.19);
    secondaryUV.z = altitude / (billowScale * max(_VerticalStretch, 0.25)) + 0.19;
    float billowMip = max(mip + log2(max(_BaseScale, 100.0) * _DetailResolution
        / max(_ShapeResolution * billowScale, 1.0)), 0.0);
    float secondary = tex3Dlod(_DetailTex, float4(secondaryUV, billowMip)).r;
    // Continuous banks set the composition; medium recesses break the round silhouettes.
    float recess = smoothstep(0.50, 0.83, smallBanks)
                 * lerp(0.24, 0.10, saturate(_LayerConnectivity));
    float field = shape + (secondary - 0.5) * (0.40 + _BillowStrength * 0.30);
    float cutoff = lerp(0.78, 0.48, presence) + (1.0 - profile.r) * 0.22
                 + localHeight * localHeight * 0.08 + recess;
    float potential = field - cutoff
                    - (1.0 - shape) * _ShapeErosion * profile.b * 0.16;
#if defined(_CLOUDSKY_MEDIUM_RECESS)
    potential -= 0.25 * saturate(_CloudMediumRecess)
        * (1.0 - smoothstep(0.35, 0.65, secondary)) * saturate(profile.b);
#endif
    float density = saturate(potential / max(_CloudEdgeWidth, 0.05))
                  * profile.g * profile.r * presence * lerp(0.55, 1.0, noise.r);
    density = CSFamilyDetail(density, relative, time, localHeight, detailMip,
        profile.b * 0.30, detailed,
        float4(potential, max(_CloudEdgeWidth, 0.05),
            profile.g * profile.r * presence * lerp(0.55, 1.0, noise.r), 1.0));
    return max(density, 0.0) * _Density;
}

float CSCloudLayeredFamilyDensity(float3 positionWS, float4 weather, float time,
                                  float mip, float detailMip, bool detailed, float shape)
{
    if (shape > 7.5 && shape < 8.5)
        return CSCloudStratocumulusFamilyDensity(positionWS, time, mip, detailMip, detailed);
    float altitude = CSCloudAltitude(positionWS) - _CloudBase;
    float height = altitude / max(_CloudThickness, 1.0);
    if (height <= 0.0 || height >= 1.0 || _Coverage <= 0.00001)
        return 0.0;
    float3 relative = positionWS + _CloudSeedOffset.xyz
                    + float3(CSCloudWind(time).x, 0, CSCloudWind(time).y);
    float2 bankUV = relative.xz / max(_CellScale, 500.0);
    float bankMip = max(mip + log2(max(_BaseScale, 100.0) / max(_CellScale, 500.0)), 0.0);
    float4 bank = tex3Dlod(_ShapeTex, float4(bankUV.x, 0.371, bankUV.y, bankMip));
    float2 broadUV = relative.xz / max(_WeatherWorldSize, 1000.0);
    float2 acrossUV = float2(broadUV.x * 0.8 - broadUV.y * 0.6,
                            broadUV.x * 0.6 + broadUV.y * 0.8);
    float broadMip = max(mip + log2(max(_BaseScale, 100.0)
        / max(_WeatherWorldSize, 1000.0)), 0.0);
    float4 broad = tex3Dlod(_ShapeTex,
        float4(acrossUV.x + 0.31, 0.613, acrossUV.y + 0.73, broadMip));
    float organization = saturate(lerp(bank.r, broad.r, _LayerConnectivity * 0.7));
    float threshold = 1.0 - saturate(_Coverage);
    float presence = smoothstep(threshold - 0.08, threshold + 0.18, organization);
    float baseHeight = 0.025 + _CloudBaseVariation
                     * (0.025 + (1.0 - broad.g) * 0.20 + (1.0 - bank.b) * 0.08);
    float topHeight;
    if (shape < 7.5)
        topHeight = lerp(0.50, 0.88, _CloudDevelopment)
                  - (1.0 - broad.b) * _LayerUndulation * 0.28;
    else
    {
        baseHeight = 0.20 + _CloudBaseVariation * (broad.g - 0.5) * 0.35;
        topHeight = lerp(0.66, 0.98, _CloudDevelopment)
                  - (1.0 - broad.b) * _LayerUndulation * 0.17;
        presence = smoothstep(threshold - 0.12, threshold + 0.13,
                              organization * 0.65 + 0.28);
    }
    topHeight *= lerp(1.0, lerp(0.75, 1.0, broad.b), _WeatherVariation);
    topHeight = max(topHeight, baseHeight + 0.08);
    float localHeight = (height - baseHeight) / (topHeight - baseHeight);
    float mainDensity = 0.0;
    if (localHeight > 0.0 && localHeight < 1.0)
    {
        float3 profile = CSFamilyProfile(localHeight, _Coverage, shape);
        float4 noise = CSFamilyShape(relative, altitude, localHeight, mip);
        float rounded = dot(noise.gba, float3(0.58, 0.29, 0.13));
        float localShape = lerp(noise.r, rounded, _BillowStrength);
        float erosion = (1.0 - localShape) * _ShapeErosion * profile.b;
        float vertical = profile.r;
        erosion *= lerp(0.09, 0.28, localHeight);
        mainDensity = saturate((vertical * presence - erosion) / 0.62) * profile.g;
        mainDensity *= lerp(0.48, 1.0, broad.g * 0.65 + bank.b * 0.35);
        mainDensity = CSFamilyDetail(mainDensity, relative, time, localHeight, detailMip,
            profile.b * 0.12, detailed, float4(0.0, 1.0, 1.0, 0.0));
    }
    if (shape > 8.5 && _ScudAmount > 0.001 && height < 0.38)
    {
        float4 scud = tex3Dlod(_ShapeTex,
            float4(relative / max(_BillowScale, 400.0) * float3(1, 2.3, 1)
                + float3(0.41, 0.19, 0.67), max(mip + log2(max(_BaseScale, 100.0)
                    / max(_BillowScale, 400.0) * 2.3), 0.0)));
        float scudShape = smoothstep(0.43, 0.70, scud.r * 0.65 + scud.g * 0.35);
        float scudHeight = smoothstep(0.015, 0.10, height)
                         * (1.0 - smoothstep(0.18, 0.37, height));
        float scudDensity = scudShape * scudHeight * presence * _ScudAmount;
        mainDensity = max(mainDensity, scudDensity);
    }
    return max(mainDensity, 0.0) * _Density;
}
#endif

#if defined(_CLOUDSKY_STORM_CLOUDS)
float CSFamilyEllipsoid(float3 samplePosition, float3 center, float3 radius)
{
    float3 q = (samplePosition - center) / max(radius, 0.001);
    return max(1.0 - length(q), 0.0);
}

float CSCloudStormFamilyDensity(float3 positionWS, float4 weather, float time,
                                float mip, float detailMip, bool detailed, float shape)
{
    float altitude = CSCloudAltitude(positionWS) - _CloudBase;
    float height = altitude / max(_CloudThickness, 1.0);
    if (height <= 0.0 || height >= 1.0 || _Coverage <= 0.00001)
        return 0.0;
    float3 relative = positionWS + _CloudSeedOffset.xyz
                    + float3(CSCloudWind(time).x, 0, CSCloudWind(time).y);
    float size = max(_CellScale, 1000.0);
    float2 grid = CSFamilyLayoutPosition(relative.xz / size);
    float2 home = floor(grid);
    float region = CSFamilyRegion(grid * 0.48 + float2(3.7, 13.1));
    float threshold = 1.0 - saturate(_Coverage);
    float presence = smoothstep(threshold - 0.13, threshold + 0.18, region);
    if (presence <= 0.0)
        return 0.0;
    float2 worldWind = normalize(_Wind.xy + float2(0.00001, 0));
    float2 wind = float2(worldWind.x * 0.8 - worldWind.y * 0.6,
                        worldWind.x * 0.6 + worldWind.y * 0.8);
    float2 across = float2(-wind.y, wind.x);
    float envelope = 0.0;
    // Neighbour evaluation lets both towers and downwind anvils cross cell borders.
    [loop] for (uint neighbour = 0u; neighbour < 9u; ++neighbour)
    {
        float2 cell = home + float2((float)(neighbour % 3u) - 1.0, (float)(neighbour / 3u) - 1.0);
        float4 random = CSFamilyRandom(cell);
        float4 variation = CSFamilyRandom(cell + float2(19.7, 43.1));
        float occupation = smoothstep(lerp(0.12, 0.75, random.w) - 0.16,
            lerp(0.12, 0.75, random.w) + 0.16, _Coverage);
        if (occupation <= 0.0)
            continue;
        float2 center = cell + lerp(0.22, 0.78, random.xy);
        float2 horizontal = grid - center;
        float maturity = saturate(random.z * 0.72 + variation.z * 0.28);
        float towerHeight = lerp(0.62, 1.0, _CloudDevelopment)
                          * lerp(1.0, lerp(0.30, 1.0, maturity * maturity), _WeatherVariation);
        float baseLift = random.z * 0.05 * _CloudBaseVariation;
        float h = (height - baseLift) / max(towerHeight - baseLift, 0.1);
        float radius = min(lerp(0.14, 0.46, pow(variation.x, 1.65))
            * lerp(0.65, 1.10, saturate(_TowerSpread)), 0.46);
        float aspect = lerp(0.78, 1.24, random.y);
        float2 p = float2(dot(horizontal, wind), dot(horizontal, across));
        p.x -= h * h * _HeightShear * 0.38;
        float3 samplePosition = float3(p.x, h, p.y);
        float3 bottomRadius = float3(radius * 1.08, 0.29, radius * aspect);
        float bottom = CSFamilyEllipsoid(samplePosition, float3(0, 0.22, 0), bottomRadius);
        float middle = CSFamilyEllipsoid(samplePosition,
            float3((variation.y - 0.5) * radius, lerp(0.36, 0.54, variation.w),
                (random.z - 0.5) * radius),
            float3(radius * 0.91, lerp(0.28, 0.37, variation.z), radius * aspect * 0.95));
        float crown = CSFamilyEllipsoid(samplePosition,
            float3((random.z - 0.5) * radius - radius * 0.24,
                lerp(0.61, 0.75, variation.y), radius * 0.08),
            float3(radius * 0.67, lerp(0.23, 0.31, variation.w), radius * aspect * 0.70));
        float summit = CSFamilyEllipsoid(samplePosition,
            float3(radius * 0.24, 0.83, (random.x - 0.5) * radius * 0.65),
            float3(radius * 0.54, 0.17, radius * aspect * 0.58));
        float lower = bottom + middle - bottom * middle;
        float upper = crown + summit - crown * summit;
        float body = lower + upper - lower * upper;
        float cap = 0.0;
        if (shape > 10.5 && _AnvilSpread > 0.001)
        {
            float capBottom = clamp(_AnvilHeight, 0.45, 0.90);
            float capH = saturate((h - capBottom) / max(1.0 - capBottom, 0.05));
            float spread = lerp(0.26, 0.61, _AnvilSpread)
                         * lerp(0.58, 1.0, saturate(radius / 0.46));
            float expansion = smoothstep(0.0, 0.65, capH);
            float capX = (p.x - _AnvilSpread * 0.18 * expansion)
                       / lerp(radius * 0.72, spread, expansion);
            float capZ = p.y / lerp(radius * aspect * 0.72,
                spread * lerp(0.52, 0.80, random.y), expansion);
            float edge = max(1.0 - length(float2(capX, capZ)), 0.0);
            float capVertical = smoothstep(capBottom - 0.025, capBottom + 0.07, h)
                              * (1.0 - smoothstep(0.90, 1.0, h));
            cap = edge * capVertical * _AnvilSpread;
            cap *= lerp(0.82, 1.0, capH) * smoothstep(0.35, 0.75, maturity);
        }
        envelope = max(envelope, max(body, cap) * occupation);
    }
    float baseVariation = CSFamilyLayoutNoise(grid * 1.37 + float2(29.3, 7.1));
    float bankTop = lerp(0.20, 0.39, baseVariation)
                  * lerp(0.55, 1.0, _CloudDevelopment);
    float bankBottom = 0.025 + baseVariation * _CloudBaseVariation * 0.05;
    float bankVertical = smoothstep(bankBottom, bankBottom + 0.06, height)
                       * (1.0 - smoothstep(bankTop * 0.55, bankTop, height));
    float sharedBase = bankVertical * presence * lerp(0.0, 0.95, saturate(_LayerConnectivity));
    envelope = max(envelope * presence, sharedBase);
    if (envelope <= 0.00001)
        return 0.0;
    float3 profile = CSFamilyProfile(height, _Coverage, shape);
    float4 noise = CSFamilyShape(relative, altitude, height, mip);
    float rounded = dot(noise.gba, float3(0.55, 0.30, 0.15));
    float coarse = lerp(noise.r, rounded, saturate(_BillowStrength) * 0.45);
    float3 billowUV = relative / max(_BillowScale, 100.0);
    billowUV.y = altitude / (max(_BillowScale, 100.0) * max(_VerticalStretch, 0.25)) + 0.713;
    billowUV += (noise.gba - 0.5) * _Turbulence * 0.4;
    float billowMip = max(mip + log2(max(_BaseScale, 100.0) * _DetailResolution
        / max(_ShapeResolution * _BillowScale, 1.0)), 0.0);
    float billows = tex3Dlod(_DetailTex, float4(billowUV, billowMip)).r;
    // The analytic towers bound support; two 3D scales determine the visible silhouette.
    float erosion = (1.0 - coarse) * (0.24 + _ShapeErosion * 0.48)
                  + (1.0 - billows) * (0.14 + _ShapeErosion * 0.28);
    erosion *= lerp(0.70, 1.0, profile.b);
    float potential = envelope * profile.r - erosion;
#if defined(_CLOUDSKY_MEDIUM_RECESS)
    potential -= 0.25 * saturate(_CloudMediumRecess)
        * (1.0 - smoothstep(0.35, 0.65, billows)) * saturate(profile.b);
#endif
    float density = saturate(potential
        / max(_CloudEdgeWidth, 0.02)) * profile.g;
    density = CSFamilyDetail(density, relative, time, height, detailMip,
        profile.b * 0.36, detailed,
        float4(potential, max(_CloudEdgeWidth, 0.02), profile.g, 1.0));
    return max(density, 0.0) * _Density;
}
#endif

float CSCloudRefineFairWeather(float density, float3 positionWS, float time, float detailMip)
{
    if (_FairWeatherRefinement <= 0.00001 || density <= 0.0)
        return density;
    float h = saturate((CSCloudAltitude(positionWS) - _CloudBase) / max(_CloudThickness, 1.0));
    float edge = 1.0 - smoothstep(0.10, 0.65, density / max(_Density, 0.001));
    float2 wind = normalize(_Wind.xy + float2(0.00001, 0));
    float2 across = float2(-wind.y, wind.x);
    float3 p = positionWS + _CloudSeedOffset.xyz
             + float3(CSCloudWind(time).x, 0, CSCloudWind(time).y);
    float3 uv = float3(dot(p.xz, wind) * 0.42, p.y * 1.2, dot(p.xz, across) * 1.6)
              / max(_DetailScale, 25.0);
    float4 fine = tex3Dlod(_DetailTex, float4(uv + float3(0.31, 0.71, 0.19),
                                           max(detailMip, 0.0)));
    float amount = (1.0 - fine.g) * _FairWeatherRefinement * edge
                 * smoothstep(0.10, 0.65, h) * 0.13;
    return max(density - amount * _Density, 0.0);
}

#endif
