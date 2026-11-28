#ifndef CLOUDSKY_UDS_DENSITY_INCLUDED
#define CLOUDSKY_UDS_DENSITY_INCLUDED

// ============================================================================
// NNK-Cloud V12 Clean-Room Pure Volumetric Cloud Shape Core
//   - Stage 1A: 7-band flow-warped continuous Perlin FormationVolume + UDS 0-10 six-linked
//     threshold [-0.20..3.00] + golden-ratio bidirectional macro corridor + Cloud Paint RT
//     + optional two layers + 5-tier Cloud_Profile LUT (bottom=0 -> top=1).
//   - Stage 1-SC: Clean-room Sky Creator 3-layer main clouds (Stratus/Stratocumulus/Cumulus)
//     for side-by-side comparison or hybrid UDS + Sky Creator main cloud composition.
//   - Stage 1B: Clean-room Sky Creator Supercell Anvil Cumulonimbus (50km storm footprint
//     + waist-pinch + analytical layer/parameter height curves + wind shear).
//   - Stage 2 : Shared clean-room Sky Creator 6km Shape Remap (_NnkScShapeTex) + 4km Curl
//     Turbulence + 750m Detail Remap (_UdsCellsTex) + UDS pure-subtraction HF cauliflower.
//   - Sampler budget: on D3D11 all 7 cloud textures share 2 samplers total (trilinear repeat
//     + shared linear clamp) so all sky, night, aurora, and ice-halo features fit under s0..s15.
// ============================================================================

#if defined(SHADER_API_D3D11)
Texture3D _UdsFormationTex;
Texture3D _UdsCellsTex;
Texture3D _NnkScShapeTex;
Texture2D _UdsProfileTex;
Texture2D _NnkOvercastTurbTex;
Texture2D _NnkSupercellCurlTex;
Texture2D _NnkCloudPaintTex;
#ifndef NNK_HAS_REPEAT_SAMPLER
#define NNK_HAS_REPEAT_SAMPLER 1
SamplerState nnk_Trilinear_Repeat_sampler;
#endif
#if !defined(CS_HAS_SHARED_CLAMP_SAMPLER)
SamplerState cloudSky_Linear_Clamp_sampler;
#endif
#define NNK_SAMPLE_3D_REPEAT(tex, uvw, mip) (tex).SampleLevel(nnk_Trilinear_Repeat_sampler, (uvw), (mip))
#define NNK_SAMPLE_2D_REPEAT(tex, uv, mip)  (tex).SampleLevel(nnk_Trilinear_Repeat_sampler, (uv), (mip))
#define NNK_SAMPLE_2D_CLAMP(tex, uv, mip)   (tex).SampleLevel(cloudSky_Linear_Clamp_sampler, (uv), (mip))
#else
sampler3D _UdsFormationTex;
sampler3D _UdsCellsTex;
sampler3D _NnkScShapeTex;
sampler2D _UdsProfileTex;
sampler2D _NnkOvercastTurbTex;
sampler2D _NnkSupercellCurlTex;
sampler2D _NnkCloudPaintTex;
#define NNK_SAMPLE_3D_REPEAT(tex, uvw, mip) tex3Dlod((tex), float4((uvw), (mip)))
#define NNK_SAMPLE_2D_REPEAT(tex, uv, mip)  tex2Dlod((tex), float4((uv), 0.0, (mip)))
#define NNK_SAMPLE_2D_CLAMP(tex, uv, mip)   tex2Dlod((tex), float4((uv), 0.0, (mip)))
#endif

// Core packed cloud uniforms (preserving legacy property names for material/shadow compatibility)
float4 _UdsPositionCm;        // (offsetX_cm, offsetZ_cm, offsetY_cm, 0)
float4 _UdsNoiseScaleCm;      // (scaleX_cm, scaleZ_cm, scaleY_cm, 0)
float4 _UdsShape;             // (internalDensity [-0.20..3.00], formationScaleCm, zFormationShift, formationMip)
float4 _UdsMacro;             // (macroScale, macroVariation, simplifiedLerp, detailReferenceFovRad)
float4 _UdsFloor;             // (floorVarClear, floorVarCloudy, erosionPower, minimumErosion)
float4 _UdsErosion;           // (erosionIntensity, hfNoiseAmount, hfDistortion, hfOctaves)
float4 _UdsDistance;          // (hfZeroDistanceCm, closeFadeOffsetCm, closeFadeDistanceCm, 1 + topCohesion)
float4 _UdsFormation;         // (evolutionPhase, evolutionSpeed, extinctionScale, v11CleanRoomFlag)

// NNK-Cloud V11 extended uniforms
float4 _NnkLayerParams;       // (twoLayers, layerGapRatio, layer2Density, layer2ExtinctionScale)
float4 _NnkLayer2Scale;       // (layer2ScaleX, layer2ScaleY, layer2MipOffset, toweringIntensity)
float4 _NnkDetailExtra;       // (bottomCurlIntensity, overcastTurbulence, floorVariationShade, useCloudPaint)
float4 _NnkCloudPaintMapping; // (paintCenterX, paintCenterZ, paintWorldSize, paintOpacity)
float4 _NnkCbGeo;             // (cbCoverage, cbAnvil, cbHeight, cbScale)
float4 _NnkCbLook;            // (cbWindSkew, cbBottomOcclusion, cbDensity, 0)
float4 _NnkCbOffset;          // (cbOffsetX, cbOffsetZ, windDirX, windDirZ)
float4 _NnkPrecision;         // (bottomSmoothHeight, edgeCrispness, nearDetailStrength, wispyEdgeAmount)
float4 _NnkPhiFwdParams;      // (phiFwdIntensity, msBuildScale, boundaryConfidence, compress)
float4 _NnkPhiFwdOptics;      // (depthBias, depthPow, scatterEdgeODScale, scatterEdgeCurvePow)
float4 _NnkScParams;          // (mainCloudMode, hybridAmount, scShapeScale, 0)
float4 _NnkScLayers;          // (stratusW, stratocumulusW, cumulusW, 0)
float4 _NnkAiryStyle;         // (softRimWidth, backdropTranslucency, skyBlueShadowTint, billowPlumpness)
float4 _NnkClusterStyle;      // (clusterGrouping, clusterScaleMeters, coreSolidness, 0)
float4 _NnkSpecialtyClouds;   // (cbMammatus, congestusTurrets, nimboPannus, reserved)

int NnkGetMainCloudMode()
{
    return (int)round(_NnkScParams.x);
}

float NnkGetSoftRimWidth()
{
    return saturate(_NnkAiryStyle.x);
}

float NnkGetBackdropTranslucency()
{
    return clamp(_NnkAiryStyle.y, 0.0, 1.5);
}

float NnkGetSkyBlueShadowTint()
{
    return saturate(_NnkAiryStyle.z);
}

float NnkGetBillowPlumpness()
{
    return saturate(_NnkAiryStyle.w);
}

float NnkGetTopCohesion()
{
    return (_UdsDistance.w >= 0.5) ? saturate(_UdsDistance.w - 1.0) : 0.68;
}

float NnkGetScDeckHeight()
{
    return max(_CloudThickness * 3.8, 4200.0);
}

float NnkScRemap(float value, float low)
{
    return saturate((value - low) / max(1.0 - low, 0.0001));
}

float4 NnkScHeightLayers(float4 h)
{
    float r = sin(saturate(h.x / 0.05) * 1.5707963) * (1.0 - smoothstep(0.05, 0.10, h.x));
    float g = sin(saturate(h.y / 0.06) * 1.5707963) * (1.0 - pow(saturate((h.y - 0.06) / 0.18), 2.0));
    float b = sin(saturate(h.z / 0.07) * 1.5707963) * (1.0 - pow(saturate((h.z - 0.10) / 0.40), 2.0));
    float a = sin(saturate(h.w / 0.10) * 1.5707963) * (1.0 - pow(saturate((h.w - 0.50) / 0.40), 2.0));
    return float4(
        h.x >= 0.10 ? 0.0 : r,
        h.y >= 0.24 ? 0.0 : g,
        h.z >= 0.50 ? 0.0 : b,
        h.w >= 0.90 ? 0.0 : a);
}

float4 NnkScHeightParams(float h)
{
    float paramR = (h < 0.50)
        ? 1.0
        : ((h < 0.70) ? lerp(1.0, 0.24, smoothstep(0.50, 0.70, h))
                      : lerp(0.24, 1.0, smoothstep(0.70, 1.00, h)));
    float paramG = 1.0 - saturate((h - 0.50) / 0.20);
    float paramB = 1.0 - saturate((h - 0.10) / 0.50);
    float paramA = (h < 0.10) ? (h * 3.5) : lerp(0.35, 1.0, saturate((h - 0.10) / 0.90));
    return float4(paramR, paramG, paramB, paramA);
}

float NnkSphericalAltitude(float3 positionWS)
{
    return CSCloudAltitude(positionWS);
}

float3 NnkEffectiveCloudsPosition(float time)
{
    float2 wind = CSCloudWind(time);
    float3 offsetMeters = float3(_UdsPositionCm.x, _UdsPositionCm.z, _UdsPositionCm.y) * 0.01;
    return float3(wind.x, time * _Wind.w, wind.y) + _CloudSeedOffset.xyz + offsetMeters;
}

float NnkEffectiveEvolutionPhase(float time)
{
    return _UdsFormation.x + time * _UdsFormation.y * 0.0045;
}

float2 NnkEffectiveWindDirXZ()
{
    float2 d = _NnkCbOffset.zw;
    float lenSq = dot(d, d);
    if (lenSq > 1e-4)
        return d * rsqrt(lenSq);
    float wLenSq = dot(_Wind.xy, _Wind.xy);
    return wLenSq > 1e-4 ? (_Wind.xy * rsqrt(wLenSq)) : float2(1.0, 0.0);
}

float NnkEffectivePrimaryDensity(float time)
{
    return _UdsShape.x;
}

float NnkEffectiveNimboPannus(float time)
{
    return saturate(_NnkSpecialtyClouds.z);
}

float NnkGetTotalShellTopAltitude()
{
    float everydayTop = _CloudBase + max(_CloudThickness, 100.0);
    float dayCutoff = (_UdsFormation.w > 0.5) ? -0.199 : 0.00001;
    float effPrimary = _UdsShape.x;
    bool hasDayScalar = (effPrimary > dayCutoff || _NnkDetailExtra.w > 0.5) && _UdsFormation.z > 0.00001;
    if (NnkGetMainCloudMode() > 0 && hasDayScalar)
        everydayTop = max(everydayTop, _CloudBase + NnkGetScDeckHeight() * 0.52);
    if (_NnkCbGeo.x > 0.002)
        everydayTop = max(everydayTop, _CloudBase + max(_NnkCbGeo.z, 2000.0));
    return everydayTop;
}

