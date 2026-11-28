#ifndef CLOUDSKY_HIGH_CLOUDS_INCLUDED
#define CLOUDSKY_HIGH_CLOUDS_INCLUDED

#ifndef NNK_HAS_REPEAT_SAMPLER
#define NNK_HAS_REPEAT_SAMPLER 1
SamplerState nnk_Trilinear_Repeat_sampler;
#endif

#if defined(CLOUDSKY_UDS_DENSITY_INCLUDED)
#define CS_HC_SAMPLE_3D(tex, uvw, mip) NNK_SAMPLE_3D_REPEAT((tex), (uvw), (mip))
#else
#if defined(SHADER_API_D3D11)
Texture3D _UdsCellsTex;
Texture3D _NnkScShapeTex;
#define CS_HC_SAMPLE_3D(tex, uvw, mip) (tex).SampleLevel(nnk_Trilinear_Repeat_sampler, (uvw), (mip))
#else
sampler3D _UdsCellsTex;
sampler3D _NnkScShapeTex;
#define CS_HC_SAMPLE_3D(tex, uvw, mip) tex3Dlod((tex), float4((uvw), (mip)))
#endif
#endif

Texture2D _HighCloudTex;
float4 _HighCloudTex_TexelSize;
float _HighCloudTexValid;
float _HighCloud3DTexValid;
float _HighCloudThickness;
float _HighCloudFibers;
float _HighCloudCurl;
float _HighCloudWindShear;
float _HighCloudLayers;
float _HighCloudFiberElongation;
float _HighCloudSoftness;
float _HighCloudLayerScatter;
float _HighCloudIndependentWind;
float _HighCloudWindDirection;
float _HighCloudWindSpeed;
float4 _HighCloudTint;
float _HighCloudLightResponse;
float _HighCloudHorizonFade;
float4 _HighCloudAcParams;
float _HighCloudAcShadow;
float4 _ContrailParams; // x: Intensity (0..2), y: Count (1..4), z: SpreadAge (0..1), w: HeadingDeg (0..360)
UNITY_DECLARE_TEX2D(_ReferenceBackgroundTex);
float4 _ReferenceBackgroundTex_TexelSize;
float4 _ReferenceBackgroundLayers;
float _ReferenceBackgroundEnabled;
float _ReferenceBackgroundContrast;
float _ReferenceBackgroundRotation;
float3 _ReferenceBackgroundScale;
float3 _ReferenceBackgroundLayerRotation;
float3 _ReferenceBackgroundCoverage;
float3 _ReferenceBackgroundAngularSpeed;
float4 _ReferenceBackgroundOptics;

float3 CSBackgroundDirection(float3 direction, float scale, float heading)
{
    float sine, cosine;
    sincos(heading * CS_CLOUD_PI / 180.0, sine, cosine);
    float3 rotated = float3(direction.x * cosine - direction.z * sine, direction.y,
        direction.x * sine + direction.z * cosine);
    // Stereographic zoom keeps a full panorama continuous at its longitude seam.
    float upper = 1.0 + rotated.y;
    float lower = scale * scale * (1.0 - rotated.y);
    return float3(2.0 * scale * rotated.x, upper - lower, 2.0 * scale * rotated.z)
        / max(upper + lower, 1e-5);
}

float CSBackgroundChannel(float3 direction, int channel, float footprint)
{
    float scale = max(_ReferenceBackgroundScale[channel], .25);
    float heading = _ReferenceBackgroundLayerRotation[channel]
        + _ReferenceBackgroundAngularSpeed[channel] * CSCloudTime();
    float3 sampleDirection = CSBackgroundDirection(direction, scale, heading);
    float2 uv = float2(atan2(sampleDirection.x, -sampleDirection.z) / (2.0 * CS_CLOUD_PI)
        + 0.5 + _ReferenceBackgroundRotation / 360.0,
        acos(clamp(sampleDirection.y, -1.0, 1.0)) / CS_CLOUD_PI);
    float lod = max(log2(max(footprint * max(scale, rcp(scale))
        * _ReferenceBackgroundTex_TexelSize.z / CS_CLOUD_PI, 1.0)), 0.0);
    float source = UNITY_SAMPLE_TEX2D_LOD(_ReferenceBackgroundTex, uv, lod)[channel];
    float coverage = saturate(_ReferenceBackgroundCoverage[channel]);
    if (coverage <= 0.0) return 0.0;
    float value = saturate((source - (1.0 - coverage)) / max(coverage, 1e-5));
    return lerp(value, value * value * (3.0 - 2.0 * value), saturate(_ReferenceBackgroundOptics.x));
}

float CSHighCloudBase()
{
    float altitude = max(_HighCloudAltitude, 1.0);
    // The two separately integrated layers must not intersect.
#if defined(_CLOUDSKY_CLOUD_BODY)
    return max(altitude, _CloudBodyTopAltitude + 100.0);
#elif defined(_CLOUDSKY_ANVIL)
    float anvilTop = _AnvilVolumeMin.y + _AnvilVolumeSize.y;
    float lowTop = CSAnvilUsesUds() ? max(anvilTop, _CloudBase + _CloudThickness) : anvilTop;
    return max(altitude, lowTop + 100.0);
#elif defined(_CLOUDSKY_UDS_NATIVE)
    return NnkHasAnyActiveClouds()
        ? max(altitude, NnkGetTotalShellTopAltitude() + 100.0) : altitude;
#else
#if defined(CLOUDSKY_AUTHORED_CLOUD_SELECTION) && !defined(_CLOUDSKY_REFERENCE_CLOUDS)
    if (_CloudShapeMask == 0.0)
        return altitude;
#endif
    bool hasLowClouds = _Coverage > 0.00001;
    float lowTop = _CloudBase + max(_CloudThickness, 1.0);
#if defined(_CLOUDSKY_MIXED_CLOUDS)
    if (((int)_CloudShapeMask & 128) != 0 && NnkHasAnyActiveClouds())
    {
        hasLowClouds = true;
        lowTop = max(lowTop, NnkGetTotalShellTopAltitude());
    }
#endif
    return hasLowClouds ? max(altitude, lowTop + 100.0) : altitude;
#endif
}

// Pure-float sine-free hash & derivative value noise (zero uint bit-ops so D3D11 fxc compiles in seconds!)
float CSFastHash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float CSHighCloudRandom(float2 cell, float2 period)
{
    float2 wrapped = cell - floor(cell / period) * period;
    return CSFastHash21(wrapped);
}

// The derivative accompanies the value, so the coarse field can bend fine fibers coherently.
float3 CSHighCloudNoise(float2 position, float2 period)
{
    float2 cell = floor(position);
    float2 f = position - cell;
    float2 u = f * f * (3.0 - 2.0 * f);
    float2 derivative = 6.0 * f * (1.0 - f);
    float a = CSHighCloudRandom(cell, period);
    float b = CSHighCloudRandom(cell + float2(1.0, 0.0), period);
    float c = CSHighCloudRandom(cell + float2(0.0, 1.0), period);
    float d = CSHighCloudRandom(cell + 1.0, period);
    float crossTerm = a - b - c + d;
    return float3(a + (b - a) * u.x + (c - a) * u.y + crossTerm * u.x * u.y,
                  derivative.x * (b - a + crossTerm * u.y),
                  derivative.y * (c - a + crossTerm * u.x));
}

float CSHighCloudFilteredNoise(float2 position, float2 period, float2 footprint)
{
    float unresolved = smoothstep(0.35, 1.0, max(footprint.x, footprint.y));
    return lerp(CSHighCloudNoise(position, period).x, 0.5, unresolved);
}

float2 CSHighCloudRotate(float2 value, float2 rotation)
{
    return float2(value.x * rotation.x - value.y * rotation.y,
                  value.x * rotation.y + value.y * rotation.x);
}

float4 CSHighCloudSampleAtlas(float2 uv, float2 footprint)
{
    float texelFootprint = max(footprint.x * max(_HighCloudTex_TexelSize.z, 1.0),
                               footprint.y * max(_HighCloudTex_TexelSize.w, 1.0));
    float mip = max(log2(max(texelFootprint, 1.0)), 0.0);
    return _HighCloudTex.SampleLevel(nnk_Trilinear_Repeat_sampler, uv, mip);
}

float CSHighCloudIcePhase(float cosTheta)
{
    return 0.18 * CSCloudPhase(cosTheta, 0.86)
         + 0.60 * CSCloudPhase(cosTheta, 0.48)
         + 0.22 * CSCloudPhase(cosTheta, -0.18);
}