bool NnkHasAnyActiveClouds()
{
    float dayCutoff = (_UdsFormation.w > 0.5) ? -0.199 : 0.00001;
    float effPrimary = _UdsShape.x;
    bool hasDay = (effPrimary > dayCutoff || _NnkDetailExtra.w > 0.5) && _UdsFormation.z > 0.00001;
    bool hasStorm = _NnkCbGeo.x > 0.002 && _UdsFormation.z > 0.00001 && _NnkCbLook.z > 0.00001;
    return hasDay || hasStorm;
}

float2 NnkWindShearXZ(float normAlt)
{
    // Subtle altitude-dependent wind shear (0 at flat condensation base, ~16% of thickness at crown).
    // Automatically disabled on seamless overcast and legacy non-V11 profiles.
    if (_UdsFormation.w <= 0.5)
        return float2(0.0, 0.0);
    float h = saturate(normAlt);
    float shearMeters = h * h * min(max(_CloudThickness, 100.0), 1600.0) * 0.16 * (1.0 - _UdsMacro.z);
    return NnkEffectiveWindDirXZ() * shearMeters;
}

float NnkApplyCloudPaintOverride(float3 worldPos, float densityIn)
{
    float finalDensity = densityIn;
    if (_NnkDetailExtra.w > 0.5)
    {
        float2 paintUV = (worldPos.xz - _NnkCloudPaintMapping.xy) / max(_NnkCloudPaintMapping.z, 100.0) + 0.5;
        if (all(paintUV >= 0.0) && all(paintUV <= 1.0))
        {
            float3 paintMask = saturate(NNK_SAMPLE_2D_CLAMP(_NnkCloudPaintTex, paintUV, 0.0).rgb) * saturate(_NnkCloudPaintMapping.w);
            finalDensity = lerp(finalDensity, -0.20, paintMask.r);
            finalDensity = lerp(finalDensity, 1.40, paintMask.g);
            finalDensity = lerp(finalDensity, 3.00, paintMask.b);
        }
    }
    return clamp(finalDensity, -0.20, 3.00);
}

// ============================================================================
// Stage 1A: V11 Clean-Room Zero-Crack Connected Cloud Field
//   returns float4(dimProf, hLocal, finalDensity >= 0, layerSign * cloudTopScale)
// ============================================================================
float4 NnkSampleUdsConservativeOnly(float3 worldPos, float alt, float time)
{
    float normAlt = (alt - _CloudBase) / max(_CloudThickness, 1.0);
    if (normAlt <= 0.0 || normAlt >= 1.0)
        return float4(0.0, 0.0, 0.0, 1.0);

    bool twoLayers = _NnkLayerParams.x > 0.5;
    bool isLayer2 = twoLayers && (normAlt >= 0.5);
    float layerSign = isLayer2 ? -1.0 : 1.0;

    float layerGap = max(_NnkLayerParams.y, 1.0);
    float splitAlt = twoLayers ? saturate(frac(normAlt * 2.0) * layerGap) : saturate(normAlt);
    if (twoLayers && (frac(normAlt * 2.0) * layerGap >= 1.0))
        return float4(0.0, 1.0, 0.0, layerSign);

    float3 effCloudsPos = NnkEffectiveCloudsPosition(time);
    float2 shearXZ = NnkWindShearXZ(normAlt);
    float cloudsScale = max(_UdsShape.y * 0.01, 100.0);
    float2 baseUV = (worldPos.xz - shearXZ + effCloudsPos.xz) / cloudsScale;
    float2 layer2Scale = max(_NnkLayer2Scale.xy, float2(0.05, 0.05));
    float2 cloudUV = isLayer2 ? (baseUV * layer2Scale) : baseUV;

    float baseDensity = isLayer2 ? _NnkLayerParams.z : NnkEffectivePrimaryDensity(time);
    float cluster = saturate(_NnkClusterStyle.x);
    float clusterGate = saturate((baseDensity + 0.18) / 0.16)
        * (1.0 - saturate((baseDensity - 1.98) / 0.26))
        * (1.0 - _UdsMacro.z);
    float wCoord = NnkEffectiveEvolutionPhase(time) - splitAlt * _UdsShape.z + (isLayer2 ? 0.5 : 0.0);
    float baseMip = max(_UdsShape.w, 0.0) + (isLayer2 ? max(_NnkLayer2Scale.z, 0.0) : 0.0);
    float mip = (cluster * clusterGate > 0.001)
        ? (baseMip + cluster * clusterGate * 2.2)
        : floor(baseMip);

    float4 formSample = NNK_SAMPLE_3D_REPEAT(_UdsFormationTex, float3(cloudUV, wCoord), mip);

    // Non-orthogonal golden-ratio dual-frequency macro clearing corridor with bidirectional gate.
    float invMacroScale = 1.0 / max(_UdsMacro.x, 0.1);
    float2 pA = frac(cloudUV * invMacroScale) * (2.0 * CS_CLOUD_PI);
    float2 rotUV = float2(
        cloudUV.x * 0.819152 - cloudUV.y * 0.573576,
        cloudUV.x * 0.573576 + cloudUV.y * 0.819152);
    float2 pB = frac(rotUV * (invMacroScale * 0.618034)) * (2.0 * CS_CLOUD_PI);
    float macroWave = sin(pA.x) * sin(pA.y) * 0.55 + sin(pB.x + 1.3) * cos(pB.y - 0.7) * 0.45;
    float macroGate = saturate((baseDensity + 0.02) / 0.34) * (1.0 - saturate((baseDensity - 2.01) / 0.24));
    float clusterRegion = 0.0;
    if (cluster * clusterGate > 0.001)
    {
        float cScale = max(_NnkClusterStyle.y, 12000.0);
        float2 worldXZ = worldPos.xz + effCloudsPos.xz;
        float c1 = NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, worldXZ / cScale, 0.0).b;
        float2 cRot = float2(worldXZ.x * 0.798635 - worldXZ.y * 0.601815,
                             worldXZ.x * 0.601815 + worldXZ.y * 0.798635);
        float c2 = NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, cRot / (cScale * 1.618), 0.0).b;
        float cField = saturate(c1 * 0.62 + c2 * 0.38);
        clusterRegion = (smoothstep(0.28, 0.72, cField) - 0.38) * 1.85 * cluster * clusterGate;
    }
    float macroDensity = baseDensity + macroWave * _UdsMacro.y * macroGate * (1.0 - _UdsMacro.z) + clusterRegion;

    float finalDensity = NnkApplyCloudPaintOverride(worldPos, macroDensity);
    float fdPos = max(finalDensity, 0.0);

    // UDS cubic coverage threshold with [-0.20..3.00] zero-push protection (T(-0.20)=0.8452 > max FormR=0.844).
    float oneMinusD = max(1.0 - finalDensity / 6.5, 0.0);
    float densityThreshold = oneMinusD * oneMinusD * oneMinusD - 0.25;

    float coverage2D = formSample.r - densityThreshold;
    if (coverage2D <= 0.0)
        return float4(0.0, splitAlt, fdPos, layerSign);

    float floorVarAmt = lerp(_UdsFloor.x, _UdsFloor.y, saturate(finalDensity - 1.5));
    if (twoLayers)
        floorVarAmt *= 0.5;
    float pullK = (formSample.b * formSample.b) * floorVarAmt;
    float rawDeformed = splitAlt + pullK * (splitAlt - 1.0);
    if (rawDeformed <= 0.0005)
        return float4(0.0, 0.0, fdPos, layerSign);
    float hDeformed = saturate(rawDeformed);

    float normalizedHill = saturate(coverage2D / max(1.0 - densityThreshold, 1e-4));
    float congestus = saturate(_NnkSpecialtyClouds.y) * (1.0 - _UdsMacro.z);
    float nimboPannus = NnkEffectiveNimboPannus(time);
    float hVarStrength = saturate(_NnkLayer2Scale.w) * (1.0 - _UdsMacro.z) * (isLayer2 ? 0.35 : 1.0);
    float gHeight = saturate((formSample.g - 0.76) * 4.1667);
    float macroLift = saturate(macroWave * 0.5 + 0.5);
    float rawTopScale = lerp(0.54, 1.00, saturate(gHeight * 0.74 + macroLift * 0.26));
    if (congestus > 0.001)
    {
        // Summer Cumulus Congestus Massif: two-stage pyramidal profile -> wide stepped bastion shoulders + proud rounded central castle spire (ZERO flat ceiling plateau!)
        float hillMix = saturate(normalizedHill * 0.74 + gHeight * 0.26);
        float broadShoulders = smoothstep(0.04, 0.46, hillMix) * 0.54;
        float centralKeep    = pow(smoothstep(0.32, 0.92, hillMix), 1.22) * 0.46;
        rawTopScale = lerp(rawTopScale, lerp(0.24, 1.00, broadShoulders + centralKeep), congestus);
    }
    float cloudTopScale = lerp(1.0, rawTopScale, max(hVarStrength, congestus));
    float hLocal = hDeformed / max(cloudTopScale, 0.24);
    if (hLocal >= 1.0)
        return float4(0.0, 1.0, fdPos, layerSign * cloudTopScale);

    float profileV = (_UdsFormation.w > 0.5) ? hLocal : (1.0 - hLocal);
    float2 profileUV = float2(saturate(fdPos / 3.0), profileV);
    float profileR = NNK_SAMPLE_2D_CLAMP(_UdsProfileTex, profileUV, 0.0).r;

    float dimProf = saturate(normalizedHill - (1.0 - profileR));
    if (congestus > 0.001)
    {
        // Broad lateral buttress expansion (ZERO skinny chimney waist-pinch!) so the cloud wall looms wide & imposing!
        float shoulderSwell = congestus * 0.22 * smoothstep(0.18, 0.76, hLocal) * smoothstep(0.14, 0.56, normalizedHill);
        dimProf = saturate(dimProf + shoulderSwell);
    }
    if (nimboPannus > 0.001 && fdPos > 0.05)
    {
        // Keep conservative envelope open in lower scud/virga zone [0.02..0.34] when Nimbostratus+Pannus is active
        float scudSupport = nimboPannus * 0.42 * smoothstep(0.015, 0.07, splitAlt) * (1.0 - smoothstep(0.28, 0.40, splitAlt));
        dimProf = max(dimProf, scudSupport);
    }
    return float4(dimProf, hLocal, fdPos, layerSign * cloudTopScale);
}