float CSHighCloudFiberField(float2 uv, float2 footprint)
{
    // In 4-channel atlas mode (hcR), x is cross-wind fine silk strands, y is along-wind long plumes
    float alongStretch = _HighCloudTexValid > 1.5
        ? lerp(1.0, 0.55, saturate(_HighCloudFiberElongation))
        : lerp(1.0, 4.0, saturate(_HighCloudFiberElongation));
    float2 fiberUV = _HighCloudTexValid > 1.5
        ? uv * float2(1.25, alongStretch)
        : uv * float2(1.0, alongStretch);
    float2 fiberFootprint = _HighCloudTexValid > 1.5
        ? footprint * float2(1.25, alongStretch)
        : footprint * float2(1.0, alongStretch);
    float field = 0.5;
    if (_HighCloudTexValid > 1.5)
    {
        float fMain = CSHighCloudSampleAtlas(fiberUV, fiberFootprint).r;
        float fFine = CSHighCloudSampleAtlas(fiberUV * float2(2.35, 1.45) + float2(0.37, 0.19),
            fiberFootprint * float2(2.35, 1.45)).r;
        field = fMain * 0.66 + fFine * 0.34;
    }
    else if (_HighCloudTexValid > 0.5)
    {
        field = CSHighCloudSampleAtlas(fiberUV, fiberFootprint).r;
    }
    else
    {
        // Fixed-scale fallback, not the shared weather map stretched into streaks.
        float3 bend = CSHighCloudNoise(fiberUV * 3.0 + float2(0.37, 1.71), 3.0);
        float2 q = fiberUV + float2(bend.z, -bend.y) * 0.055;
        float coarse = CSHighCloudFilteredNoise(q * float2(3.0, 13.0)
            + float2(1.37, 2.71), float2(3.0, 13.0), fiberFootprint * float2(3.0, 13.0));
        float fibers = CSHighCloudFilteredNoise(q * float2(7.0, 59.0)
            + float2(2.13, 5.19), float2(7.0, 59.0), fiberFootprint * float2(7.0, 59.0));
        float fine = CSHighCloudFilteredNoise(q * float2(13.0, 127.0)
            + float2(7.31, 11.73), float2(13.0, 127.0), fiberFootprint * float2(13.0, 127.0));
        field = coarse * 0.48 + fibers * 0.38 + fine * 0.14;
    }
    return saturate(field);
}

float CSHighCloud3DMip(float2 footprintWS, float periodMeters, float texResolution)
{
    float texelFootprint = max(footprintWS.x, footprintWS.y) * (texResolution / max(periodMeters, 1.0));
    return clamp(log2(max(texelFootprint, 1.0)), 0.0, 6.0);
}

// Bounded-Jacobian Anti-Tiling Synoptic Flow Warp (ZERO lever-arm x*theta(x) or x/scale(x) distortion at horizon!):
// Smoothly meanders cloud streams over 85km & 53km Rossby waves with |grad(warp)| <= 0.14 everywhere!
void CSHighCloudIndirection(float2 worldXZ, out float yawOffset, out float scaleMul, out float2 uvScramble)
{
    float2 p1 = worldXZ / 14500.0;
    float2 p2 = float2(worldXZ.x * 0.7986 - worldXZ.y * 0.6018,
                       worldXZ.x * 0.6018 + worldXZ.y * 0.7986) / 9200.0;
    float2 wave1 = float2(sin(p1.y + 0.7), cos(p1.x - 1.1));
    float2 wave2 = float2(cos(p2.y - 1.9), -sin(p2.x + 2.3));
    yawOffset = (wave1.x * 0.65 + wave2.x * 0.35) * 0.28;
    scaleMul = 1.0;
    uvScramble = wave1 * 0.14 + wave2 * 0.06;
}