// ============================================================================
// Stage 1-SC: Clean-Room Sky Creator 3-Layer Main Clouds (Stratus / Stratocumulus / Cumulus)
//   returns float4(scBase, hLocalLayer, fdPos, hScNorm)
// ============================================================================
float4 NnkSampleScMainConservative(float3 worldPos, float alt, float time, bool hybridMode)
{
    float scDeckHeight = NnkGetScDeckHeight();
    float hSc = (alt - _CloudBase) / scDeckHeight;
    if (hSc <= 0.001 || hSc >= 0.505)
        return float4(0.0, 0.0, 0.0, saturate(hSc));

    float finalDensity = NnkApplyCloudPaintOverride(worldPos, NnkEffectivePrimaryDensity(time));
    float cov01 = saturate((finalDensity + 0.14) / 3.14);
    if (cov01 <= 0.002)
        return float4(0.0, 0.0, 0.0, hSc);

    float clearFade = smoothstep(0.0, 0.08, cov01);
    float3 scW = max(_NnkScLayers.xyz, 0.0);
    // Calibrated so cov01=0.24 (Cov=1.8 Fair) -> sparse ~20% sky, cov01=0.46 (Cov=3.8 Partly) -> ~45% broken cumulus,
    // cov01=0.65 (Cov=5.8 Cloudy) -> ~70% thick cloud banks, cov01>=0.88 (Cov=8.8 Overcast) -> seamless 100% cover.
    float covR = lerp(0.55, 1.40, smoothstep(0.58, 0.96, cov01)) * smoothstep(0.52, 0.74, cov01) * scW.x;
    float covG = lerp(0.45, 1.30, smoothstep(0.16, 0.90, cov01)) * smoothstep(0.10, 0.34, cov01) * scW.y;
    float covB = lerp(0.68, 1.32, smoothstep(0.04, 0.85, cov01)) * clearFade * scW.z;
    if (hybridMode)
    {
        covR *= 0.25;
        covG *= 0.65;
        covB *= 0.92;
    }
    float3 cov3 = float3(covR, covG, covB);
    if (max(cov3.x, max(cov3.y, cov3.z)) <= 0.001)
        return float4(0.0, 0.0, max(finalDensity, 0.0), hSc);

    float3 effPos = NnkEffectiveCloudsPosition(time);
    float2 shearXZ = NnkWindShearXZ(saturate(hSc * 2.0));
    float2 mapUV = (worldPos.xz - shearXZ + effPos.xz) / 50000.0;
    float3 mapRGB = NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, mapUV, 0.0).rgb;
    float2 varUV = float2(mapUV.x * 0.7071 - mapUV.y * 0.7071, mapUV.x * 0.7071 + mapUV.y * 0.7071) * 0.85 + float2(0.37, 0.61);
    float3 varRaw = NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, varUV, 0.0).rgb;
    float3 varRGB = saturate((varRaw - 0.08) * 1.15);

    float3 heightVar = float3(0.35, 0.50, 0.58);
    float3 threshold = 1.0 - lerp(cov3, 1.0 - heightVar, hSc);
    float3 potential = mapRGB * lerp(1.0, varRGB, float3(0.40, 0.50, 0.55)) - threshold;
    potential *= step(0.001, cov3);

    float3 layers = NnkScHeightLayers(float4(hSc, hSc, hSc, hSc)).rgb;
    float3 baseLayers = max(potential, 0.0) * layers;
    float scBase = max(baseLayers.x, max(baseLayers.y, baseLayers.z));
    if (scBase <= 0.0005)
        return float4(0.0, 0.0, max(finalDensity, 0.0), hSc);

    float domTop = (baseLayers.z >= baseLayers.x && baseLayers.z >= baseLayers.y)
        ? 0.45
        : ((baseLayers.y >= baseLayers.x) ? 0.24 : 0.10);
    float hLocal = saturate(hSc / domTop);
    return float4(scBase, hLocal, max(finalDensity, 0.0), hSc);
}

float4 NnkSampleConservativeDensity(float3 worldPos, float alt, float time)
{
    int mode = NnkGetMainCloudMode();
    float4 result = float4(0.0, 0.0, 0.0, 1.0);
    if (mode == 1)
    {
        result = NnkSampleScMainConservative(worldPos, alt, time, false);
    }
    else
    {
        result = NnkSampleUdsConservativeOnly(worldPos, alt, time);
        if (mode == 2)
        {
            float udsDim = result.x;
            float layerSgn = result.w < 0.0 ? -1.0 : 1.0;
            float4 consSc = NnkSampleScMainConservative(worldPos, alt, time, true);
            float scGate = consSc.x * saturate(_NnkScParams.y);
            float udsQ = floor(saturate(udsDim) * 1024.0 + 0.5);
            float scQ = floor(saturate(consSc.x) * 1024.0 + 0.5);
            float packedW = layerSgn * (1.0 + udsQ * 2048.0 + scQ);
            result = float4(max(udsDim, scGate), (scGate > udsDim) ? consSc.y : result.y, max(result.z, consSc.z), packedW);
        }
    }
    return result;
}

// [MARKED MODULE: SUPERCELL_ANVIL_CB — Optional Clean-Room Storm System]
// ============================================================================
// Stage 1B: Clean-Room Sky Creator Supercell Anvil Cumulonimbus Envelope
//   Localized 50km storm footprint (.A) + 7.5km base undulation + altitude wind
//   skew + Waist-Pinch core + 3D crown localTop + tapered flanks.
//   Skipped at 0 cost when _NnkCbGeo.x <= 0.002.
//   returns float4(cbBase, hLocalA, anvilMask, overshootMask)
// ============================================================================
float4 NnkSampleArtisticAnvilConservative(float3 worldPos, float alt, float time)
{
    if (_NnkCbGeo.x <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float cbHeight = max(_NnkCbGeo.z, 2000.0);
    float h = (alt - _CloudBase) / cbHeight;
    if (h <= 0.002 || h >= 0.96)
        return float4(0.0, 0.0, 0.0, 0.0);

    float3 effPos = NnkEffectiveCloudsPosition(time);
    float2 windDir = NnkEffectiveWindDirXZ();
    float2 crossWind = float2(-windDir.y, windDir.x);

    float rx = worldPos.x + effPos.x * 0.25 - _NnkCbOffset.x;
    float rz = worldPos.z + effPos.z * 0.25 - _NnkCbOffset.y;
    if (_NnkCbGeo.w < 85000.0)
    {
        float tile = max(_NnkCbGeo.w, 28000.0);
        rx -= round(rx / tile) * tile;
        rz -= round(rz / tile) * tile;
    }

    float xW = rx * windDir.x + rz * windDir.y;
    float zW = rx * crossWind.x + rz * crossWind.y;

    float scStormMapScale = clamp(_NnkCbGeo.w * (50000.0 / 90000.0), 22000.0, 62000.0);
    float xSkewed = xW - _NnkCbLook.x * pow(saturate(h), 1.25);
    if (abs(xSkewed) > scStormMapScale * 0.46 || abs(zW) > scStormMapScale * 0.46)
        return float4(0.0, 0.0, 0.0, 0.0);

    float2 stormUV = float2(xSkewed, zW) / scStormMapScale + 0.5;
    float4 stormTex = NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, stormUV, 0.0);
    float mapA = stormTex.a;
    if (mapA <= 0.002)
        return float4(0.0, 0.0, 0.0, 0.0);

    float isCore = smoothstep(0.60, 0.88, mapA);
    float crown = saturate(stormTex.g * 0.65 + stormTex.b * 0.35);
    // Sleeker stratospheric anvil deck (~0.83) on downwind wing + proud 0.97 overshooting dome on core
    float localTop = lerp(lerp(0.80, 0.86, crown), lerp(0.88, 0.97, crown), isCore);
    // Gentle non-periodic organic base relief + Optional True-3D Downward-Sagging Mammatus Pouches on Anvil Overhang!
    float mammatusAmt = saturate(_NnkSpecialtyClouds.x);
    float overhangWing = smoothstep(0.08, 0.34, mapA) * (1.0 - smoothstep(0.48, 0.72, mapA));
    float organicBase = saturate(0.5 + (stormTex.g - 0.5) * 0.50 + (stormTex.b - 0.5) * 0.30);
    float baseLift = saturate(1.0 - organicBase) * lerp(0.020, 0.008, isCore) * (1.0 - smoothstep(0.03, 0.22, h));
    float hUndulated = h - baseLift + (stormTex.g - 0.5) * 0.018 * (1.0 - smoothstep(0.05, 0.25, h));
    if (mammatusAmt > 0.005 && overhangWing > 0.01 && h > 0.12 && h < 0.68)
    {
        // Expand _NnkScShapeTex.g around its [0.48..0.84] mean at 2.3km scale so plump bulbous hemispheres sag boldly by ~1100m!
        float3 mamUVW = (worldPos + float3(effPos.x * 0.25, effPos.y * 0.35 - _CloudBase, effPos.z * 0.25)) / float3(2350.0, 1750.0, 2350.0);
        float4 mamSc = NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, mamUVW, 1.0);
        float mamDome = smoothstep(0.48, 0.84, mamSc.g); // full 0.0 -> 1.0 rounded pouch relief!
        float mamZone = overhangWing * smoothstep(0.12, 0.24, h) * (1.0 - smoothstep(0.52, 0.66, h));
        hUndulated += (0.58 - mamDome) * 0.30 * mammatusAmt * mamZone;
    }
    float hLocalA = hUndulated / max(localTop, 0.50);
    if (hLocalA <= 0.002 || hLocalA >= 0.90)
        return float4(0.0, 0.0, 0.0, 0.0);

    float cov = saturate(_NnkCbGeo.x);
    float anvilAmt = saturate(_NnkCbGeo.y);
    float effHeightVarA = 0.46 * (1.0 - anvilAmt * 0.85);
    float thresholdA = 1.0 - lerp(cov, 1.0 - effHeightVarA, hLocalA);
    float potentialA = mapA * cov - thresholdA;

    // Sky Creator anvil waist-pinch + organic flanking base taper (extended cleanly when Mammatus pouches hang beneath anvil!)
    float mammatusSag = mammatusAmt * overhangWing * smoothstep(0.24, 0.48, hLocalA) * (1.0 - smoothstep(0.54, 0.68, hLocalA)) * 0.46;
    float pinch = anvilAmt * 0.68 * (1.0 - smoothstep(0.06, 0.56, hLocalA)) * (1.0 - mammatusAmt * overhangWing * 0.68);
    float pinchedPot = saturate((potentialA + mammatusSag - pinch) / max(1.0 - pinch, 0.25));
    float flankSoftBase = smoothstep(0.004, lerp(0.16, 0.07, isCore), hLocalA);
    float topTaper = 1.0 - pow(saturate((hLocalA - 0.54) / 0.36), 2.0);
    float cbBase = pinchedPot * flankSoftBase * topTaper;
    if (cbBase <= 0.001)
        return float4(0.0, 0.0, 0.0, 0.0);

    float anvilStartH = lerp(0.55, 0.28, mammatusAmt);
    float anvilMask = smoothstep(anvilStartH, anvilStartH + 0.15, hLocalA) * (1.0 - smoothstep(0.46, 0.68, mapA) * 0.90);
    float overshootMask = isCore * smoothstep(0.72, 0.88, hLocalA);
    return float4(cbBase, hLocalA, anvilMask, overshootMask);
}
// [/MARKED MODULE: SUPERCELL_ANVIL_CB]

// Expand compressed [0.36..0.72] 3DCells.R Worley F1 FBM into full [0..1] concave crevices
// without altering the baked texture channels shared by domain warp (G) and Supercell CB towers (G).
float NnkExpandCellR(float rawR)
{
    return saturate((rawR - 0.36) * 2.78);
}