float CSHighCloudDensity3D(float3 positionWS, float time, float height,
                           float2 rotation, float2 footprintWS, float shape, bool detailed)
{
    float scale = max(_HighCloudScale, 1000.0);
    float windAngle = _HighCloudWindDirection * CS_CLOUD_PI / 180.0;
    float2 independentWind = float2(cos(windAngle), sin(windAngle));
    float windBlend = saturate(_HighCloudIndependentWind);
    float2 sharedDrift = CSCloudWind(time) * 1.5;
    float2 independentDrift = independentWind * max(_HighCloudWindSpeed, 0.0) * time;
    float2 baseHorizontal = positionWS.xz + _CloudSeedOffset.xz
        + lerp(sharedDrift, independentDrift, windBlend);
    float2 sharedWind = _Wind.xy / max(length(_Wind.xy), 0.001);
    float2 wind = normalize(lerp(sharedWind, independentWind, windBlend));
    float2 globalAlong = CSHighCloudRotate(wind, rotation);
    float2 globalCross = float2(-globalAlong.y, globalAlong.x);

    float thickness = max(_HighCloudThickness, 1.0);
    float shearStrength = saturate(_HighCloudWindShear);
    float scatterPhase = saturate(_HighCloudLayerScatter) * 0.37;
    float coverage = saturate(_HighCloudCoverage);
    float detail = saturate(_HighCloudDetail);
    float softness = saturate(_HighCloudSoftness);
    bool hasAtlas4 = _HighCloudTexValid > 1.5;
    bool has3D = _HighCloud3DTexValid > 0.5;
    float density = 0.0;

    float regYaw, regScaleMul;
    float2 regScramble;
    CSHighCloudIndirection(baseHorizontal, regYaw, regScaleMul, regScramble);

    if (shape < 4.5)
    {
        // 1. Natural Asymmetric Cirrus uncinus & intortus:
        // Ekman vertical wind-shear hook ONLY along vertical height (ZERO world-lever-arm x*regYaw Jacobian horizon ripples!)
        float fall = 1.0 - height;
        float ekmanTurn = fall * shearStrength * 0.52;
        float sE, cE;
        sincos(ekmanTurn, sE, cE);
        float2 localAlong = float2(globalAlong.x * cE - globalAlong.y * sE,
                                   globalAlong.x * sE + globalAlong.y * cE);
        float2 localCross = float2(-localAlong.y, localAlong.x);

        float2 fallstreakOffset = -localAlong * (fall * fall * thickness * (0.38 + shearStrength * 0.92))
                                + localCross * (fall * fall * thickness * shearStrength * 0.36);
        float2 horizontal = baseHorizontal + fallstreakOffset;
        float2 flowPos = float2(dot(horizontal, globalCross), dot(horizontal, globalAlong));
        float2 footprint = footprintWS / scale;
        float2 uv = flowPos / scale + regScramble;

        // Dual incommensurable macro synoptic tongues (eliminates horizon zebra bands!)
        float2 uvMacro2 = CSHighCloudRotate(baseHorizontal / (scale * 1.73), float2(0.819, 0.574)) + float2(0.41, 0.19);
        float macro1 = hasAtlas4
            ? CSHighCloudSampleAtlas(uv * 0.68 + float2(0.13, 0.29), footprint * 0.68).a
            : CSHighCloudFilteredNoise(uv * float2(1.3, 1.7) + float2(0.31, 0.67), 4096.0, footprint * float2(1.3, 1.7));
        float macro2 = hasAtlas4
            ? CSHighCloudSampleAtlas(uvMacro2 * 0.55, footprint * 0.55).a
            : macro1;
        float layout = macro1 * 0.62 + macro2 * 0.38;

        // Gentle synoptic macro curl ONLY (mip 4.0 .a — eliminates high-frequency ramen-noodle S-squiggles!)
        float2 curlSample = hasAtlas4
            ? (_HighCloudTex.SampleLevel(nnk_Trilinear_Repeat_sampler, uv * 0.26 + float2(0.37, 0.71), 4.0).aa - 0.5)
            : float2(0.0, 0.0);
        float2 curlShift = float2(curlSample.x * 0.055, -curlSample.y * 0.030) * saturate(_HighCloudCurl);
        float2 curledUV = uv + curlShift;

        // Multi-scale uncinus plumes + intersecting second stream rotated 22 deg (Cirrus intortus natural cross-weave)
        float fibersPrimary = CSHighCloudFiberField(curledUV, footprint * 1.15);
        float2 uvWeave = CSHighCloudRotate(curledUV * 1.52 + float2(0.29, 0.63), float2(0.9272, 0.3746));
        float fibersWeave = hasAtlas4 ? CSHighCloudSampleAtlas(uvWeave, footprint * 1.52).r : fibersPrimary;
        float fibers2D = max(fibersPrimary, fibersWeave * lerp(0.32, 0.66, saturate(_HighCloudCurl)));

        float tuft3D = 0.55;
        float hair3D = 0.62;
        if (has3D)
        {
            float2 silkPos = flowPos + curlShift * (scale * 0.42);
            float stretch = lerp(4.5, 11.0, saturate(_HighCloudFiberElongation));
            float3 uvwMed = float3(silkPos.x / 720.0, positionWS.y / 420.0 + scatterPhase,
                                   silkPos.y / (720.0 * stretch * 0.65));
            float4 scMed = CS_HC_SAMPLE_3D(_NnkScShapeTex, uvwMed, CSHighCloud3DMip(footprintWS, 720.0, 128.0));
            tuft3D = saturate(scMed.r * 0.54 + scMed.g * 0.46);
            if (detailed)
            {
                float3 uvwFine = float3((silkPos.x + (scMed.b - 0.5) * 42.0) / 185.0,
                    positionWS.y / 240.0 + 0.19, silkPos.y / (185.0 * stretch));
                float4 cellsFine = CS_HC_SAMPLE_3D(_UdsCellsTex, uvwFine, max(CSHighCloud3DMip(footprintWS, 185.0, 256.0), 0.35));
                hair3D = saturate((1.0 - cellsFine.r) * 0.56 + cellsFine.a * 0.44);
            }
        }

        float headZone = smoothstep(0.56, 0.90, height);
        float threshold = lerp(0.84, 0.12, coverage);
        float edgeWidth = lerp(0.18, 0.34, softness);
        float envelope = smoothstep(threshold - edgeWidth, threshold + edgeWidth, layout);

        float strandComb = fibers2D * lerp(0.58, 1.26, tuft3D);
        strandComb = lerp(strandComb * lerp(0.56, 1.28, hair3D),
            fibers2D * 0.64 + tuft3D * 0.38, headZone * 0.50);

        float filLo = lerp(0.20, 0.38, detail) * (1.0 - softness * 0.32);
        float filHi = lerp(0.78, 0.92, softness);
        float gossamerVeil = smoothstep(0.12, 0.88, strandComb) * 0.70;
        float crispFilament = smoothstep(filLo, filHi, strandComb);
        float localShape = lerp(gossamerVeil, crispFilament, saturate(_HighCloudFibers) * 0.85);

        float bottomFade = smoothstep(0.0, lerp(0.18, 0.32, softness), height);
        float topFade = 1.0 - smoothstep(lerp(0.86, 0.72, softness), 1.0, height);
        float virgaTaper = lerp(0.52, 1.0, smoothstep(0.04, 0.72, height));
        density = saturate(envelope * localShape * bottomFade * topFade * virgaTaper * 1.28);
    }
    else if (shape < 5.5)
    {
        // 2. Silky Quilted Cotton-Raft Altocumulus stratiformis perlucidus / undulatus:
        // Coherent sweeping cloud rafts + irregular narrow sky-rifts + dedicated density/cohesion/billow/elongation controls!
        bool hasAcParams = _HighCloudAcParams.x > 0.001;
        float acDensMul = hasAcParams ? clamp(_HighCloudAcParams.x, 0.1, 4.0) : 1.0;
        float acCohesion = hasAcParams ? saturate(_HighCloudAcParams.y) : 0.50;
        float acContrast = hasAcParams ? clamp(_HighCloudAcParams.z, 0.0, 2.0) : 1.0;
        float acElong = hasAcParams ? clamp(_HighCloudAcParams.w, 0.4, 3.0) : 1.0;

        float2 horizontal = baseHorizontal + globalAlong * ((height - 0.45) * thickness * (0.14 + shearStrength * 0.42));
        float2 flowPos = float2(dot(horizontal, globalCross), dot(horizontal, globalAlong));
        float2 flowScaled = float2(flowPos.x, flowPos.y / acElong);
        float2 footprint = float2(footprintWS.x, footprintWS.y / acElong) / scale;
        float2 uv = flowScaled / scale + regScramble * 0.45;

        float street2D = 0.52;
        if (hasAtlas4)
        {
            float acPrimary = CSHighCloudSampleAtlas(uv * 0.92 + float2(0.12, 0.34), footprint * 0.92).g;
            float2 uvSec = CSHighCloudRotate(uv * 1.43 + float2(0.51, 0.23), float2(0.8910, 0.4540));
            float acSec = CSHighCloudSampleAtlas(uvSec, footprint * 1.43).g;
            float streetDefault = max(acPrimary, acSec * 0.82) * 0.74 + (acPrimary * 0.62 + acSec * 0.38) * 0.26;
            float streetFloccus = saturate(acPrimary * (0.48 + 0.88 * acSec)) * 0.92;
            float streetBlanket = max(acPrimary, acSec * 0.95) * 0.88 + (acPrimary * 0.55 + acSec * 0.45) * 0.12;
            float tSep = saturate((0.50 - acCohesion) * 2.0);
            float tFuse = saturate((acCohesion - 0.50) * 2.0);
            street2D = lerp(lerp(streetDefault, streetFloccus, tSep), streetBlanket, tFuse);
        }
        else
        {
            float3 cellUV = float3(uv.x * 2.1, 0.27 + height * 0.28, uv.y * 1.6);
            float sampleMip = max(log2(max(max(footprint.x, footprint.y)
                * 2.1 * max(_ShapeResolution, 1.0), 1.0)), 0.0);
            float4 cells = tex3Dlod(_ShapeTex, float4(cellUV, sampleMip));
            street2D = cells.r * 0.76 + cells.g * 0.24;
        }

        float billow3D = 0.62;
        float fluff3D = 0.62;
        if (has3D)
        {
            float3 pos3D = float3(flowPos.x, positionWS.y, flowPos.y / acElong);
            // Broad 1.4km x 1.8km 3D Perlin-Worley pillow undulation (natural 1:1.28 aspect — zero corrugated stretch!)
            float3 uvwBillow = float3(pos3D.x / 1420.0, pos3D.y / 480.0 + scatterPhase, pos3D.z / 1820.0);
            float4 scBillow = CS_HC_SAMPLE_3D(_NnkScShapeTex, uvwBillow, CSHighCloud3DMip(footprintWS, 1420.0, 128.0));
            billow3D = saturate(scBillow.r * 0.74 + scBillow.a * 0.26);
            if (detailed)
            {
                // Crisp 1:1.2 3D multi-octave cotton-fluff wisps (_NnkScShapeTex.r/.a at 380m — zero directional zebra stripes!)
                float3 warp3D = (scBillow.rgb - 0.5) * 42.0;
                float3 uvwFluff = float3((pos3D.x + warp3D.x) / 380.0,
                                         (pos3D.y + warp3D.y * 0.5) / 320.0 + 0.23,
                                         (pos3D.z + warp3D.z) / 460.0);
                float4 scFluff = CS_HC_SAMPLE_3D(_NnkScShapeTex, uvwFluff, CSHighCloud3DMip(footprintWS, 380.0, 128.0));
                fluff3D = saturate(scFluff.r * 0.58 + scFluff.a * 0.42);
            }
        }

        float billowMod = lerp(1.0, lerp(0.82, 1.16, billow3D), acContrast);
        float cohesionBias = (acCohesion - 0.50) * 0.22;
        float basePotential = street2D * billowMod + cohesionBias;
        float threshold = lerp(0.74, 0.10, coverage);
        float rawExcess = (basePotential - threshold) / max(1.0 - threshold, 0.20);
        float sheetCore = saturate(rawExcess * 1.45);
        float domeTop = lerp(0.55, 0.98, smoothstep(0.0, 0.72, sheetCore));
        float hNorm = height / max(domeTop, 0.30);
        if (hNorm < 1.0 && rawExcess > -0.10)
        {
            float capTaper = saturate(sin(saturate(hNorm) * 2.52 + 0.38));
            float baseFloor = smoothstep(0.0, lerp(0.15, 0.28, softness), height)
                            * (1.0 - smoothstep(0.72, 1.0, hNorm));
            float potential3D = rawExcess * lerp(0.84, 1.05, capTaper);
            float borderZone = 1.0 - smoothstep(0.04, 0.46, potential3D);
            float fluffCarve = (1.0 - fluff3D) * detail * acContrast * lerp(0.28, 0.14, softness) * lerp(0.35, 1.0, borderZone);
            float sculpted = potential3D - fluffCarve;
            float edgeSoft = lerp(0.10, 0.26, softness);
            float cottonRelief = lerp(1.0, lerp(0.80, 1.18, fluff3D), acContrast);
            density = smoothstep(0.0, edgeSoft, sculpted) * baseFloor * cottonRelief * lerp(0.65, 1.48, sheetCore) * acDensMul;
        }
    }
    else
    {
        // 3. Two-Tier 3D Altostratus duplicatus & pannus:
        // Upper bifurcating Alligator-Curl rollers + lower fast-drifting ragged pannus scud wisps in dark silhouette!
        float2 horizontal = baseHorizontal + globalAlong * ((height - 0.55) * thickness * (0.28 + shearStrength * 0.90));
        float2 flowPos = float2(dot(horizontal, globalCross), dot(horizontal, globalAlong));
        float2 footprint = footprintWS / scale;
        float2 uv = flowPos / scale + regScramble * 0.65;

        float sheetField;
        float fineSheen;
        if (hasAtlas4)
        {
            float2 uv2 = CSHighCloudRotate(uv * 1.93 + float2(0.73, 0.13), float2(0.8746, 0.4848));
            float bMain = CSHighCloudSampleAtlas(uv * 1.04 + float2(0.31, 0.67), footprint * 1.04).b;
            float bSec  = CSHighCloudSampleAtlas(uv2, footprint * 1.93).b;
            sheetField = bMain * 0.66 + bSec * 0.34;
            fineSheen = bSec;
        }
        else
        {
            fineSheen = CSHighCloudFilteredNoise(uv * float2(4.3, 4.9) + float2(5.13, 2.37), 4096.0, footprint * float2(4.3, 4.9));
            sheetField = fineSheen;
        }

        float wave3D = 0.55;
        float virga3D = fineSheen;
        float pannus3D = 0.0;
        if (has3D)
        {
            float3 uvwWave = float3(flowPos.x / 1750.0, positionWS.y / 720.0 + scatterPhase, flowPos.y / 3200.0);
            float4 scWave = CS_HC_SAMPLE_3D(_NnkScShapeTex, uvwWave, CSHighCloud3DMip(footprintWS, 1750.0, 128.0));
            wave3D = saturate(scWave.r * 0.52 + scWave.g * 0.48);
            if (detailed)
            {
                float3 uvwVirga = float3(flowPos.x / 440.0 + 0.23, positionWS.y / 300.0 + 0.11, flowPos.y / 2100.0 + 0.47);
                float4 cellsVirga = CS_HC_SAMPLE_3D(_UdsCellsTex, uvwVirga, CSHighCloud3DMip(footprintWS, 440.0, 256.0));
                virga3D = saturate((1.0 - cellsVirga.r) * 0.54 + cellsVirga.a * 0.46);
            }
            if (height < 0.30)
            {
                float2 scudPos = flowPos + globalAlong * (time * 6.0);
                float3 uvwScud = float3(scudPos.x / 920.0 + 0.41, positionWS.y / 260.0, scudPos.y / 1180.0 + 0.19);
                float4 scScud = CS_HC_SAMPLE_3D(_NnkScShapeTex, uvwScud, CSHighCloud3DMip(footprintWS, 920.0, 128.0));
                float scudEnv = smoothstep(0.02, 0.12, height) * (1.0 - smoothstep(0.16, 0.30, height));
                pannus3D = smoothstep(0.62, 0.88, scScud.g * 0.65 + virga3D * 0.35) * scudEnv * detail * 0.95;
            }
        }

        float sheet3D = sheetField * 0.60 + wave3D * 0.26 + virga3D * 0.14;
        float threshold = lerp(0.86, -0.22, coverage);
        float sheetWidth = lerp(0.22, 0.38, softness);
        float sheet = smoothstep(threshold - sheetWidth, threshold + sheetWidth, sheet3D);
        float undulatusMod = lerp(0.14, 1.52,
            smoothstep(0.16, 0.84, sheet3D + (virga3D - 0.5) * detail * 0.38));
        float mainDeckVert = smoothstep(0.20, lerp(0.34, 0.46, softness), height)
                           * (1.0 - smoothstep(lerp(0.80, 0.64, softness), 1.0, height));
        density = clamp(sheet * (mainDeckVert * undulatusMod + pannus3D), 0.0, 1.9);
    }
    return clamp(density, 0.0, 4.5);
}

float CSHighCloudDensity(float3 positionWS, float time, float height,
                         float2 rotation, float2 footprintWS, float shape)
{
    return CSHighCloudDensity3D(positionWS, time, height, rotation, footprintWS, shape, true);
}

float CSHighCloudEvaluateMaskDensity(float3 positionWS, float time, float height,
                                     float2 rotation, float2 footprint, float shapeMask, bool detailed)
{
#if defined(CLOUDSKY_AUTHORED_CLOUD_SELECTION)
    float density = 0.0;
    int mask = shapeMask < 0.0 ? 1 : ((int)shapeMask & 7);
    [loop] for (int indexInMask = 0; mask != 0 && indexInMask < 3; ++indexInMask)
    {
        [branch] if ((mask & 1) != 0)
        {
            float shape = shapeMask < 0.0 ? _HighCloudShape : indexInMask + 4.0;
            density = max(density, CSHighCloudDensity3D(positionWS, time, height, rotation, footprint, shape, detailed));
        }
        mask >>= 1;
    }
    return density;
#else
    return CSHighCloudDensity3D(positionWS, time, height, rotation, footprint, _HighCloudShape, detailed);
#endif
}

float CSHighCloudEvaluateMaskDensity(float3 positionWS, float time, float height,
                                     float2 rotation, float2 footprint, float shapeMask)
{
    return CSHighCloudEvaluateMaskDensity(positionWS, time, height, rotation, footprint, shapeMask, true);
}

// Fast loop-free volumetric shadow density for sD1/sD2 cone taps (aligned with regScramble + 3D Altocumulus pebble relief!):
float CSHighCloudShadowDensity(float3 positionWS, float time, float height, float2 rotation, float shapeMask)
{
    if (height <= 0.0 || height >= 1.0)
        return 0.0;
    float scale = max(_HighCloudScale, 1000.0);
    float windAngle = _HighCloudWindDirection * CS_CLOUD_PI / 180.0;
    float2 independentWind = float2(cos(windAngle), sin(windAngle));
    float windBlend = saturate(_HighCloudIndependentWind);
    float2 baseHorizontal = positionWS.xz + _CloudSeedOffset.xz
        + lerp(CSCloudWind(time) * 1.5, independentWind * max(_HighCloudWindSpeed, 0.0) * time, windBlend);
    float2 sharedWind = _Wind.xy / max(length(_Wind.xy), 0.001);
    float2 globalAlong = CSHighCloudRotate(normalize(lerp(sharedWind, independentWind, windBlend)), rotation);
    float2 globalCross = float2(-globalAlong.y, globalAlong.x);
    float regYaw, regScaleMul;
    float2 regScramble;
    CSHighCloudIndirection(baseHorizontal, regYaw, regScaleMul, regScramble);

    float thickness = max(_HighCloudThickness, 1.0);
    float shearStrength = saturate(_HighCloudWindShear);
    float coverage = saturate(_HighCloudCoverage);
    int mask = shapeMask < 0.0 ? (1 << (int)clamp(floor(_HighCloudShape + 0.5) - 4, 0, 2)) : ((int)shapeMask & 7);
    float d = 0.0;

    if ((mask & 1) != 0)
    {
        float2 flowPos = float2(dot(baseHorizontal, globalCross), dot(baseHorizontal, globalAlong));
        float4 atlas = (_HighCloudTexValid > 0.5)
            ? _HighCloudTex.SampleLevel(nnk_Trilinear_Repeat_sampler, flowPos / scale + regScramble, 1.5)
            : float4(0.5, 0.5, 0.5, 0.5);
        float vert = smoothstep(0.0, 0.22, height) * (1.0 - smoothstep(0.76, 1.0, height));
        d = max(d, smoothstep(lerp(0.80, 0.16, coverage), 0.92, atlas.a * 0.55 + atlas.r * 0.45) * 0.65 * vert);
    }
    if ((mask & 2) != 0)
    {
        // Exact 3D connected cotton-sheet self-shadow alignment (clean pearl-silver 3D pillow shading!)
        bool hasAcParams = _HighCloudAcParams.x > 0.001;
        float acDensMul = hasAcParams ? clamp(_HighCloudAcParams.x, 0.1, 4.0) : 1.0;
        float acCohesion = hasAcParams ? saturate(_HighCloudAcParams.y) : 0.50;
        float acContrast = hasAcParams ? clamp(_HighCloudAcParams.z, 0.0, 2.0) : 1.0;
        float acElong = hasAcParams ? clamp(_HighCloudAcParams.w, 0.4, 3.0) : 1.0;

        float2 horizontal = baseHorizontal + globalAlong * ((height - 0.45) * thickness * (0.14 + shearStrength * 0.42));
        float2 flowPos = float2(dot(horizontal, globalCross), dot(horizontal, globalAlong));
        float2 uv = float2(flowPos.x, flowPos.y / acElong) / scale + regScramble * 0.45;
        float street2D = 0.52;
        if (_HighCloudTexValid > 1.5)
        {
            float acPrimary = _HighCloudTex.SampleLevel(nnk_Trilinear_Repeat_sampler, uv * 0.92 + float2(0.12, 0.34), 0.75).g;
            float2 uvSec = CSHighCloudRotate(uv * 1.43 + float2(0.51, 0.23), float2(0.8910, 0.4540));
            float acSec = _HighCloudTex.SampleLevel(nnk_Trilinear_Repeat_sampler, uvSec, 1.0).g;
            float streetDefault = max(acPrimary, acSec * 0.82) * 0.74 + (acPrimary * 0.62 + acSec * 0.38) * 0.26;
            float streetFloccus = saturate(acPrimary * (0.48 + 0.88 * acSec)) * 0.92;
            float streetBlanket = max(acPrimary, acSec * 0.95) * 0.88 + (acPrimary * 0.55 + acSec * 0.45) * 0.12;
            float tSep = saturate((0.50 - acCohesion) * 2.0);
            float tFuse = saturate((acCohesion - 0.50) * 2.0);
            street2D = lerp(lerp(streetDefault, streetFloccus, tSep), streetBlanket, tFuse);
        }
        float billow3D = 0.62;
        if (_HighCloud3DTexValid > 0.5)
        {
            float scatterPhase = saturate(_HighCloudLayerScatter) * 0.37;
            float3 pos3D = float3(flowPos.x, positionWS.y, flowPos.y / acElong);
            float4 scBillow = CS_HC_SAMPLE_3D(_NnkScShapeTex,
                float3(pos3D.x / 1420.0, pos3D.y / 480.0 + scatterPhase, pos3D.z / 1820.0), 0.75);
            billow3D = saturate(scBillow.r * 0.74 + scBillow.a * 0.26);
        }
        float billowMod = lerp(1.0, lerp(0.82, 1.16, billow3D), acContrast);
        float cohesionBias = (acCohesion - 0.50) * 0.22;
        float basePotential = street2D * billowMod + cohesionBias;
        float threshold = lerp(0.74, 0.10, coverage);
        float rawExcess = (basePotential - threshold) / max(1.0 - threshold, 0.20);
        float sheetCore = saturate(rawExcess * 1.45);
        float domeTop = lerp(0.55, 0.98, smoothstep(0.0, 0.72, sheetCore));
        float hNorm = height / max(domeTop, 0.30);
        if (hNorm < 1.0 && rawExcess > -0.04)
        {
            float capTaper = saturate(sin(saturate(hNorm) * 2.52 + 0.38));
            float baseFloor = smoothstep(0.0, 0.20, height) * (1.0 - smoothstep(0.72, 1.0, hNorm));
            float shadowDensScale = lerp(1.0, acDensMul, 0.55);
            d = max(d, smoothstep(0.0, 0.18, rawExcess * lerp(0.84, 1.05, capTaper)) * baseFloor * lerp(0.65, 1.48, sheetCore) * shadowDensScale);
        }
    }
    if ((mask & 4) != 0)
    {
        float2 flowPos = float2(dot(baseHorizontal, globalCross), dot(baseHorizontal, globalAlong));
        float4 atlas = (_HighCloudTexValid > 0.5)
            ? _HighCloudTex.SampleLevel(nnk_Trilinear_Repeat_sampler, flowPos / scale + regScramble * 0.65, 1.5)
            : float4(0.5, 0.5, 0.5, 0.5);
        float vert = smoothstep(0.0, 0.22, height) * (1.0 - smoothstep(0.76, 1.0, height));
        d = max(d, smoothstep(lerp(0.84, -0.18, coverage), 0.85, atlas.b) * 1.15 * vert);
    }
    return d;
}