// Expand 3DCells.G (k=2,3,6 medium billows) into full [0..1] crevices.
float NnkExpandCellG(float rawG)
{
    return saturate((rawG - 0.34) * 2.86);
}

// Sky Creator single-pixel cone-footprint mip anti-aliasing:
// Returns 0.0 strictly for all close-up clouds (<= 1700m, preserving 100% 256^3 Mip 0 crispness),
// and smoothly filters sub-pixel high-octave ridges to exact pixel width at medium/far range.
float NnkPixelFootprintMip(float rayDist, float rayFootprint, float domainMeters)
{
    float nearMipGate = smoothstep(1700.0, 2700.0, rayDist);
    if (nearMipGate <= 0.001)
        return 0.0;
    float effFootprint = clamp(rayFootprint, 0.0008, 0.0016);
    float pixelMeters = rayDist * effFootprint;
    float featureMeters = max(domainMeters / 22.0, 0.05);
    return clamp(log2(max(pixelMeters / featureMeters, 1.0)), 0.0, 1.75) * nearMipGate;
}

// ============================================================================
// Stage 2A helper: UDS V11 Daily Clouds Physical Extinction (m^-1)
// ============================================================================
float NnkEvaluateUdsDayExtinction(float3 worldPos, float alt, float4 consDay, float rayDist, bool allowHF, float time, float cellsMip, float rayFootprint = 0.0010)
{
    if (consDay.x <= 0.0001)
        return 0.0;

    float3 effPos = NnkEffectiveCloudsPosition(time);
    float dimProf = consDay.x;
    float hLocal = consDay.y;
    float finalDensity = consDay.z;
    bool isLayer2 = consDay.w < 0.0;

    float profileV = (_UdsFormation.w > 0.5) ? hLocal : (1.0 - hLocal);
    float2 profileUV = float2(saturate(finalDensity / 3.0), profileV);
    float3 profileRGB = NNK_SAMPLE_2D_CLAMP(_UdsProfileTex, profileUV, 0.0).rgb;

    float nearGate = allowHF ? (1.0 - smoothstep(2200.0, 9500.0, rayDist)) : 0.0;
    float bottomSmooth = max(_NnkPrecision.x, 0.02);
    float edgeCrisp = saturate(_NnkPrecision.y);
    float nearDetail = max(_NnkPrecision.z, 0.0);
    float wispyEdge = saturate(_NnkPrecision.w);

    // Preserve smooth overhead cloud-bottom 3D relief within < 9.5 km while fading cleanly to 0 at hLocal == 0.
    float bottomCarveFloor = nearGate * min(nearDetail, 1.0) * 0.40
        * smoothstep(0.0, max(bottomSmooth * 0.65, 0.03), hLocal)
        * (1.0 - smoothstep(0.28, 0.56, hLocal));
    float coreSolid = saturate(_NnkClusterStyle.z);
    float interiorProtect = 1.0 - coreSolid * 0.78 * smoothstep(0.18, 0.50, dimProf);
    float erosionWeight = _UdsErosion.x * max(max(profileRGB.b, _UdsFloor.w), bottomCarveFloor) * interiorProtect;
    float finalShape = dimProf;
    float distThinWisp = smoothstep(1850.0, 3100.0, rayDist) * (1.0 - smoothstep(0.035, 0.14, dimProf));
    float wispGuard = 0.0;
    float topCoh = NnkGetTopCohesion() * (1.0 - _UdsMacro.z);
    float crestCohesion = topCoh * smoothstep(0.26, 0.52, hLocal);
    float outlierClean = crestCohesion * (1.0 - smoothstep(0.04, 0.25, dimProf));
    float crestAntiChop = crestCohesion * (1.0 - smoothstep(0.10, 0.32, dimProf));
    float upperThinMask = outlierClean;

    if (_UdsMacro.z < 0.999)
    {
        float normAltDay = saturate((alt - _CloudBase) / max(_CloudThickness, 1.0));
        float2 shearXZ = NnkWindShearXZ(normAltDay);
        float3 shiftPos = float3(worldPos.x - shearXZ.x, worldPos.y, worldPos.z - shearXZ.y)
                        + float3(effPos.x, effPos.y - _CloudBase, effPos.z);

        // Optional 2D bottom curl perturbation (reads centered curl vector in _NnkOvercastTurbTex.gb).
        if (_NnkDetailExtra.x > 0.001 && hLocal < 0.55)
        {
            float2 cGB = NNK_SAMPLE_2D_REPEAT(_NnkOvercastTurbTex, (worldPos.xz - shearXZ + effPos.xz) / 4200.0, 0.0).gb;
            if (cGB.x + cGB.y > 0.002)
            {
                float2 curlXZ = (cGB * 2.0 - 1.0) * (1.0 - smoothstep(0.10, 0.55, hLocal)) * _NnkDetailExtra.x * 900.0;
                shiftPos.xz += curlXZ;
            }
        }

        // Main 3D Worley FBM cell sample (1180m horizontal, 800m vertical for crisp 1100m domes).
        float3 scale3D = float3(
            max(_UdsNoiseScaleCm.x * 0.01, 100.0),
            max(_UdsNoiseScaleCm.z * 0.01, 100.0),
            max(_UdsNoiseScaleCm.y * 0.01, 100.0));
        float minScale = min(scale3D.x, min(scale3D.y, scale3D.z));
        float3 base3DPos = shiftPos / scale3D;
        float3 mainRGB = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos, cellsMip * 0.35).rgb;

        float mainBillow = (_UdsFormation.w > 0.5) ? lerp(mainRGB.r, mainRGB.g, 0.18) : mainRGB.r;
        float erodeVal = lerp(mainBillow, 0.5, _UdsMacro.z);
        float plumpness = NnkGetBillowPlumpness() * (1.0 - _UdsMacro.z);
        if (plumpness > 0.001)
            erodeVal = lerp(erodeVal, erodeVal * erodeVal * (3.0 - 2.0 * erodeVal) * 0.94, plumpness * 0.42);
        // Controllable Top Cohesion (0 = original scattered crumbs, 0.68 = natural cohesive crowns):
        // evaporates detached floating Worley islands in upper low-dimProf fringes while keeping thick towers >= 0.32 untouched.
        erodeVal = lerp(erodeVal, max(erodeVal, 0.58), outlierClean * 0.90);
        float neckBridge = crestCohesion * smoothstep(0.18, 0.28, dimProf) * (1.0 - smoothstep(0.28, 0.42, dimProf));
        float erodePow = clamp(_UdsFloor.z, 1.0, 4.0);
        float baseCloudShape = dimProf - pow(max(erodeVal, 0.0), erodePow) * (erosionWeight * (1.0 - 0.20 * neckBridge));

        // NEW CLOUD GENUS — Summer Cumulus Congestus Broad Lateral Cauliflower Buttresses (core-safe, ZERO Swiss-cheese holes!):
        float congestusAmt = saturate(_NnkSpecialtyClouds.y) * (1.0 - _UdsMacro.z);
        if (congestusAmt > 0.005 && hLocal > 0.14 && baseCloudShape > -0.14)
        {
            float4 scTurret = NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, shiftPos / float3(3400.0, 1950.0, 3400.0), cellsMip * 0.25);
            float turretLobes = scTurret.g * 0.62 + scTurret.b * 0.38;
            float turretZone = smoothstep(0.14, 0.58, hLocal) * (1.0 - smoothstep(0.76, 0.96, hLocal));
            float posBulge = max(turretLobes - 0.44, -0.04 * smoothstep(0.38, 0.72, dimProf));
            baseCloudShape += posBulge * 0.44 * congestusAmt * turretZone;
        }
        finalShape = baseCloudShape;
        wispGuard = 1.0 - smoothstep(0.015, 0.115, baseCloudShape);

        // Polarity-correct V13 pure-subtraction HF cauliflower carving (3.2x / 5.76x / 10.37x).
        float3 warp = mainRGB * _UdsErosion.z;
        float nonOvercast = 1.0 - _UdsMacro.z;
        float hfTopCalm = (1.0 - 0.72 * crestAntiChop) * (1.0 - plumpness * 0.28);
        if (allowHF && _UdsErosion.w > 0.3 && _UdsErosion.y > 0.001 && nonOvercast > 0.001)
        {
            float hfZeroDist = max(_UdsDistance.x * 0.01, 3000.0);
            float origHfOct = min((hfZeroDist / max(rayDist, 120.0)) * 0.45, _UdsErosion.w);
            if (origHfOct > 0.3)
            {
                float hfOct = origHfOct;
                float hfCarve = 0.0;
                float str = 0.72;
                float octFreq = 3.2;
                float3 hfUVW = base3DPos * 3.2;
                [unroll]
                for (int o = 0; o < 3; o++)
                {
                    if (hfOct <= 0.3) break;
                    float octW = saturate((hfOct - 0.3) * 2.5);
                    float thinPerf = max(wispGuard, distThinWisp);
                    float baseOctMip = max(cellsMip * 0.25, NnkPixelFootprintMip(rayDist, rayFootprint, minScale / octFreq));
                    float octMip = (o == 0) ? baseOctMip : max(baseOctMip, thinPerf * ((o == 1) ? 1.15 : 1.50));
                    float4 s4 = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, hfUVW + warp, octMip);
                    float crev = (o == 0) ? NnkExpandCellR(s4.r) : NnkExpandCellG(s4.g);
                    float thinGuard = (o == 0) ? lerp(1.0, 0.85, distThinWisp)
                                    : ((o == 1) ? lerp(1.0, 0.30, thinPerf) : (1.0 - thinPerf));
                    hfCarve += pow(crev, 1.90) * str * octW * thinGuard;
                    str *= 0.54;
                    octFreq *= 1.80;
                    hfUVW *= 1.80;
                    hfOct -= 1.0;
                }
                float hfSmoothGate = saturate((origHfOct - 0.3) * 2.5);
                float hfBoost = 1.0 + nearGate * nearDetail * 0.50;
                float hfEnv = lerp(mainRGB.b, max(mainRGB.b, 0.70), nearGate * 0.55);
                float outerBand = 1.0 - smoothstep(0.46, 0.94, dimProf) * lerp(0.65, 0.46, nearGate);
                finalShape = baseCloudShape
                           - hfCarve * (_UdsErosion.y * hfBoost * hfEnv * 0.56) * outerBand * hfSmoothGate * nonOvercast * hfTopCalm;
            }
        }

        // NNK Near-Field Precision: V13 dual-scale cauliflower (3.4x + 6.4x) + 12.8x meter-scale micro-vapor wisps
        if (allowHF && _UdsFormation.w > 0.5 && (nearGate * nearDetail > 0.005 || wispyEdge > 0.005))
        {
            float outerZone = 1.0 - smoothstep(0.42, 0.92, dimProf) * 0.72;
            float undersideZone = smoothstep(0.01, max(bottomSmooth, 0.05), hLocal) * (1.0 - smoothstep(0.30, 0.60, hLocal));
            float detailZone = max(outerZone, undersideZone);
            if (nearGate * nearDetail > 0.005 && detailZone > 0.001 && nonOvercast > 0.001)
            {
                float thinPerf = max(wispGuard, distThinWisp);
                float mip34 = NnkPixelFootprintMip(rayDist, rayFootprint, minScale / 3.4);
                float cellMidR = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos * 3.4 + warp * 0.78, mip34).r;
                float midCrev = NnkExpandCellR(cellMidR);
                float carve = pow(midCrev, 2.00) * (nearDetail * 0.19) * lerp(1.0, 0.50, distThinWisp);

                float ultraNearGate = (1.0 - smoothstep(1200.0, 3800.0, rayDist)) * lerp(1.0, 0.22, thinPerf);
                if (ultraNearGate > 0.005)
                {
                    float mip64 = max(NnkPixelFootprintMip(rayDist, rayFootprint, minScale / 6.4), thinPerf * 1.20);
                    float cellFineR = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos * 6.4 + warp * 1.10, mip64).r;
                    float fineCrev = NnkExpandCellR(cellFineR);
                    carve += pow(fineCrev, 2.05) * (nearDetail * 0.11) * ultraNearGate;
                }

                float microGate = (1.0 - smoothstep(900.0, 2200.0, rayDist)) * (1.0 - thinPerf);
                if (microGate > 0.005)
                {
                    float mip128 = max(NnkPixelFootprintMip(rayDist, rayFootprint, minScale / 12.8), thinPerf * 1.50);
                    float4 microS = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos * 12.8 + warp * 1.35, mip128);
                    float microCrev = lerp(NnkExpandCellR(microS.r), 1.0 - microS.a, 0.38);
                    carve += pow(microCrev, 2.15) * (nearDetail * 0.075) * microGate;
                }

                float baseEase = smoothstep(0.0, max(bottomSmooth * 0.75, 0.04), hLocal);
                finalShape -= carve * (nearGate * detailZone * nonOvercast * baseEase * hfTopCalm);
            }
            if (wispyEdge > 0.005 && nonOvercast > 0.001)
            {
                float rimMask = smoothstep(0.0, 0.14, dimProf) * (1.0 - smoothstep(0.14, 0.44, dimProf));
                if (rimMask > 0.001)
                {
                    float wispHeightMask = lerp(1.0, 0.28, smoothstep(0.32, 0.80, hLocal)) * (1.0 - 0.45 * upperThinMask);
                    float mipWisp = max(cellsMip * 0.25, NnkPixelFootprintMip(rayDist, rayFootprint, minScale / 2.6));
                    float wispA = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos * 2.6 + warp * 0.62, mipWisp).a;
                    finalShape -= (1.0 - wispA) * (wispyEdge * 0.16) * rimMask * wispHeightMask * (0.50 + 0.50 * nearGate) * nonOvercast;
                }
            }
        }
    }
    else
    {
        finalShape = dimProf - 0.125 * erosionWeight;
    }

    if (finalShape <= 0.0 && _NnkSpecialtyClouds.z <= 0.005)
        return 0.0;

    // NEW CLOUD GENUS #6 — Nimbostratus + Pannus / Stratus Fractus (暴风雨压城雨层云 + 贴地破片碎雨云 + 倾斜雨幡):
    float nimboPannusAmt = saturate(_NnkSpecialtyClouds.z);
    float virgaExt = 0.0;
    if (nimboPannusAmt > 0.005)
    {
        float normH = saturate((alt - _CloudBase) / max(_CloudThickness, 1.0));
        // Separate upper heavy Nimbostratus deck (normH >= 0.26) from lower wind-torn Pannus scud shreds (normH < 0.24)
        float upperDeckGate = smoothstep(0.22, 0.36, normH);
        finalShape *= lerp(1.0, upperDeckGate, nimboPannusAmt * 0.92);

        if (normH < 0.34)
        {
            float2 windDir = NnkEffectiveWindDirXZ();
            float3 scudPos = worldPos + float3(effPos.x * 1.65, 0.0, effPos.z * 1.65);
            float2 turb2D = (NNK_SAMPLE_2D_REPEAT(_NnkOvercastTurbTex, scudPos.xz / 3400.0, 0.0).gb * 2.0 - 1.0) * 480.0;
            float3 uvwScud = float3(scudPos.x + turb2D.x, worldPos.y * 2.2, scudPos.z + turb2D.y) / 1280.0;
            float4 scScud = NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, uvwScud, cellsMip * 0.35);
            float4 cellScud = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, uvwScud * 2.3, cellsMip * 0.35);
            float scudBand = smoothstep(0.02, 0.10, normH) * (1.0 - smoothstep(0.18, 0.30, normH));
            float scudPot = (scScud.b * 0.60 + cellScud.a * 0.40) * scudBand;
            float raggedShred = smoothstep(0.46, 0.76, scudPot) * nimboPannusAmt * 0.68;
            finalShape = max(finalShape, raggedShred);

            // Slanted distant Virga rain shafts hanging from Nimbostratus belly
            float3 virgaPos = worldPos - float3(windDir.x, 0.0, windDir.y) * ((1.0 - normH) * 1150.0) + effPos * 0.85;
            float virgaStreak = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, virgaPos / float3(1450.0, 9500.0, 1450.0), 0.5).a;
            float virgaRegion = NNK_SAMPLE_2D_REPEAT(_NnkOvercastTurbTex, virgaPos.xz / 8500.0, 0.0).r;
            virgaExt = smoothstep(0.38, 0.82, virgaStreak) * smoothstep(0.32, 0.74, virgaRegion)
                     * smoothstep(0.0, 0.05, normH) * (1.0 - smoothstep(0.22, 0.34, normH)) * nimboPannusAmt * 0.0014;
        }
        if (finalShape <= 0.0 && virgaExt <= 1e-6)
            return 0.0;
    }

    float unitScale = (_UdsFormation.w > 0.5) ? 0.070 : 1.0;
    float profileExt;
    float shaped = finalShape;
    if (_UdsFormation.w > 0.5)
    {
        float nonOvercast = 1.0 - _UdsMacro.z * 0.75;
        float effEdgeCrisp = edgeCrisp * (1.0 - 0.75 * upperThinMask);
        float bottomRamp = smoothstep(0.0, bottomSmooth, hLocal);
        float topRamp = 1.0 - smoothstep(lerp(0.92, 0.78, upperThinMask), 1.0, hLocal);
        float gExp = lerp(2.45, 1.55, effEdgeCrisp);
        float baseLiftTarget = max(profileRGB.g, 0.36 * bottomRamp * topRamp);
        float effProfG = lerp(profileRGB.g, baseLiftTarget, nearGate * effEdgeCrisp * nonOvercast * 0.58);
        profileExt = pow(max(effProfG, 0.0), gExp) * bottomRamp;

        float shapeExp = lerp(1.0, 0.74, effEdgeCrisp * (0.45 + 0.55 * nearGate) * nonOvercast);
        // Dual-zone feathery translucent outer rim (VRChat Lakeside / Godot soft-rim optics):
        // Feather ONLY the outermost 100-180m cloud perimeter (finalShape < 0.15) so sky & sun aureole bleed softly
        // through thin rims, while keeping inner cloud domes (finalShape >= 0.15) crisply sculpted and opaque!
        float softRim = NnkGetSoftRimWidth();
        float coreLock = smoothstep(0.035, 0.15, finalShape);
        float rimFeather = softRim * nonOvercast * (1.0 - coreLock);
        float effShapeExp = lerp(shapeExp, 1.48, rimFeather);
        float crispGain = lerp(1.0, 1.28, effEdgeCrisp * nonOvercast * (1.0 - rimFeather * 0.80));
        float crispShaped = pow(max(finalShape, 0.0), effShapeExp) * crispGain;
        float thinPerfOut = max(max(wispGuard, distThinWisp), upperThinMask * 0.85);
        float microZeroRamp = smoothstep(0.0, lerp(0.008, 0.030, thinPerfOut), finalShape);
        shaped = lerp(finalShape * lerp(0.90, 0.62, rimFeather), crispShaped, microZeroRamp);
    }
    else
    {
        profileExt = profileRGB.g * profileRGB.g * profileRGB.g;
    }
    float ext = max(shaped, 0.0) * (_UdsFormation.z * unitScale) * profileExt + virgaExt;
    if (isLayer2)
        ext *= max(_NnkLayerParams.w, 0.05);
    return ext;
}

// ============================================================================
// Stage 2-SC / 2B helper: Shared Clean-Room Sky Creator 3D Shape + Detail Remap
//   Used identically by Supercell Anvil CB AND Sky Creator Main Clouds so storm
//   and everyday clouds share 100% unified billow texture and softness.
// ============================================================================
float NnkEvaluateScVolumeExtinction(
    float3 worldPos, float baseVal, float hParam, float anvilEff,
    float anvilMask, float stormWeight, float driftScale,
    float rayDist, bool allowHF, float time, float cellsMip, float rayFootprint = 0.0010)
{
    if (baseVal <= 0.0005)
        return 0.0;

    float3 effPos = NnkEffectiveCloudsPosition(time);
    float2 windDir = NnkEffectiveWindDirXZ();
    float scScale = max(_NnkScParams.z, 2000.0);
    float stormScale = lerp(scScale, scScale * 0.75, stormWeight);

    float3 scShiftPos = worldPos + float3(effPos.x * driftScale, effPos.y * 0.35 - _CloudBase, effPos.z * driftScale);
    float alongPos = dot(scShiftPos.xz, windDir);
    float stretchAmt = anvilEff * smoothstep(0.52, 0.72, hParam);
    float3 shapePos = scShiftPos - float3(windDir.x, 0.0, windDir.y) * (alongPos * (1.0 - rcp(lerp(1.0, 1.22, stretchAmt))));
    float3 shapeUVW = shapePos / float3(stormScale, stormScale * 0.85, stormScale);

    float mammatusAmt = saturate(_NnkSpecialtyClouds.x) * stormWeight;
    float mamLaminarShield = mammatusAmt * anvilMask * (1.0 - smoothstep(0.56, 0.72, hParam));

    // 1. 6km (4.5km for storms) 128^3/256^3 3D Shape Noise Remap (_NnkScShapeTex: R=Perlin-Worley, GBA=1x/2x/3x Inv Worley)
    float4 scShape = NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, shapeUVW, cellsMip * 0.35);
    const float4 shapeWeights = float4(0.50, 0.625, 0.25, 0.125);
    float low = -(1.0 - dot(scShape.gba, shapeWeights.gba));
    float shapeRemap = saturate((scShape.r * (shapeWeights.x - 0.5) - low) / max(1.0 - low, 0.0001));
    float4 params = NnkScHeightParams(hParam);
    float effParamR = lerp(max(params.x, 0.46), max(params.x, 0.28), smoothstep(0.18, 0.48, baseVal));
    float trunkSculpt = lerp(1.0, 1.42, stormWeight * (1.0 - anvilEff));
    float shapeCarve = saturate(shapeRemap * trunkSculpt) * lerp(1.0, effParamR, anvilEff) * (1.0 - mamLaminarShield * 0.75);
    float body = NnkScRemap(baseVal, shapeCarve);
    if (body <= 0.0005)
        return 0.0;

    // 2. 4km Turbulence Warp + 1500m (_CellsPeriod=2 -> 750m primary cell) Detail Remap (_UdsCellsTex)
    // Shield Mammatus pouches from boiling cauliflower crevices so hanging pouches stay laminar & silky-smooth!
    float3 turb = (NNK_SAMPLE_2D_REPEAT(_NnkOvercastTurbTex, scShiftPos.xz / 4000.0, 0.0).gba * 2.0 - 1.0)
                * (0.25 * lerp(params.z, 0.35, (1.0 - anvilEff) * stormWeight * smoothstep(0.45, 0.85, hParam)));
    float3 detUVW = shapePos / float3(1500.0, 1150.0, 1500.0) + turb;
    float4 detSample = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, detUVW, cellsMip * 0.35);
    float crev = lerp(NnkExpandCellG(detSample.g), NnkExpandCellR(detSample.r), 0.45);
    float scDetail = lerp((1.0 - crev) * 0.62, pow(crev, 1.48), saturate(hParam * 20.0));
    float detStrength = lerp(0.28, 0.30, stormWeight) * saturate(_UdsErosion.x / 1.20) * (1.0 - mamLaminarShield * 0.92);
    float detErosion = scDetail * detStrength * lerp(1.0, params.y, anvilEff);
    body = NnkScRemap(body, detErosion);
    float trunkLobe = (1.0 - detSample.b) * 0.16 * stormWeight * (1.0 - anvilEff) * smoothstep(0.04, 0.22, hParam) * (1.0 - mamLaminarShield);
    body = NnkScRemap(body, trunkLobe);
    if (body <= 0.0001)
        return 0.0;

    // 3. Close-up <14km storm tower 2.8x + <9.5km 5.8x crisp cauliflower parity (zero on anvil wing & Mammatus!)
    float detAllow = lerp(1.0, params.y, anvilEff) * (1.0 - mamLaminarShield * 0.96);
    float nearGate = allowHF ? (1.0 - smoothstep(2500.0, 14000.0, rayDist)) : 0.0;
    float nearDetail = max(_NnkPrecision.z, 0.0);
    if (nearGate * nearDetail > 0.005 && detAllow > 0.05)
    {
        float rimMask = 1.0 - smoothstep(0.32, 0.85, baseVal) * 0.72;
        float mip28 = max(cellsMip * 0.25, NnkPixelFootprintMip(rayDist, rayFootprint, 1150.0 / 2.8));
        float3 hfUVW = detUVW * 2.8 + (detSample.rgb - 0.5) * 0.25;
        float hfCrev = NnkExpandCellR(NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, hfUVW, mip28).r);
        float hfCarve = pow(hfCrev, 2.0) * (nearDetail * 0.16) * nearGate * detAllow * rimMask;

        float fineStormGate = 1.0 - smoothstep(1800.0, 9500.0, rayDist);
        if (fineStormGate > 0.005)
        {
            float mip58 = max(cellsMip * 0.25, NnkPixelFootprintMip(rayDist, rayFootprint, 1150.0 / 5.8));
            float3 hfUVW2 = detUVW * 5.8 + (detSample.rgb - 0.5) * 0.32;
            float hfCrev2 = NnkExpandCellR(NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, hfUVW2, mip58).r);
            hfCarve += pow(hfCrev2, 2.10) * (nearDetail * 0.09) * fineStormGate * detAllow * rimMask;
        }

        body = NnkScRemap(body, hfCarve);
        if (body <= 0.0001)
            return 0.0;
    }

    // 4. Soft glaciated downwind anvil ice-crystal margin feathering (gentle 1.8x elongation, zero spiky needles)
    if (anvilEff > 0.20 && hParam > 0.54 && body < 0.26)
    {
        float3 anvStreakPos = scShiftPos - float3(windDir.x, 0.0, windDir.y) * (alongPos * 0.44);
        float wispA = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, anvStreakPos / float3(3400.0, 1900.0, 3400.0), cellsMip * 0.45).a;
        float wingFade = (1.0 - smoothstep(0.03, 0.26, body)) * smoothstep(0.54, 0.70, hParam);
        body = NnkScRemap(body, (1.0 - wispA) * 0.08 * anvilEff * wingFade);
        if (body <= 0.0001)
            return 0.0;
    }

    // 4b. NEW STORM FEATURE — Pendulous Anvil-Underside Mammatus Pouches (砧底悬垂乳状云袋):
    // Laminar single-octave 1.9km smooth cellular buoyancy pouches hanging beneath the overhanging anvil shelf!
    if (mammatusAmt > 0.005 && anvilMask > 0.12 && hParam > 0.24 && hParam < 0.64)
    {
        float pouchZone = anvilMask * smoothstep(0.24, 0.36, hParam) * (1.0 - smoothstep(0.52, 0.64, hParam));
        if (pouchZone > 0.01)
        {
            float3 mamPos = (worldPos + float3(effPos.x * 0.25, effPos.y * 0.35 - _CloudBase, effPos.z * 0.25)) / float3(2350.0, 1750.0, 2350.0);
            float mamG = NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, mamPos, 1.0).g;
            float pouchDome = smoothstep(0.48, 0.84, mamG);
            // Protect thin anvil perimeter (baseVal < 0.26) & clamp minimum floor so creases NEVER punch bright white sky holes through the dark anvil!
            float rimHoleGuard = smoothstep(0.12, 0.32, baseVal);
            float creaseCarve = pow(saturate(1.0 - pouchDome), 1.55) * 0.56 * rimHoleGuard;
            float sagProfile = smoothstep(0.62, 0.32, hParam);
            float sculptedMam = body + (pouchDome * 0.44 * sagProfile - creaseCarve * lerp(0.25, 0.78, sagProfile)) * mammatusAmt * pouchZone;
            body = clamp(sculptedMam, body * 0.36, 1.0);
            if (body <= 0.0001)
                return 0.0;
        }
    }

    // 5. Physical extinction (m^-1) with natural outer-skin rolloff matching UDS light penetration
    float alpha = saturate(params.w) * 2.0;
    float baseExt = lerp(lerp(0.0020, 0.055, saturate(alpha)), 0.095, saturate(alpha - 1.0));
    float anvilThin = lerp(1.0, 0.52, anvilMask * (1.0 - smoothstep(0.16, 0.56, baseVal) * 0.42));
    float densityMul = lerp(1.55, max(_NnkCbLook.z, 0.0) * anvilThin, stormWeight);
    float scSoftRim = NnkGetSoftRimWidth() * (1.0 - stormWeight) * (1.0 - smoothstep(0.05, 0.20, body));
    float shapedBody = pow(max(body, 0.0), lerp(1.25, 1.56, scSoftRim));
    return shapedBody * baseExt * (_UdsFormation.z / 9.2) * densityMul;
}