// 4. NEW CLOUD GENUS — 82km Polar Mesospheric Noctilucent Clouds (暮光 82km 电光冰蓝夜光云):
// Long sweeping horizontal mesospheric gravity-wave silk ribbons (1:7 aspect, zero jellyfish clumps!)
float4 CSNoctilucentCloudLayer(float3 originWS, float3 direction, float3 sunDirection, float3 sunColor,
                               float rayFootprint, float sceneMaxDistance)
{
    float startD, endD;
    if (direction.y <= 0.005 || sceneMaxDistance < 120000.0
        || !CSCloudLayerRangeLimited(originWS, direction, 81500.0, 83500.0, sceneMaxDistance, startD, endD))
        return float4(0.0, 0.0, 0.0, 1.0);

    float twilightVis = (1.0 - smoothstep(-0.02, 0.05, sunDirection.y))
                      * smoothstep(-0.26, -0.07, sunDirection.y);
    if (twilightVis <= 0.001)
        return float4(0.0, 0.0, 0.0, 1.0);

    float midD = 0.5 * (startD + endD);
    float3 pos82 = originWS + direction * midD;
    float time = CSCloudTime();
    float2 sunXZ = length(sunDirection.xz) > 1e-4 ? normalize(sunDirection.xz) : float2(0.0, 1.0);
    float2 crossSunXZ = float2(-sunXZ.y, sunXZ.x);
    float2 viewXZ = length(direction.xz) > 1e-4 ? normalize(direction.xz) : sunXZ;

    float2 xzKm = float2(dot(pos82.xz * 0.001, crossSunXZ), dot(pos82.xz * 0.001, sunXZ))
                + float2(time * 0.006, -time * 0.003);
    float2 fpKm = (rayFootprint * midD * 0.001).xx;

    float4 flowM = (_HighCloudTexValid > 0.5)
        ? _HighCloudTex.SampleLevel(nnk_Trilinear_Repeat_sampler, xzKm * float2(0.0018, 0.0045) + float2(0.19, 0.47), 3.0)
        : float4(0.55, 0.55, 0.55, 0.65);
    float2 wKm = xzKm + float2((flowM.b - 0.5) * 48.0, (flowM.a - 0.5) * 22.0);

    // Sweeping horizontal ice-silk bands stretched 1:7 along the twilight horizon + fine herring-bone cross-ripples!
    float silkBand = (_HighCloudTexValid > 0.5)
        ? CSHighCloudSampleAtlas(wKm * float2(0.0055, 0.044) + float2(0.31, 0.82), fpKm * 0.016).r
        : 0.55;
    float2 rotHerring = float2(wKm.x * 0.906 - wKm.y * 0.423, wKm.x * 0.423 + wKm.y * 0.906);
    float silkCross = (_HighCloudTexValid > 0.5)
        ? CSHighCloudSampleAtlas(rotHerring * float2(0.014, 0.052) + float2(0.73, 0.19), fpKm * 0.024).r
        : 0.50;

    float gravWave1 = 0.5 + 0.5 * sin(wKm.y * 0.22 + (flowM.a - 0.5) * 3.8);
    float gravWave2 = 0.5 + 0.5 * sin(rotHerring.y * 0.54 + (silkBand - 0.5) * 2.6);
    float caustic = pow(saturate(gravWave1 * 0.64 + gravWave2 * 0.36), 1.45);

    float gossamer = (silkBand * 0.56 + silkCross * 0.28 + 0.16) * lerp(0.42, 1.24, caustic);
    float envPatch = smoothstep(lerp(0.64, 0.10, saturate(_HighCloudCoverage)), 0.84, flowM.a * 0.72 + silkBand * 0.28);
    float elevBand = smoothstep(0.010, 0.068, direction.y) * (1.0 - smoothstep(0.20, 0.46, direction.y));
    float solarSector = smoothstep(-0.20, 0.70, dot(viewXZ, sunXZ));
    float nlcStruct = pow(saturate(gossamer), 1.28) * envPatch * elevBand * solarSector;
    if (nlcStruct <= 0.002)
        return float4(0.0, 0.0, 0.0, 1.0);

    float3 sunAt82 = CloudSkySunTransmittanceAtPosition(pos82, sunDirection, _AtmosphereAltitude);
    float cosSun = dot(direction, sunDirection);
    float mieIce = 0.32 + 0.68 * CSCloudPhase(cosSun, 0.58) * 2.8;

    float3 ozoneIce = lerp(float3(0.95, 0.90, 0.84), float3(0.42, 0.82, 1.00), smoothstep(0.025, 0.16, direction.y));
    float3 highSunFlux = max(sunAt82 * 0.95, ozoneIce * smoothstep(-0.24, -0.04, sunDirection.y) * 0.62);
    float3 nlcRadiance = highSunFlux * ozoneIce
                       * (nlcStruct * twilightVis * mieIce * saturate(_HighCloudOpacity) * 0.95)
                       * _HighCloudTint.rgb;
    float nlcTrans = exp(-nlcStruct * saturate(_HighCloudOpacity) * 0.18);
    return float4(max(nlcRadiance, 0.0), nlcTrans);
}

#if defined(_CLOUDSKY_HIGH)
// 5. True 3D Volumetric Tube-SDF Jet Vapor Contrails (9.2km..9.8km Tropopause):
//    - 4 Physical Wake Regimes: Twin-Vortex Exhaust -> Crow Sinusoidal VortexBeads ->
//      Isotropic 3D Volumetric Puff Erosion (_NnkScShapeTex & _UdsCellsTex, ZERO 2D rib stripes!) ->
//      Wind-Sheared Cirrus Aviaticus + Underside Gravitational Ice Fallstreaks!
//    - Fast 2D airway pre-culling + exact 3D bounding-cylinder ray clipping + 12-step [loop] march
//      with true SV_POSITION IGN jitter (ZERO woodgrain slicing!) & 3D solar self-shadowing!
float2 CSContrail3DTubeAndShadow(float3 posWS, float3 sunDir, float2 dirAlong, float2 dirCross, float cruisePos,
                                 float latOffset, float centerAlt, float spread, float pixMeters, int airwayIdx)
{
    float trailDist = cruisePos - dot(posWS.xz, dirAlong);
    if (trailDist <= -35.0 || trailDist >= 44000.0)
        return float2(0.0, 0.0);

    float age = saturate(trailDist / 42000.0);
    float envLen = smoothstep(-30.0, 140.0, trailDist) * (1.0 - smoothstep(0.68, 1.0, age));
    if (envLen <= 0.002)
        return float2(0.0, 0.0);

    // Gentle synoptic jet-stream meander + vertical atmospheric wave (non-periodic dual-frequency!)
    float meanderLat = (sin(trailDist * 0.00021 + airwayIdx * 1.7) * 260.0
                      + cos(trailDist * 0.00053 - airwayIdx * 0.9) * 125.0) * (age * (0.45 + 0.75 * spread));
    float sagAlt = -age * age * lerp(75.0, 210.0, spread);

    // 3D isotropic cloud-volume warp & velvety cotton-puff erosion (already bound — zero extra samplers!)
    float3 scSample = float3(0.55, 0.55, 0.55);
    float cellFluff = 0.58;
    if (_HighCloud3DTexValid > 0.5)
    {
        float mipMacro = clamp(log2(max(pixMeters / 20.0, 1.0)) + 0.35, 0.35, 4.0);
        float3 uvwMacro = float3(
            (dot(posWS.xz, dirCross) + airwayIdx * 510.0) / 1180.0,
            posWS.y / 520.0 + airwayIdx * 0.31,
            trailDist / 1750.0);
        float4 sc = CS_HC_SAMPLE_3D(_NnkScShapeTex, uvwMacro, mipMacro);
        scSample = sc.rgb;

        float mipPuff = clamp(log2(max(pixMeters / 12.0, 1.0)) + 0.55, 0.55, 4.0);
        float3 uvwPuff = float3(
            (posWS.x + (sc.b - 0.5) * 180.0) / 480.0,
            (posWS.y + (sc.g - 0.5) * 110.0) / 360.0,
            (posWS.z + (sc.r - 0.5) * 180.0) / 480.0);
        float4 cf = CS_HC_SAMPLE_3D(_UdsCellsTex, uvwPuff, mipPuff);
        cellFluff = saturate((1.0 - cf.r) * 0.58 + cf.a * 0.42);
    }

    float turbLat = (scSample.b - 0.5) * lerp(24.0, 680.0, age * (0.42 + 0.58 * spread));
    float turbVert = (scSample.g - 0.5) * lerp(10.0, 135.0, age);

    float yRel = posWS.y - (centerAlt + sagAlt + turbVert);
    float shearLat = yRel * lerp(0.06, 0.85, age * spread);
    float crossX = dot(posWS.xz, dirCross) - latOffset - meanderLat - turbLat - shearLat;

    // Crow sinusoidal vortex instability -> billowing 3D Cirrus-aviaticus plume (expands up to 1.1km overhead!)
    float crowZone = smoothstep(0.02, 0.08, age) * (1.0 - smoothstep(0.20, 0.42, age));
    float crowWave = sin(trailDist * 0.0085 + (scSample.r - 0.5) * 2.8);
    float halfW = lerp(22.0, lerp(340.0, 1080.0, spread), pow(age, 1.22)) * (1.0 + crowZone * crowWave * 0.28);
    float halfH = lerp(18.0, lerp(95.0, 235.0, spread), pow(age, 1.12));
    float effHalfH = (yRel < 0.0) ? (halfH * lerp(1.0, 1.85, smoothstep(0.16, 0.76, age))) : halfH;

    float aaFloor = max(pixMeters * 0.55, 6.0);
    float rx = max(halfW, aaFloor);
    float ry = max(effHalfH, aaFloor * 0.65);

    float sep = lerp(18.0, 0.0, smoothstep(0.0, 0.12, age)) * (1.0 - crowZone * crowWave * 0.45);
    float dL2 = ((crossX - sep) * (crossX - sep)) / (rx * rx) + (yRel * yRel) / (ry * ry);
    float dR2 = ((crossX + sep) * (crossX + sep)) / (rx * rx) + (yRel * yRel) / (ry * ry);
    float tubeProfile = lerp(
        max(saturate(1.0 - sqrt(dL2)), saturate(1.0 - sqrt(dR2))),
        saturate(1.0 - sqrt(min(dL2, dR2) * 0.90)),
        smoothstep(0.03, 0.15, age));
    if (tubeProfile <= 0.001)
        return float2(0.0, 0.0);

    // Smooth velvety cotton-puff sculpting (wide soft transition -> ZERO hard shell contour rings!)
    float puffField = saturate(scSample.r * 0.52 + cellFluff * 0.48);
    float erodeAmt = smoothstep(0.05, 0.58, age) * lerp(0.45, 0.84, spread);
    float sculpted = smoothstep(0.0, lerp(0.28, 0.48, age), tubeProfile - (1.0 - puffField) * erodeAmt * 0.78);
    float floccus = lerp(tubeProfile * tubeProfile * (3.0 - 2.0 * tubeProfile),
                         sculpted * (0.58 + 0.72 * puffField),
                         smoothstep(0.04, 0.30, age));

    float subpixKeep = clamp(halfW / rx, 0.25, 1.0);
    float ageDilute = lerp(1.35, 0.42, smoothstep(0.06, 0.94, age));
    float dens = floccus * subpixKeep * ageDilute * envLen;

    float sunStepM = clamp(ry * 1.15, 28.0, 210.0);
    float2 sunHoriz = length(sunDir.xz) > 1e-4 ? normalize(sunDir.xz) : float2(0.0, -1.0);
    float sunCrossShift = dot(sunHoriz, dirCross) * sunStepM * 1.45;
    float sunYShift     = max(sunDir.y, 0.16) * sunStepM * 1.25;
    float sunCrossX = crossX + sunCrossShift;
    float sunYRel   = yRel - sunYShift;
    float sunR2 = (sunCrossX * sunCrossX) / (rx * rx) + (sunYRel * sunYRel) / (ry * ry);
    float sunChordDens = saturate(1.0 - sqrt(sunR2 * 0.82)) * (0.48 + 0.82 * (1.0 - puffField)) * envLen * sunStepM;
    return float2(dens, sunChordDens);
}

float4 CSJetContrailLayer(float3 originWS, float3 direction, float3 sunDirection, float3 sunColor,
                          float3 ambientTop, float3 ambientSunHorizon, float rayFootprint, float sceneMaxDistance, float pixelJitter)
{
    float intensity = max(_ContrailParams.x, 0.0);
    if (intensity <= 0.003 || direction.y <= 0.012 || sceneMaxDistance < 12000.0)
        return float4(0.0, 0.0, 0.0, 1.0);

    float slabStart, slabEnd;
    if (!CSCloudLayerRangeLimited(originWS, direction, 9050.0, 9880.0, min(sceneMaxDistance, 130000.0), slabStart, slabEnd))
        return float4(0.0, 0.0, 0.0, 1.0);

    float midSlabD = 0.5 * (slabStart + slabEnd);
    float3 posMid = originWS + direction * midSlabD;
    float time = CSCloudTime();
    int count = clamp((int)floor(_ContrailParams.y + 0.5), 1, 3);
    float spread = saturate(_ContrailParams.z);
    float baseHeading = _ContrailParams.w * CS_CLOUD_PI / 180.0;

    int bestK = -1;
    float bestNormDist = 1e6;
    float2 bestAlong = float2(1.0, 0.0);
    float2 bestCross = float2(0.0, 1.0);
    float bestCruise = 0.0;
    float bestLat = 0.0;
    float bestAlt = 9520.0;
    float bestBoundW = 200.0;
    float bestBoundH = 140.0;

    [unroll]
    for (int k = 0; k < 3; k++)
    {
        if (k < count)
        {
            float yawDelta = (k == 0) ? 0.0 : ((k == 1) ? 0.115 : -0.105);
            float hAng = baseHeading + yawDelta;
            float2 dAlong = float2(sin(hAng), cos(hAng));
            float2 dCross = float2(cos(hAng), -sin(hAng));

            float latOff  = (k == 0) ? -3200.0 : ((k == 1) ? 5800.0 : -8600.0);
            float cAlt    = (k == 0) ? 9540.0 : ((k == 1) ? 9360.0 : 9680.0);
            float headAdv = (k == 0) ? 41500.0 : ((k == 1) ? 51500.0 : 46500.0);
            float cruise  = headAdv + frac((time * (215.0 + k * 14.0)) / 88000.0) * 12000.0;

            float tDist = cruise - dot(posMid.xz, dAlong);
            if (tDist > -260.0 && tDist < 45000.0)
            {
                float ageApprox = saturate(tDist / 42000.0);
                float meanderApprox = (sin(tDist * 0.00021 + k * 1.7) * 260.0
                                     + cos(tDist * 0.00053 - k * 0.9) * 125.0) * (ageApprox * (0.45 + 0.75 * spread));
                float bW = lerp(65.0, lerp(580.0, 1680.0, spread), ageApprox) + max(rayFootprint * midSlabD, 16.0);
                float bH = lerp(55.0, 420.0, ageApprox);
                float cDist = abs(dot(posMid.xz, dCross) - latOff - meanderApprox);
                float nDist = cDist / bW;
                if (nDist < 1.35 && nDist < bestNormDist)
                {
                    bestNormDist = nDist;
                    bestK = k;
                    bestAlong = dAlong;
                    bestCross = dCross;
                    bestCruise = cruise;
                    bestLat = latOff;
                    bestAlt = cAlt - ageApprox * ageApprox * lerp(75.0, 210.0, spread);
                    bestBoundW = bW;
                    bestBoundH = bH;
                }
            }
        }
    }

    if (bestK < 0)
        return float4(0.0, 0.0, 0.0, 1.0);

    float tCenter = (bestAlt - CSCloudAltitude(originWS)) / max(direction.y, 0.012);
    float halfSpanVert = bestBoundH / max(direction.y, 0.035);
    float rayCrossSpeed = abs(dot(direction.xz, bestCross));
    float halfSpanHoriz = (rayCrossSpeed > 0.04) ? (bestBoundW * 1.25 / rayCrossSpeed) : halfSpanVert;
    float halfSpan = min(halfSpanVert, max(halfSpanHoriz, 65.0));

    float marchStart = max(slabStart, tCenter - halfSpan);
    float marchEnd   = min(slabEnd,   tCenter + halfSpan);
    if (marchEnd <= marchStart + 1.0)
        return float4(0.0, 0.0, 0.0, 1.0);

    // 12 [loop] steps + true high-frequency per-pixel jitter eliminates ALL woodgrain / moiré slicing rings!
    const int kSteps = 12;
    float stepLen = (marchEnd - marchStart) / (float)kSteps;
    float fallbackHash = CSFastHash21(floor(direction.xz * 131072.0 + direction.y * 65536.0));
    float jitter = clamp(abs(pixelJitter - 0.5) > 0.001 ? pixelJitter : fallbackHash, 0.05, 0.95);

    float3 posRef = originWS + direction * tCenter;
    float highTwilight = 1.0 - smoothstep(-0.02, 0.20, sunDirection.y);
    float3 sunsetWarmTint = lerp(float3(1.0, 1.0, 1.0), float3(1.32, 0.74, 0.36), highTwilight * 0.84);
    float3 sunAt95 = sunColor * max(_SunCloudIntensity, 0.25)
                   * CloudSkySunTransmittanceAtPosition(posRef, sunDirection, _AtmosphereAltitude)
                   * sunsetWarmTint;
    float cosSun = dot(direction, sunDirection);
    float icePhase = CSHighCloudIcePhase(cosSun);
    float sigmaExt = intensity * 0.0095 * smoothstep(0.012, 0.052, direction.y);

    float3 accumRad = 0.0;
    float trans = 1.0;

    [loop]
    for (int s = 0; s < kSteps; s++)
    {
        float t = marchStart + ((float)s + jitter) * stepLen;
        float3 p = originWS + direction * t;
        float pixM = max(rayFootprint * t, 4.0);

        float2 ds = CSContrail3DTubeAndShadow(p, sunDirection, bestAlong, bestCross, bestCruise, bestLat, bestAlt, spread, pixM, bestK);
        if (ds.x > 0.0015)
        {
            float segTau = ds.x * sigmaExt * stepLen;
            float segTrans = exp(-segTau);

            float tauSun = ds.y * sigmaExt * 1.95;
            float sunShadow = 0.88 * exp(-tauSun * 2.1) + 0.12 * exp(-tauSun * 0.32);
            float powder = 1.0 + 0.58 * (1.0 - exp(-segTau * 4.5)) * saturate(cosSun * 0.5 + 0.5);

            float hCyl = saturate((p.y - (bestAlt - bestBoundH)) / max(bestBoundH * 2.0, 20.0));
            float3 directLit = sunAt95 * (sunShadow * powder * (0.15 + icePhase * 0.52));
            float3 ambLit = ambientTop * lerp(0.55, 1.05, hCyl)
                          + ambientSunHorizon * (highTwilight * sunShadow * 0.38);

            accumRad += trans * (1.0 - segTrans) * (directLit + ambLit);
            trans *= segTrans;
        }
    }

    if (trans >= 0.999)
        return float4(0.0, 0.0, 0.0, 1.0);

    return float4(max(accumRad, 0.0) * _HighCloudTint.rgb, trans);
}
#endif