void NnkUnpackHybridConsDay(float4 consDay, out float udsDim, out float scRaw)
{
    float mag = max(abs(consDay.w) - 1.0, 0.0);
    float udsQ = floor((mag + 0.25) / 2048.0);
    float scQ = max(mag - udsQ * 2048.0, 0.0);
    udsDim = udsQ * (1.0 / 1024.0);
    scRaw = scQ * (1.0 / 1024.0);
}

// ============================================================================
// Stage 2: Unified Physical Extinction (m^-1) + CB Weight
// ============================================================================
float2 NnkSampleV11UnifiedExtinction(float3 worldPos, float alt, float4 consDay, float4 consCB,
    float rayDist, bool allowHF, float time, float rayFootprint = 0.0016)
{
    bool hasDay = consDay.x > 0.0001;
    bool hasStorm = consCB.x > 0.001;
    if (!hasDay && !hasStorm)
        return float2(0.0, 0.0);

    int mainMode = NnkGetMainCloudMode();
    float footprintMeters = max(rayDist * rayFootprint, 1.0);
    float footprintMip = clamp(log2(max(footprintMeters / 18.0, 1.0)), 0.0, 2.5);
    float cellsMip = max(saturate((rayDist - 18000.0) / 32000.0) * 1.15, footprintMip * 0.65);

    float extDay = 0.0;
    float extCB = 0.0;
    float hybUdsDim = consDay.x;
    float hybScRaw = 0.0;
    if (hasDay && mainMode == 2)
        NnkUnpackHybridConsDay(consDay, hybUdsDim, hybScRaw);

    if (hasDay && mainMode != 1)
    {
        float4 consUds = (mainMode == 2) ? float4(hybUdsDim, consDay.y, consDay.z, consDay.w) : consDay;
        extDay = NnkEvaluateUdsDayExtinction(worldPos, alt, consUds, rayDist, allowHF, time, cellsMip, rayFootprint);
    }

    float scBase = 0.0;
    float hParam = 0.0;
    float anvilMask = 0.0;
    float stormDom = 0.0;
    float scGain = 1.0;

    if (mainMode == 1)
    {
        float cbBase = hasStorm ? consCB.x : 0.0;
        float mainBase = hasDay ? consDay.x : 0.0;
        scBase = max(mainBase, cbBase);
        stormDom = hasStorm ? (hasDay ? saturate(cbBase / max(mainBase + cbBase, 1e-4)) : 1.0) : 0.0;
        hParam = lerp(hasDay ? consDay.w : 0.0, consCB.y, stormDom);
        anvilMask = stormDom * consCB.z;
    }
    else
    {
        float hyb = saturate(_NnkScParams.y);
        float cbBase = hasStorm ? consCB.x : 0.0;
        if (hasStorm && cbBase >= hybScRaw * hyb)
        {
            scBase = cbBase;
            hParam = consCB.y;
            anvilMask = consCB.z;
            stormDom = 1.0;
            scGain = 1.0;
        }
        else if (mainMode == 2 && hybScRaw > 0.0005)
        {
            scBase = hybScRaw;
            hParam = saturate((alt - _CloudBase) / NnkGetScDeckHeight());
            stormDom = 0.0;
            scGain = hyb;
        }
    }

    if (scBase > 0.0005)
    {
        float cbAnvilEff = anvilMask * saturate(_NnkCbGeo.y);
        float extSc = NnkEvaluateScVolumeExtinction(
            worldPos, scBase, hParam, cbAnvilEff,
            anvilMask, stormDom, lerp(1.0, 0.25, stormDom), rayDist, allowHF, time, cellsMip, rayFootprint) * scGain;
        if (stormDom > 0.5 || mainMode == 1)
        {
            extDay = max(extDay, extSc * (1.0 - stormDom));
            extCB = extSc * stormDom;
        }
        else
        {
            extDay = max(extDay, extSc);
        }
    }

    float extTotal = max(extDay, extCB);
    float cbWeight = extTotal > 1e-6 ? saturate(extCB / (extDay + extCB + 1e-6)) : 0.0;

    float closeOffset = max(_UdsDistance.y * 0.01, 0.0);
    float closeSpan = max(_UdsDistance.z * 0.01, 1.0);
    float closeFade = saturate((rayDist - closeOffset) / closeSpan);
    float effFarDist = clamp(_MaxCloudDistance, 12000.0, 140000.0);
    float farFade = allowHF ? (1.0 - smoothstep(effFarDist * 0.80, effFarDist, rayDist)) : 1.0;

    return float2(max(extTotal * closeFade * farFade, 0.0), cbWeight);
}

// Gentle 2D overcast underside modulation (active only for heavy overcast sheets > 6.5 coverage).
float NnkSampleOvercastUndersideMod(float3 originWS, float3 direction, float time)
{
    float camAlt = NnkSphericalAltitude(originWS);
    if (camAlt >= _CloudBase || abs(direction.y) <= 0.015 || _NnkDetailExtra.y <= 0.001)
        return 1.0;
    float planeT = (_CloudBase - camAlt) / abs(direction.y);
    float3 effPos = NnkEffectiveCloudsPosition(time);
    float2 planeXZ = originWS.xz + direction.xz * planeT + effPos.xz;
    float turbSample = NNK_SAMPLE_2D_REPEAT(_NnkOvercastTurbTex, planeXZ / 7124.0, 0.0).r;
    float overcastWeight = saturate((NnkEffectivePrimaryDensity(time) - 2.05) / 0.75) * saturate((_CloudBase - camAlt) / 300.0);
    return 1.0 + (turbSample - 0.5) * min(_NnkDetailExtra.y, 1.0) * 0.28 * overcastWeight;
}

// ============================================================================
// HPVolumeCloud (hp_phi_fwd) Macro Cloud-Crown Boundary Normal Confidence (C_top)
// Symmetric central finite-difference XZ gradient on V11 FormationVolume.R (and/or SC Map)
// ============================================================================
float NnkEvaluateBoundaryLight(float3 worldPos, float alt, bool hasScCloud, float3 sunDir, float time, float viewDist = 10000.0)
{
    float conf = saturate(_NnkPhiFwdParams.z)
        * (1.0 - smoothstep(12000.0, 24000.0, viewDist))
        * ((_VRChatMirrorMode > 0.5) ? 0.0 : 1.0);
    if (conf <= 0.001)
        return 1.0;

    int mainMode = NnkGetMainCloudMode();
    float3 effPos = NnkEffectiveCloudsPosition(time);

    float udsWrap = 1.0;
    if (mainMode != 1)
    {
        float normAlt = saturate((alt - _CloudBase) / max(_CloudThickness, 1.0));
        float2 shearXZ = NnkWindShearXZ(normAlt);
        float cloudsScale = max(_UdsShape.y * 0.01, 100.0);
        float sampleStep = clamp(cloudsScale * 0.012, 50.0, 180.0);
        float2 uv0 = (worldPos.xz - shearXZ + effPos.xz) / cloudsScale;
        float du = sampleStep / cloudsScale;
        float wCoord = NnkEffectiveEvolutionPhase(time);
        float mip = max(_UdsShape.w, 1.0);
        float hL = NNK_SAMPLE_3D_REPEAT(_UdsFormationTex, float3(uv0 - float2(du, 0.0), wCoord), mip).r;
        float hR = NNK_SAMPLE_3D_REPEAT(_UdsFormationTex, float3(uv0 + float2(du, 0.0), wCoord), mip).r;
        float hD = NNK_SAMPLE_3D_REPEAT(_UdsFormationTex, float3(uv0 - float2(0.0, du), wCoord), mip).r;
        float hU = NNK_SAMPLE_3D_REPEAT(_UdsFormationTex, float3(uv0 + float2(0.0, du), wCoord), mip).r;
        float heightScale = max(_CloudThickness, 400.0) * 1.35;
        float slopeX = (hR - hL) * (heightScale / (2.0 * sampleStep));
        float slopeZ = (hU - hD) * (heightScale / (2.0 * sampleStep));
        float3 topNormal = normalize(float3(-slopeX, 1.0, -slopeZ));
        udsWrap = saturate((dot(topNormal, sunDir) + 0.5) / 1.5);

        // Subtle near-field (< 6.8 km) 26m 3.2x crisp micro-crease normal along sunDir
        float nearLightW = 0.16 * (1.0 - smoothstep(1400.0, 6800.0, viewDist)) * (1.0 - _UdsMacro.z);
        if (nearLightW > 0.005)
        {
            float3 scale3D = float3(
                max(_UdsNoiseScaleCm.x * 0.01, 100.0),
                max(_UdsNoiseScaleCm.z * 0.01, 100.0),
                max(_UdsNoiseScaleCm.y * 0.01, 100.0));
            float3 pBase = float3(worldPos.x - shearXZ.x, worldPos.y, worldPos.z - shearXZ.y)
                         + float3(effPos.x, effPos.y - _CloudBase, effPos.z);
            float3 base3D = pBase / scale3D;
            float3 warpN = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3D, 0.0).rgb * _UdsErosion.z;
            float3 dSun = (sunDir * 26.0) / scale3D;
            float rFwd = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, (base3D + dSun) * 3.2 + warpN, 0.0).r;
            float rBwd = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, (base3D - dSun) * 3.2 + warpN, 0.0).r;
            float microWrap = saturate(0.52 + (rFwd - rBwd) * 2.40);
            udsWrap = lerp(udsWrap, saturate(udsWrap * 0.65 + microWrap * 0.55), nearLightW);
        }

        if (mainMode == 0 || !hasScCloud)
            return lerp(1.0, udsWrap, conf);
    }

    float normSc = saturate((alt - _CloudBase) / (NnkGetScDeckHeight() * 0.5));
    float2 shearSc = NnkWindShearXZ(normSc);
    float2 scUV0 = (worldPos.xz - shearSc + effPos.xz) / 50000.0;
    const float scStepM = 380.0;
    const float scDu = scStepM / 50000.0;
    float3 lw = max(_NnkScLayers.xyz, 0.0);
    lw /= max(lw.x + lw.y + lw.z, 1.0);
    float sL = dot(NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, scUV0 - float2(scDu, 0.0), 0.0).rgb, lw);
    float sR = dot(NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, scUV0 + float2(scDu, 0.0), 0.0).rgb, lw);
    float sD = dot(NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, scUV0 - float2(0.0, scDu), 0.0).rgb, lw);
    float sU = dot(NNK_SAMPLE_2D_REPEAT(_NnkSupercellCurlTex, scUV0 + float2(0.0, scDu), 0.0).rgb, lw);
    float scHeightScale = NnkGetScDeckHeight() * 0.45 * 2.2;
    float scSlopeX = (sR - sL) * (scHeightScale / (2.0 * scStepM));
    float scSlopeZ = (sU - sD) * (scHeightScale / (2.0 * scStepM));
    float3 scNormal = normalize(float3(-scSlopeX, 1.0, -scSlopeZ));
    float scWrap = saturate((dot(scNormal, sunDir) + 0.5) / 1.5);

    float finalWrap = (mainMode == 1) ? scWrap : lerp(udsWrap, scWrap, saturate(_NnkScParams.y * 0.55));
    return lerp(1.0, finalWrap, conf);
}

// [MARKED MODULE: SUPERCELL_ANVIL_CB — Optional Clean-Room Storm System]
// ============================================================================
// True 3D Supercell CB Tower & Anvil Directional Boundary Confidence (C_top_CB)
// Dual-scale directional probe (850m + 3200m) along sunDir on the 5-component CB envelope
// so sun-facing cauliflower domes glow while shadowed flanks & under-anvil necks stay sculpted.
// ============================================================================
float NnkEvaluateCbBoundaryLight(float3 worldPos, float cbBaseHere, float3 sunDir, float time)
{
    float conf = saturate(_NnkPhiFwdParams.z);
    if (conf <= 0.001)
        return 1.0;
    float3 pSunNear = worldPos + sunDir * 850.0;
    float3 pSunFar  = worldPos + sunDir * 3200.0;
    float cbNear = NnkSampleArtisticAnvilConservative(pSunNear, CSCloudAltitude(pSunNear), time).x;
    float cbFar  = NnkSampleArtisticAnvilConservative(pSunFar,  CSCloudAltitude(pSunFar),  time).x;
    float gradNear = cbBaseHere - cbNear;
    float gradFar  = cbBaseHere - cbFar;
    float dirWrap = saturate(gradNear * 2.10 + gradFar * 1.55 + 0.52 * (1.0 - cbFar));
    // Sculpt individual hanging Mammatus pouches in dramatic half-lit / half-shaded 3D sunset relief!
    float mammatusLight = saturate(_NnkSpecialtyClouds.x);
    if (mammatusLight > 0.005)
    {
        float cbHeight = max(_NnkCbGeo.z, 2000.0);
        float hM = (CSCloudAltitude(worldPos) - _CloudBase) / cbHeight;
        if (hM > 0.22 && hM < 0.64)
        {
            float3 effPos = NnkEffectiveCloudsPosition(time);
            float3 pM = (worldPos + float3(effPos.x * 0.25, effPos.y * 0.35 - _CloudBase, effPos.z * 0.25)) / float3(2350.0, 1750.0, 2350.0);
            float3 dSunM = (sunDir * 240.0) / float3(2350.0, 1750.0, 2350.0);
            float domeFwd = smoothstep(0.48, 0.84, NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, pM + dSunM, 1.0).g);
            float domeBwd = smoothstep(0.48, 0.84, NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, pM - dSunM, 1.0).g);
            float pouchShade = saturate(0.50 + (domeBwd - domeFwd) * 1.45);
            dirWrap = lerp(dirWrap, saturate(dirWrap * 0.45 + pouchShade * 0.72), mammatusLight * smoothstep(0.22, 0.34, hM) * (1.0 - smoothstep(0.52, 0.64, hM)));
        }
    }
    float elevFloor = saturate((sunDir.y + 0.30) / 1.30) * 0.38;
    float combined = saturate(max(elevFloor, dirWrap));
    return lerp(1.0, combined, conf);
}
// [/MARKED MODULE: SUPERCELL_ANVIL_CB]