float4 CSHighCloudSceneWithHorizon(float3 originWS, float3 direction, float3 sunDirection,
                        float3 sunColor, float3 ambientTop, float3 ambientSunHorizon,
                        float3 moonDirection, float3 moonColor, float3 moonAmbientTop,
                        float3 backgroundSky, float sceneMaxDistance, float jitter)
{
#if defined(_CLOUDSKY_HIGH)
    float rayFootprint = max(length(ddx(direction)), length(ddy(direction)));
    float4 backdrop = float4(0.0, 0.0, 0.0, 1.0);
#if defined(CLOUDSKY_AUTHORED_CLOUD_SELECTION)
    float shapeMask = _HighCloudShapeMask;
#else
    const float shapeMask = -1.0;
#endif
    if (_ReferenceBackgroundEnabled > 0.5 && sceneMaxDistance >= 1e18)
    {
        float2 uv = float2(atan2(direction.x, -direction.z) / (2.0 * CS_CLOUD_PI)
                            + 0.5 + _ReferenceBackgroundRotation / 360.0,
                          acos(clamp(direction.y, -1.0, 1.0)) / CS_CLOUD_PI);
        float lod = max(log2(max(rayFootprint * _ReferenceBackgroundTex_TexelSize.z
                                / CS_CLOUD_PI, 1.0)), 0.0);
        float3 channels = UNITY_SAMPLE_TEX2D_LOD(_ReferenceBackgroundTex, uv, lod).rgb
                        * saturate(_ReferenceBackgroundLayers.rgb);
#if defined(_CLOUDSKY_SC_COMPOSITION)
        bool shaped = any(abs(_ReferenceBackgroundScale - 1.0) > 1e-6)
            || any(abs(_ReferenceBackgroundLayerRotation) > 1e-6)
            || any(abs(_ReferenceBackgroundAngularSpeed) > 1e-6)
            || any(abs(_ReferenceBackgroundCoverage - 1.0) > 1e-6)
            || _ReferenceBackgroundOptics.x > 0.0;
        if (shaped)
            channels = float3(CSBackgroundChannel(direction, 0, rayFootprint),
                CSBackgroundChannel(direction, 1, rayFootprint),
                CSBackgroundChannel(direction, 2, rayFootprint)) * saturate(_ReferenceBackgroundLayers.rgb);
#endif
        float amount = pow(max(max(channels.r, channels.g), channels.b),
            max(_ReferenceBackgroundContrast, 0.1)) * max(_ReferenceBackgroundLayers.a, 0.0);
        float3 positionWS = float3(originWS.x, _CloudBase + _CloudThickness, originWS.z);
        float3 sun = sunColor * max(_SunCloudIntensity, 0.0)
            * CloudSkySunTransmittanceAtPosition(positionWS, sunDirection, _AtmosphereAltitude);
        float3 moon = moonColor * max(_MoonCloudIntensity, 0.0)
            * CloudSkySunTransmittanceAtPosition(positionWS, moonDirection, _AtmosphereAltitude);
        float lightResponse = max(_HighCloudLightResponse, 0.0);
        float sunDenominator = 1.0 - 0.8 * saturate(dot(direction, sunDirection));
        float moonDenominator = 1.0 - 0.8 * saturate(dot(direction, moonDirection));
        float sunPhase = (0.3 + 0.7 * 0.36 / (sunDenominator * sunDenominator)) / (4.0 * CS_CLOUD_PI);
        float moonPhase = (0.3 + 0.7 * 0.36 / (moonDenominator * moonDenominator)) / (4.0 * CS_CLOUD_PI);
        float skyGate = saturate(4.0 * pow(max(dot(backgroundSky, float3(1, 1, 1)), 0.0), 0.25));
        float moonBrightness = any(moon > 0.0) ? 1.0 : 0.0;
        float3 color = amount * (1.0 + lightResponse * (sunPhase + moonPhase * moonBrightness))
            * skyGate * (sun + moon) * _HighCloudTint.rgb;
#if defined(_CLOUDSKY_SC_COMPOSITION)
        float transmittance = exp(-max(_ReferenceBackgroundOptics.y, 0.0)
            * pow(max(max(channels.r, channels.g), channels.b), max(_ReferenceBackgroundContrast, 0.1)));
        backdrop = float4(max(color, 0.0), transmittance);
#else
        backdrop = float4(max(color, 0.0), 1.0);
#endif
        if (shapeMask < 0.0)
            return backdrop;
    }
    bool hasNoctilucent = shapeMask < 0.0
        ? (_HighCloudShape > 6.5 && _HighCloudShape < 7.5)
        : (((int)shapeMask & 8) != 0);
    if (hasNoctilucent && _HighCloudCoverage > 0.00001 && _HighCloudOpacity > 0.00001)
    {
        float4 nlc = CSNoctilucentCloudLayer(originWS, direction, sunDirection, sunColor, rayFootprint, sceneMaxDistance);
        backdrop = float4(nlc.rgb + backdrop.rgb * nlc.a, backdrop.a * nlc.a);
    }
    if (_ContrailParams.x > 0.003)
    {
        float4 contrail = CSJetContrailLayer(originWS, direction, sunDirection, sunColor,
            ambientTop * max(_SunCloudIntensity, 0.25), ambientSunHorizon * max(_SunCloudIntensity, 0.25),
            rayFootprint, sceneMaxDistance, jitter);
        backdrop = float4(contrail.rgb + backdrop.rgb * contrail.a, backdrop.a * contrail.a);
    }

    int tropoMask = shapeMask < 0.0 ? ((_HighCloudShape >= 3.5 && _HighCloudShape <= 6.5) ? 1 : 0) : ((int)shapeMask & 7);
    if (tropoMask == 0 || _HighCloudCoverage <= 0.00001 || _HighCloudOpacity <= 0.00001)
        return backdrop;

    float thickness = max(_HighCloudThickness, 1.0);
    float baseAltitude = CSHighCloudBase();
    float startDistance;
    float endDistance;
    if (!CSCloudLayerRangeLimited(originWS, direction, baseAltitude,
            baseAltitude + thickness, sceneMaxDistance, startDistance, endDistance))
        return backdrop;

    int layers = (int)clamp(floor(_HighCloudLayers + 0.5), 8.0, 32.0);
    float stepSize = (endDistance - startDistance) / layers;
    float angle = _HighCloudRotation * CS_CLOUD_PI / 180.0;
    float2 rotation = float2(cos(angle), sin(angle));
    float time = CSCloudTime();
    float2 horizontalRay = abs(CSHighCloudRotate(direction.xz, rotation));
    float horizonVisibility = lerp(1.0,
        smoothstep(0.0, 0.18, saturate(direction.y)), saturate(_HighCloudHorizonFade));
    float lightResponse = max(_HighCloudLightResponse, 0.0);
    sunColor *= max(_SunCloudIntensity, 0.0);
    ambientTop *= max(_SunCloudIntensity, 0.0);
    ambientSunHorizon *= max(_SunCloudIntensity, 0.0);
    moonColor *= max(_MoonCloudIntensity, 0.0);
    moonAmbientTop *= max(_MoonCloudIntensity, 0.0);
    float cosSun = dot(direction, sunDirection);
    float cosMoon = dot(direction, moonDirection);
    float sunPhase = CSHighCloudIcePhase(cosSun);
    float moonPhase = CSHighCloudIcePhase(cosMoon);
    bool hasDenseMidCloud = shapeMask < 0.0
        ? (_HighCloudShape > 4.5 && _HighCloudShape < 5.5)
        : (((int)shapeMask & 2) != 0);
    bool hasAltostratus = shapeMask < 0.0
        ? (_HighCloudShape > 5.5 && _HighCloudShape < 6.5)
        : (((int)shapeMask & 4) != 0);
    float highTwilight = 1.0 - smoothstep(-0.01, 0.20, sunDirection.y);
    float canopyDiffuse = lerp(hasDenseMidCloud ? 0.090 : 0.052, 0.125, highTwilight)
        * lerp(0.75, 1.25, lightResponse);
    float2 viewXZ = direction.xz;
    float2 sunXZ = sunDirection.xz;
    float horizAlign = (length(viewXZ) > 1e-4 && length(sunXZ) > 1e-4)
        ? smoothstep(-0.45, 0.85, dot(normalize(viewXZ), normalize(sunXZ)))
        : 0.5;
    CSCloudNightEnvironment night = CSCloudReadNightEnvironment(direction, sunDirection.y, 0.75);
    float3 nightColor = night.upper * 0.6 + night.lower * 0.15 + night.emission;
    float3 radiance = 0.0;
    float transmittance = 1.0;
    float extinction = saturate(_HighCloudOpacity) * 0.0042;
    // Per-ray deterministic sub-pixel blue-noise/IGN step jitter + exact Nyquist footprint along ray step (eliminates low-horizon stipple!)
    float dirHash = frac(52.9829189 * frac(dot(direction.xz * 4096.0 + direction.y * 2048.0, float2(0.06711056, 0.00583715))));
    float sampleJitter = clamp(abs(jitter - 0.5) > 0.001 ? jitter : dirHash, 0.04, 0.96);

    float shadowStep1 = hasDenseMidCloud ? 90.0 : 185.0;
    float shadowStep2 = hasDenseMidCloud ? 240.0 : 620.0;
    float acShadowMul = (_HighCloudAcParams.x > 0.001) ? clamp(_HighCloudAcShadow, 0.0, 3.0) : 1.0;

    [loop]
    for (int index = 0; index < 32; ++index)
    {
        if (index >= layers || transmittance < 0.002)
            break;
        float distance = startDistance + (index + sampleJitter) * stepSize;
        float3 positionWS = originWS + direction * distance;
        float height = saturate((CSCloudAltitude(positionWS) - baseAltitude) / thickness);
        // Restore crisp 0.20 step footprint so Cirrus ice hairs & Altocumulus silk fibers stay Mip-0 sharp!
        float2 footprint = (rayFootprint * distance).xx + horizontalRay * (stepSize * 0.20);

        float density = CSHighCloudEvaluateMaskDensity(positionWS, time, height, rotation, footprint, shapeMask, true)
            * horizonVisibility;
        if (density <= 0.00001)
            continue;

        float3 sPos1 = positionWS + sunDirection * shadowStep1;
        float3 sPos2 = positionWS + sunDirection * shadowStep2;
        float sH1 = (CSCloudAltitude(sPos1) - baseAltitude) / thickness;
        float sH2 = (CSCloudAltitude(sPos2) - baseAltitude) / thickness;
        float sD1 = CSHighCloudShadowDensity(sPos1, time, sH1, rotation, shapeMask);
        float sD2 = CSHighCloudShadowDensity(sPos2, time, sH2, rotation, shapeMask);

        float segTau = density * extinction * stepSize;
        float segmentTransmittance = exp(-segTau);
        float weight = transmittance * (1.0 - segmentTransmittance);

        float tauSun = (sD1 * shadowStep1 + sD2 * (shadowStep2 - shadowStep1))
            * extinction * (hasDenseMidCloud ? (1.38 * acShadowMul) : (hasAltostratus ? 2.25 : 1.45));
        float sunSelfShadow = hasDenseMidCloud
            ? (0.52 * exp(-tauSun) + 0.48 * exp(-tauSun * 0.22))
            : ((hasAltostratus ? 0.82 : 0.70) * exp(-tauSun) + (hasAltostratus ? 0.18 : 0.30) * exp(-tauSun * 0.28));
        // Prevent forward glare from washing out thick Altostratus wave bellies & lower Pannus scud!
        float phaseDepthDamp = hasAltostratus ? exp(-tauSun * 0.75) * lerp(0.45, 1.0, smoothstep(0.08, 0.34, height)) : 1.0;
        float powder = lerp(1.0,
            1.0 + 0.46 * (1.0 - exp(-segTau * 5.5)) * saturate(cosSun * 0.5 + 0.5),
            hasDenseMidCloud ? 0.72 : 0.30);

        float3 directSun = sunColor * CloudSkySunTransmittanceAtPosition(
            positionWS, sunDirection, _AtmosphereAltitude) * (sunSelfShadow * powder);
        float3 horizonBounce = ambientSunHorizon * (highTwilight * horizAlign * lerp(0.42, 0.16, height));
        float ambVert = hasAltostratus
            ? lerp(0.32, 0.90, smoothstep(0.05, 0.75, height))
            : (hasDenseMidCloud ? lerp(0.68, 1.02, height) : lerp(0.46, 0.86, height));
        float3 color = directSun * (canopyDiffuse + sunPhase * phaseDepthDamp * lerp(0.34, 0.50, highTwilight) * lightResponse)
            + ambientTop * ambVert + horizonBounce;
        if (any(moonColor > 0.0))
        {
            float3 directMoon = moonColor * CloudSkySunTransmittanceAtPosition(
                positionWS, moonDirection, _AtmosphereAltitude) * lerp(0.55, 1.0, sunSelfShadow);
            color += directMoon * (0.040 + moonPhase * 0.32 * lightResponse)
                + moonAmbientTop * lerp(0.48, 0.82, height);
        }
        radiance += weight * max(color + nightColor, 0.0)
            * _CloudTint.rgb * _HighCloudTint.rgb;
        transmittance *= segmentTransmittance;
    }
    return float4(radiance + backdrop.rgb * transmittance, transmittance * backdrop.a);
#else
    return float4(0.0, 0.0, 0.0, 1.0);
#endif
}