// ============================================================================
// Lightweight Macro + Billow Light-March Extinction & Shadow/Shaft Entrypoints
// ============================================================================
float NnkSampleLightMarchSigma(float3 worldPos, float alt, float4 consDay, float4 consCB, float time, bool fineShadow = false, float viewDist = 10000.0)
{
    bool hasDay = consDay.x > 0.001;
    bool hasStorm = consCB.x > 0.001;
    if (!hasDay && !hasStorm)
        return 0.0;

    int mainMode = NnkGetMainCloudMode();
    float3 effPos = NnkEffectiveCloudsPosition(time);
    float extDay = 0.0;
    float extCB = 0.0;

    float hybUdsDim = consDay.x;
    float hybScRaw = 0.0;
    if (hasDay && mainMode == 2)
        NnkUnpackHybridConsDay(consDay, hybUdsDim, hybScRaw);

    if (hasDay && mainMode != 1 && hybUdsDim > 0.001)
    {
        float hLocal = consDay.y;
        float profileV = (_UdsFormation.w > 0.5) ? hLocal : (1.0 - hLocal);
        float3 profileRGB = NNK_SAMPLE_2D_CLAMP(_UdsProfileTex, float2(saturate(consDay.z / 3.0), profileV), 0.0).rgb;
        float3 scale3D = float3(
            max(_UdsNoiseScaleCm.x * 0.01, 100.0),
            max(_UdsNoiseScaleCm.z * 0.01, 100.0),
            max(_UdsNoiseScaleCm.y * 0.01, 100.0));
        float normAltDay = saturate((alt - _CloudBase) / max(_CloudThickness, 1.0));
        float2 shearXZ = NnkWindShearXZ(normAltDay);
        float3 shiftPos = float3(worldPos.x - shearXZ.x, worldPos.y, worldPos.z - shearXZ.y)
                        + float3(effPos.x, effPos.y - _CloudBase, effPos.z);
        float3 base3DPos = shiftPos / scale3D;
        float lightBaseMip = fineShadow ? 0.0 : clamp(0.5 + saturate((viewDist - 8000.0) / 24000.0) * 1.25, 0.5, 1.75);
        float3 mainRGB = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos, lightBaseMip).rgb;
        float erodeVal = lerp(lerp(mainRGB.r, mainRGB.g, 0.18), 0.5, _UdsMacro.z);
        float topCohL = NnkGetTopCohesion() * (1.0 - _UdsMacro.z);
        float crestCohL = topCohL * smoothstep(0.26, 0.52, hLocal);
        float outlierCleanL = crestCohL * (1.0 - smoothstep(0.04, 0.25, hybUdsDim));
        erodeVal = lerp(erodeVal, max(erodeVal, 0.58), outlierCleanL * 0.90);
        float neckBridgeL = crestCohL * smoothstep(0.18, 0.28, hybUdsDim) * (1.0 - smoothstep(0.28, 0.42, hybUdsDim));
        float coreSolidL = saturate(_NnkClusterStyle.z);
        float interiorProtectL = 1.0 - coreSolidL * 0.78 * smoothstep(0.18, 0.50, hybUdsDim);
        float shape = hybUdsDim - pow(max(erodeVal, 0.0), clamp(_UdsFloor.z, 1.0, 4.0))
                                * (_UdsErosion.x * max(profileRGB.b, _UdsFloor.w) * (1.0 - 0.20 * neckBridgeL) * interiorProtectL);
        if (fineShadow && shape > 0.0 && _UdsMacro.z < 0.999 && _UdsErosion.y > 0.001)
        {
            float3 warpL = mainRGB * _UdsErosion.z;
            float4 s0 = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos * 3.2  + warpL, 0.0);
            float4 s1 = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos * 5.76 + warpL, 0.0);
            float hfShadow = pow(NnkExpandCellR(s0.r), 1.90) * 0.72 + pow(NnkExpandCellG(s1.g), 1.90) * (0.72 * 0.54);
            if (viewDist < 6000.0)
            {
                float c64 = NnkExpandCellR(NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, base3DPos * 6.4 + warpL * 1.10, 0.0).r);
                hfShadow += pow(c64, 2.05) * 0.28 * (1.0 - smoothstep(2000.0, 6000.0, viewDist));
            }
            float outerBandL = 1.0 - smoothstep(0.46, 0.94, hybUdsDim) * 0.46;
            shape -= hfShadow * (_UdsErosion.y * 0.42) * outerBandL * (1.0 - _UdsMacro.z);
        }
        if (shape > 0.0)
        {
            float bottomRamp = smoothstep(0.0, max(_NnkPrecision.x, 0.02), hLocal);
            float gExp = lerp(2.45, 1.55, saturate(_NnkPrecision.y));
            float unitScale = (_UdsFormation.w > 0.5) ? 0.070 : 1.0;
            extDay = shape * (_UdsFormation.z * unitScale) * pow(max(profileRGB.g, 0.0), gExp) * bottomRamp;
            if (consDay.w < 0.0)
                extDay *= max(_NnkLayerParams.w, 0.05);
        }
    }

    float scBase = 0.0;
    float hParam = 0.0;
    float anvilMask = 0.0;
    float stormDom = 0.0;
    float scGain = 1.0;

    if (mainMode == 1)
    {
        float cbB = hasStorm ? consCB.x : 0.0;
        float mnB = hasDay ? consDay.x : 0.0;
        scBase = max(mnB, cbB);
        stormDom = hasStorm ? (hasDay ? saturate(cbB / max(mnB + cbB, 1e-4)) : 1.0) : 0.0;
        hParam = lerp(hasDay ? consDay.w : 0.0, consCB.y, stormDom);
        anvilMask = stormDom * consCB.z;
    }
    else
    {
        float hyb = saturate(_NnkScParams.y);
        float cbB = hasStorm ? consCB.x : 0.0;
        if (hasStorm && cbB >= hybScRaw * hyb)
        {
            scBase = cbB;
            hParam = consCB.y;
            anvilMask = consCB.z;
            stormDom = 1.0;
        }
        else if (mainMode == 2 && hybScRaw > 0.001)
        {
            scBase = hybScRaw;
            hParam = saturate((alt - _CloudBase) / NnkGetScDeckHeight());
            scGain = hyb;
        }
    }

    if (scBase > 0.001)
    {
        float scScale = max(_NnkScParams.z, 2000.0);
        float stormScale = lerp(scScale, scScale * 0.75, stormDom);
        float drift = lerp(1.0, 0.25, stormDom);
        float3 scPos = worldPos + float3(effPos.x * drift, effPos.y * 0.35 - _CloudBase, effPos.z * drift);
        float scMip = fineShadow ? 0.0 : clamp(0.75 + saturate((viewDist - 10000.0) / 28000.0) * 1.0, 0.75, 1.75);
        float4 scShape = NNK_SAMPLE_3D_REPEAT(_NnkScShapeTex, scPos / float3(stormScale, stormScale * 0.85, stormScale), scMip);
        float low = -(1.0 - dot(scShape.gba, float3(0.625, 0.25, 0.125)));
        float shapeRemap = saturate((-low) / max(1.0 - low, 0.0001));
        float4 params = NnkScHeightParams(hParam);
        float cbAnvilEff = anvilMask * saturate(_NnkCbGeo.y);
        float effParamR = lerp(max(params.x, 0.46), max(params.x, 0.28), smoothstep(0.18, 0.48, scBase));
        float trunkSculpt = lerp(1.0, 1.32, stormDom * (1.0 - cbAnvilEff));
        float body = NnkScRemap(scBase, saturate(shapeRemap * trunkSculpt) * lerp(1.0, effParamR, cbAnvilEff));
        if (fineShadow && body > 0.001)
        {
            float3 detPosL = scPos / float3(1500.0, 1150.0, 1500.0)
                           + (NNK_SAMPLE_2D_REPEAT(_NnkOvercastTurbTex, scPos.xz / 4000.0, 0.0).gba * 2.0 - 1.0) * (0.25 * params.z);
            float4 detL = NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, detPosL, 0.0);
            float crevL = lerp(NnkExpandCellG(detL.g), NnkExpandCellR(detL.r), 0.45);
            float scDetL = lerp((1.0 - crevL) * 0.62, pow(crevL, 1.48), saturate(hParam * 20.0));
            body = NnkScRemap(body, scDetL * lerp(0.24, 0.26, stormDom) * saturate(_UdsErosion.x / 1.20) * lerp(1.0, params.y, cbAnvilEff));
            if (body > 0.001 && viewDist < 9000.0)
            {
                float hfL = NnkExpandCellR(NNK_SAMPLE_3D_REPEAT(_UdsCellsTex, detPosL * 2.8 + (detL.rgb - 0.5) * 0.25, 0.0).r);
                body = NnkScRemap(body, pow(hfL, 2.0) * 0.10 * (1.0 - smoothstep(2500.0, 9000.0, viewDist)) * lerp(1.0, params.y, cbAnvilEff));
            }
        }
        else
        {
            float meanDet = 0.08 * saturate(_UdsErosion.x / 1.20) * lerp(1.0, params.y, cbAnvilEff);
            body = NnkScRemap(body, meanDet);
        }
        if (body > 0.0)
        {
            float alpha = saturate(params.w) * 2.0;
            float baseExt = lerp(lerp(0.0020, 0.055, saturate(alpha)), 0.095, saturate(alpha - 1.0));
            float anvilThin = lerp(1.0, 0.52, anvilMask * (1.0 - smoothstep(0.16, 0.56, scBase) * 0.42));
            float densityMul = lerp(1.55, max(_NnkCbLook.z, 0.0) * anvilThin, stormDom);
            float extSc = pow(body, 1.25) * baseExt * (_UdsFormation.z / 9.2) * densityMul * scGain;
            extCB = extSc * stormDom;
            extDay = max(extDay, extSc * (1.0 - stormDom));
        }
    }
    return max(extDay, extCB);
}

// ============================================================================
// Unified Density Entrypoints for Light Marches, Light Shafts, and Ground Shadows
// ============================================================================
float CSUdsNativeDensityAtView(float3 positionWS, float time, float3 observer, bool allowHF)
{
    float alt = CSCloudAltitude(positionWS);
    float4 consDay = NnkSampleConservativeDensity(positionWS, alt, time);
    float4 consCB = NnkSampleArtisticAnvilConservative(positionWS, alt, time);
    if (consDay.x <= 0.0001 && consCB.x <= 0.001)
        return 0.0;
    float rayDist = max(length(positionWS - observer), 1.0);
    float sigma = allowHF
        ? NnkSampleV11UnifiedExtinction(positionWS, alt, consDay, consCB, rayDist, true, time).x
        : NnkSampleLightMarchSigma(positionWS, alt, consDay, consCB, time);
    return clamp(sigma, 0.0, 65000.0) / max(_Extinction, 1e-8);
}

float CSUdsNativeDensityAtView(float3 positionWS, float time, float3 observer)
{
    return CSUdsNativeDensityAtView(positionWS, time, observer, false);
}

float CSUdsNativeDensity(float3 positionWS, float time)
{
    float alt = NnkSphericalAltitude(positionWS);
    float4 consDay = NnkSampleConservativeDensity(positionWS, alt, time);
    float4 consCB = NnkSampleArtisticAnvilConservative(positionWS, alt, time);
    float sigma = max(consDay.x * 0.065, consCB.x * 0.055) * (_UdsFormation.z / 9.2);
    return clamp(sigma, 0.0, 65000.0) / max(_Extinction, 1e-8);
}

#endif