float4 CSHighCloudSceneWithHorizon(float3 originWS, float3 direction, float3 sunDirection,
                        float3 sunColor, float3 ambientTop, float3 ambientSunHorizon,
                        float3 moonDirection, float3 moonColor, float3 moonAmbientTop,
                        float3 backgroundSky, float sceneMaxDistance)
{
    return CSHighCloudSceneWithHorizon(originWS, direction, sunDirection, sunColor, ambientTop, ambientSunHorizon,
        moonDirection, moonColor, moonAmbientTop, backgroundSky, sceneMaxDistance, 0.5);
}

float4 CSHighCloudScene(float3 originWS, float3 direction, float3 sunDirection,
                        float3 sunColor, float3 ambientTop,
                        float3 moonDirection, float3 moonColor, float3 moonAmbientTop,
                        float3 backgroundSky, float sceneMaxDistance)
{
    return CSHighCloudSceneWithHorizon(originWS, direction, sunDirection, sunColor, ambientTop, ambientTop,
        moonDirection, moonColor, moonAmbientTop, backgroundSky, sceneMaxDistance);
}

float4 CSHighCloudWithHorizon(float3 originWS, float3 direction, float3 sunDirection,
                   float3 sunColor, float3 ambientTop, float3 ambientSunHorizon,
                   float3 moonDirection, float3 moonColor, float3 moonAmbientTop,
                   float3 backgroundSky)
{
    return CSHighCloudSceneWithHorizon(originWS, direction, sunDirection, sunColor, ambientTop, ambientSunHorizon,
        moonDirection, moonColor, moonAmbientTop, backgroundSky, 1e20);
}

float4 CSHighCloud(float3 originWS, float3 direction, float3 sunDirection,
                   float3 sunColor, float3 ambientTop,
                   float3 moonDirection, float3 moonColor, float3 moonAmbientTop,
                   float3 backgroundSky)
{
    return CSHighCloudScene(originWS, direction, sunDirection, sunColor, ambientTop,
        moonDirection, moonColor, moonAmbientTop, backgroundSky, 1e20);
}

float4 CSHighCloud(float3 originWS, float3 direction, float3 sunDirection,
                   float3 sunColor, float3 ambientTop)
{
    return CSHighCloudScene(originWS, direction, sunDirection, sunColor, ambientTop,
        float3(0.0, 1.0, 0.0), 0.0, 0.0, ambientTop, 1e20);
}

#endif
