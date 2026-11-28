#ifndef CLOUDSKY_STORM_LIGHTNING_INCLUDED
#define CLOUDSKY_STORM_LIGHTNING_INCLUDED

#include "CloudSkyWeatherCycle.cginc"

// ============================================================================
// Stage 4: Zero-Script Volumetric Storm Lightning & Distant Virga / Precip Mist
//   - 100% deterministic world-sector coordinates (all VRChat players in an
//     18km x 18km world sector observe the exact same 3D bolt positions!)
//   - Realistic high-speed-camera multi-stroke restrike waveform (leader +
//     return stroke + rapid dart-leader restrikes)
//   - 3D intra-cloud isotropic scattering glow + sub-pixel PSF plasma bolt
//   - Zero textures, zero samplers, zero runtime C# scripts
// ============================================================================

#ifndef CS_STAGE4_WEATHER_UNIFORMS
#define CS_STAGE4_WEATHER_UNIFORMS
float4 _StormLightning;      // x: Intensity, y: Frequency (Hz), z: BoltAmount (0..1), w: RadiusMeters
float4 _StormLightningColor; // rgb: Ionized plasma tint
float4 _WeatherPrecip;       // x: RainIntensity, y: SnowIntensity, z: VirgaIntensity, w: WindTilt
float4 _WeatherPrecipLook;   // x: RainDropScale, y: SnowFlakeScale, z: FallSpeedMul, w: PrecipOpacity
float4 _WeatherPrecipTint;   // rgb: Rain/Snow tint
float4 _WeatherSpecialAtmos; // x: Reserved, y: DustHaze, z: MaxFogDistKm, w: GroundY
#endif

struct CSStormFlashCell
{
    float3 posWS;
    float  baseY;
    float  power;
    float  seed;
    float  radius;
};

float CSLightningHash11(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float2 CSLightningHash12(float p)
{
    float3 p3 = frac(float3(p, p, p) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

// 1D C1-continuous gradient noise for fractal dielectric breakdown tortuosity (zero polygon kinks!)
float CSLightningGradNoise1D(float x, float seed)
{
    float i = floor(x);
    float f = x - i;
    float u = f * f * (3.0 - 2.0 * f);
    float g0 = (CSLightningHash11(i + seed * 17.31) * 2.0 - 1.0) * f;
    float g1 = (CSLightningHash11(i + 1.0 + seed * 17.31) * 2.0 - 1.0) * (f - 1.0);
    return lerp(g0, g1, u) * 2.15;
}

float CSLightningTortuosity(float h, float seed)
{
    float disp = 0.0;
    disp += CSLightningGradNoise1D(h * 3.1  + 0.7, seed + 1.0) * 0.52;
    disp += CSLightningGradNoise1D(h * 7.3  + 1.9, seed + 2.0) * 0.25;
    disp += CSLightningGradNoise1D(h * 16.7 + 3.4, seed + 3.0) * 0.13;
    disp += CSLightningGradNoise1D(h * 37.9 + 5.1, seed + 4.0) * 0.065;
    disp += CSLightningGradNoise1D(h * 79.0 + 8.3, seed + 5.0) * 0.035;
    return disp;
}

// Authentic multi-stroke restrike temporal envelope:
// Active during phase01 in [0..0.30]; effClock offset +7.18 puts static time == 0 right on the main return stroke!
float CSLightningRestrikeEnvelope(float phase01, float seed)
{
    const float activeWin = 0.30;
    if (phase01 <= 0.0 || phase01 >= activeWin)
        return 0.0;

    float u = phase01 / activeWin; // 0..1 across ~0.35-0.75s active discharge event
    float r = CSLightningHash11(seed * 29.7 + 3.1);

    // Pre-stroke stepped-leader flash
    float s0 = smoothstep(0.14, 0.20, u) * exp(-max(u - 0.20, 0.0) * 26.0) * 0.42;
    // Blinding primary return stroke (peaks at u = 0.60 -> phase01 = 0.18 -> exact hit at time == 0!)
    float s1 = smoothstep(0.53, 0.595, u) * exp(-max(u - 0.595, 0.0) * 14.5);
    // Rapid dart-leader restrikes
    float s2 = smoothstep(0.75, 0.78, u) * exp(-max(u - 0.78, 0.0) * 28.0) * lerp(0.55, 0.85, r);
    float s3 = (r > 0.32) ? (smoothstep(0.88, 0.905, u) * exp(-max(u - 0.905, 0.0) * 32.0) * 0.48) : 0.0;

    return saturate(max(max(s0, s1), max(s2, s3)));
}

// Evaluates up to 2 concurrent storm discharge cells in the shared 18km world sector:
// All VRChat players within [-9km..+9km] compute the exact same world-space flash positions!
void CSStormEvaluateActiveFlashes(
    float3 observerWS, float cloudBase, float cloudThickness,
    float cbCoverage, float2 cbOffsetXZ, float cbHeight, float time,
    out CSStormFlashCell cell0, out CSStormFlashCell cell1)
{
    cell0.posWS = 0.0; cell0.baseY = cloudBase; cell0.power = 0.0; cell0.seed = 0.0; cell0.radius = 3600.0;
    cell1.posWS = 0.0; cell1.baseY = cloudBase; cell1.power = 0.0; cell1.seed = 1.0; cell1.radius = 3600.0;

    CSWeatherCycleState cyc = CSGetWeatherCycleState(time);
    float intensity = cyc.active ? max(max(_StormLightning.x, 0.0), cyc.lightningIntensity) : max(_StormLightning.x, 0.0);
    if (intensity <= 0.001)
        return;

    float freq = clamp(_StormLightning.y, 0.05, 3.0);
    float baseRadius = clamp(_StormLightning.w, 1000.0, 12000.0);
    float2 sectorOriginXZ = round(observerWS.xz / 18000.0) * 18000.0;
    float effThickness = max(cloudThickness, 600.0);

    // Stream 0: Primary storm cell (at time == 0, effClock0 = 13.18 -> id0 = 13, az0 = 12.4 deg, phase = 0.18 peak return stroke!)
    float clock0 = max(time, 0.0) * freq + 13.18;
    float id0 = floor(clock0);
    float p0 = CSLightningRestrikeEnvelope(clock0 - id0, id0 + 11.0);
    if (p0 > 0.001)
    {
        float2 h0 = CSLightningHash12(id0 * 1.37 + 19.0);
        float az0 = frac(id0 * 0.61803399) * 6.2831853;
        float dist0 = lerp(4800.0, 7200.0, h0.x);
        float2 xz0 = sectorOriginXZ + float2(sin(az0), cos(az0)) * dist0;
        cell0.baseY = max(cloudBase, 180.0);
        float flashY = cell0.baseY + lerp(0.24, 0.48, h0.y) * effThickness;
        if (cbCoverage > 0.08)
        {
            xz0 = cbOffsetXZ + float2(sin(az0), cos(az0)) * lerp(350.0, 1250.0, h0.x);
            flashY = cell0.baseY + lerp(0.16, 0.30, h0.y) * max(cbHeight, 3200.0);
        }
        cell0.posWS = float3(xz0.x, flashY, xz0.y);
        cell0.power = p0 * intensity;
        cell0.seed = id0 * 3.17 + 5.0;
        cell0.radius = baseRadius;
    }

    // Stream 1: Secondary distant storm cell (staggered asynchronous cadence)
    float clock1 = max(time, 0.0) * (freq * 0.73) + 3.64;
    float id1 = floor(clock1);
    float p1 = CSLightningRestrikeEnvelope(clock1 - id1, id1 + 73.0);
    if (p1 > 0.001)
    {
        float2 h1 = CSLightningHash12(id1 * 2.11 + 83.0);
        float az1 = frac(id1 * 0.61803399 + 0.47) * 6.2831853;
        float dist1 = lerp(6500.0, 11500.0, h1.x);
        float2 xz1 = sectorOriginXZ + float2(sin(az1), cos(az1)) * dist1;
        cell1.baseY = max(cloudBase, 180.0);
        cell1.posWS = float3(xz1.x, cell1.baseY + lerp(0.26, 0.52, h1.y) * effThickness, xz1.y);
        cell1.power = p1 * intensity * 0.78;
        cell1.seed = id1 * 5.71 + 41.0;
        cell1.radius = baseRadius * 1.05;
    }
}

// 3D Intra-Cloud Volumetric Diffusion Contribution (called inside cloud raymarch fine steps):
// Localized Beer-Lambert storm-cell core glow with foreground 3D cauliflower self-shadowing (zero full-sky whiteout!)
float3 CSStormEvaluateInCloudLightning(
    float3 samplePosWS, float3 viewDir, float localSigma,
    CSStormFlashCell c0, CSStormFlashCell c1)
{
    float3 accum = 0.0;
    float3 plasmaTint = max(_StormLightningColor.rgb, float3(0.05, 0.05, 0.05));

    if (c0.power > 0.001)
    {
        float3 toF = c0.posWS - samplePosWS;
        float d2 = dot(toF, toF);
        float rCut = c0.radius * 1.15;
        if (d2 < rCut * rCut)
        {
            float d = sqrt(d2 + 1.0);
            float rCore = c0.radius * 0.24;
            float edgeFade = 1.0 - smoothstep(c0.radius * 0.72, rCut, d);
            float kernel = rcp(1.0 + d2 / (rCore * rCore)) * exp(-d / (c0.radius * 0.30)) * edgeFade;
            // Foreground dense cauliflower billows between flash & camera silhouette dark while crevices glow bright!
            float frontSilhouette = saturate(dot(-toF / d, -viewDir));
            float creviceRelief = lerp(1.16, 0.09, saturate(localSigma * 46.0 * (0.28 + 0.72 * frontSilhouette)));
            float phase = 0.45 + 0.55 * saturate(dot(toF / d, viewDir) * 0.5 + 0.5);
            accum += plasmaTint * (c0.power * kernel * phase * creviceRelief * 1.02);
        }
    }
    if (c1.power > 0.001)
    {
        float3 toF = c1.posWS - samplePosWS;
        float d2 = dot(toF, toF);
        float rCut = c1.radius * 1.15;
        if (d2 < rCut * rCut)
        {
            float d = sqrt(d2 + 1.0);
            float rCore = c1.radius * 0.24;
            float edgeFade = 1.0 - smoothstep(c1.radius * 0.72, rCut, d);
            float kernel = rcp(1.0 + d2 / (rCore * rCore)) * exp(-d / (c1.radius * 0.30)) * edgeFade;
            float frontSilhouette = saturate(dot(-toF / d, -viewDir));
            float creviceRelief = lerp(1.16, 0.09, saturate(localSigma * 46.0 * (0.28 + 0.72 * frontSilhouette)));
            float phase = 0.45 + 0.55 * saturate(dot(toF / d, viewDir) * 0.5 + 0.5);
            accum += plasmaTint * (c1.power * kernel * phase * creviceRelief * 1.02);
        }
    }
    return accum;
}

// Single cloud-to-ground fractal plasma channel + 2 forked leader branches + Mie rain-haze scatter bloom:
float3 CSStormSingleBoltRadiance(
    float3 originWS, float3 direction, float rayFootprint, float sceneMaxDist,
    float cloudTransmittance, float cloudMeanDist, CSStormFlashCell cell, float boltAmount)
{
    if (cell.power <= 0.015 || boltAmount <= 0.01)
        return 0.0;

    float2 toCellXZ = cell.posWS.xz - originWS.xz;
    float horizDistSq = dot(toCellXZ, toCellXZ);
    if (horizDistSq < 900.0 || horizDistSq > 1600000000.0)
        return 0.0;

    float horizDist = sqrt(horizDistSq);
    float2 planeN2 = toCellXZ / horizDist;
    float denom = dot(direction.xz, planeN2);
    if (denom <= 0.08)
        return 0.0;

    float tPlane = horizDist / denom;
    if (tPlane <= 40.0 || tPlane >= min(sceneMaxDist, 42000.0))
        return 0.0;

    float3 hitWS = originWS + direction * tPlane;
    float topY = cell.baseY + 220.0;
    float botY = -20.0;
    if (hitWS.y > topY + 260.0 || hitWS.y < botY)
        return 0.0;

    float spanY = max(cell.baseY + 120.0, 260.0);
    float h = clamp((cell.baseY + 120.0 - hitWS.y) / spanY, -0.15, 1.05);
    float2 right2 = float2(-planeN2.y, planeN2.x);
    float localX = dot(hitWS.xz - cell.posWS.xz, right2);

    // Wind/random diagonal tilt + 5-octave C1 fractal breakdown tortuosity
    float tilt = (CSLightningHash11(cell.seed + 9.2) - 0.5) * 0.42 * spanY;
    float swayAmp = spanY * 0.17;
    float mainX = h * tilt + CSLightningTortuosity(h, cell.seed) * swayAmp;

    // Angular distance from ray to main plasma channel (resolution-independent ~1.1px PSF!)
    float angMain = abs(localX - mainX) / max(tPlane, 100.0);
    const float coreSigma = 0.00036;
    float pixSigma = min(max(rayFootprint, 1e-5) * 0.55, 0.0030);
    float varCore = coreSigma * coreSigma + pixSigma * pixSigma;
    float psfNorm = (coreSigma * coreSigma) / varCore;

    float vertGate = smoothstep(-0.08, 0.08, h) * (1.0 - smoothstep(0.95, 1.02, h));
    float mainCore = exp(-0.5 * (angMain * angMain) / varCore) * psfNorm * vertGate;
    float mainSheath = exp(-0.5 * (angMain * angMain) / (varCore * 16.0)) * psfNorm * 0.18 * vertGate;

    // Two realistic downward-forking secondary leader branches (extinguish mid-air)
    float branchGlow = 0.0;
    [unroll]
    for (int b = 0; b < 2; b++)
    {
        float hFork = (b == 0) ? 0.20 : 0.46;
        if (h > hFork && h < hFork + 0.48)
        {
            float sB = (h - hFork) / 0.48;
            float side = ((CSLightningHash11(cell.seed + b * 13.7) > 0.5) ? 1.0 : -1.0) * ((b == 0) ? 1.0 : -0.85);
            float forkX = (hFork * tilt + CSLightningTortuosity(hFork, cell.seed) * swayAmp)
                        + side * pow(sB, 1.18) * (spanY * 0.26)
                        + (CSLightningTortuosity(h * 1.9 + b * 3.1, cell.seed + 31.0)
                         - CSLightningTortuosity(hFork * 1.9 + b * 3.1, cell.seed + 31.0)) * (swayAmp * 0.55);
            float angB = abs(localX - forkX) / max(tPlane, 100.0);
            float bFade = smoothstep(0.0, 0.06, sB) * exp(-sB * 2.4) * (1.0 - sB);
            branchGlow += exp(-0.5 * (angB * angB) / (varCore * 1.25)) * psfNorm * bFade * ((b == 0) ? 0.58 : 0.42);
        }
    }

    // Soft Mie rain-shaft atmospheric scatter halo around bolt + cloud-base exit funnel glow
    float2 funnelDelta = float2(angMain, max(hitWS.y - cell.baseY, 0.0) / max(tPlane, 100.0));
    float mieScatter = exp(-length(funnelDelta) / 0.024) * smoothstep(-0.12, 0.04, h) * (1.0 - smoothstep(0.85, 1.04, h)) * 0.055;

    // Occlude crisp plasma channel if foreground clouds sit closer than tPlane, while keeping soft Mie scatter glow
    float fgCloudOcc = (cloudMeanDist > 1.0 && cloudMeanDist < tPlane * 0.92)
        ? lerp(0.16, 1.0, cloudTransmittance)
        : lerp(0.68, 1.0, cloudTransmittance);

    float3 plasmaTint = max(_StormLightningColor.rgb, float3(0.05, 0.05, 0.05));
    float3 hotWhite = lerp(plasmaTint, float3(1.0, 0.99, 1.0), 0.78);
    float3 boltRGB = hotWhite * ((mainCore + branchGlow) * 7.2 * fgCloudOcc)
                   + plasmaTint * ((mainSheath * 3.4 * fgCloudOcc) + mieScatter * 1.15);

    float distAtten = exp(-tPlane * 0.000042);
    return boltRGB * (cell.power * boltAmount * distAtten);
}

// Evaluates distant wind-slanted Virga / rain-shafts & low-altitude precipitation mist beneath CloudBase:
// Uses C2-smooth elevation window & fixed macro shell distances (zero sky seams, zero horizon barcode aliasing!)
float4 CSWeatherEvaluateDistantVirgaAndBolts(
    float3 originWS, float3 direction, float3 sunDirection, float3 sunColor,
    float3 ambientTop, float3 ambientHorizon, float3 moonColor,
    float cloudBase, float cloudThickness, float cbCoverage, float2 cbOffsetXZ, float cbHeight,
    float cloudTransmittance, float cloudMeanDist, float rayFootprint, float sceneMaxDist, float time)
{
    CSStormFlashCell c0, c1;
    CSStormEvaluateActiveFlashes(originWS, cloudBase, cloudThickness, cbCoverage, cbOffsetXZ, cbHeight, time, c0, c1);
    CSWeatherCycleState cyc = CSGetWeatherCycleState(time);

    float boltAmt = cyc.active ? max(saturate(_StormLightning.z), (cyc.lightningIntensity > 0.05 ? 0.90 : 0.0)) : saturate(_StormLightning.z);
    float3 boltRad = CSStormSingleBoltRadiance(originWS, direction, rayFootprint, sceneMaxDist, cloudTransmittance, cloudMeanDist, c0, boltAmt)
                   + CSStormSingleBoltRadiance(originWS, direction, rayFootprint, sceneMaxDist, cloudTransmittance, cloudMeanDist, c1, boltAmt);

    float rainAmt = cyc.active ? max(saturate(_WeatherPrecip.x), cyc.rain) : saturate(_WeatherPrecip.x);
    float snowAmt = cyc.active ? max(saturate(_WeatherPrecip.y), cyc.snow) : saturate(_WeatherPrecip.y);
    float rawVirga = cyc.active ? max(saturate(_WeatherPrecip.z), cyc.virga) : saturate(_WeatherPrecip.z);
    float virgaAmt = saturate(max(rawVirga, rainAmt * 0.50 + snowAmt * 0.42));
    if (virgaAmt <= 0.004 || sceneMaxDist <= 750.0)
        return float4(boltRad, 1.0);

    // C2-smooth elevation window: smoothly peaks in the distant sub-cloud horizon band [1..8 deg]
    // and reaches exact 0.0 above ~12.5 deg (direction.y >= 0.22) and below horizon — ZERO sky arc seam!
    float elevEnv = smoothstep(-0.022, 0.026, direction.y) * pow(1.0 - smoothstep(0.012, 0.22, direction.y), 1.85);
    if (elevEnv <= 0.0002)
        return float4(boltRad, 1.0);

    float topH = max(cloudBase + 140.0, 320.0);
    float2 wind2 = length(_Wind.xy) > 1e-4 ? normalize(_Wind.xy) : float2(0.8, 0.6);
    float windSpeed = max(_Wind.z, 2.0);
    float tilt = _WeatherPrecip.w * 0.85;
    float overheadCloud = saturate((1.0 - cloudTransmittance) * 1.25 + 0.22);

    float3 baseMistLight = (ambientTop * 0.36 + ambientHorizon * 0.42)
                         + sunColor * max(sunDirection.y, 0.0) * 0.032
                         + moonColor * 0.065;
    float3 precipTint = max(_WeatherPrecipTint.rgb, float3(0.2, 0.2, 0.2));

    // Fixed macro distance shells (1.1km, 2.4km, 4.6km, 8.2km) prevent sample-sliding barcode aliasing near horizon!
    static const float shellDists[4] = { 1100.0, 2400.0, 4600.0, 8200.0 };
    static const float shellWidths[4] = { 950.0, 1650.0, 2750.0, 4200.0 };

    float trans = 1.0;
    float3 mistRad = 0.0;
    [unroll]
    for (int s = 0; s < 4; s++)
    {
        float t = shellDists[s];
        float distGate = 1.0 - smoothstep(sceneMaxDist * 0.70, sceneMaxDist, t);
        if (distGate > 0.001)
        {
            float3 p = originWS + direction * t;
            float altGate = (1.0 - smoothstep(topH * 0.55, topH * 1.10, p.y)) * smoothstep(-80.0, 35.0, p.y);
            if (altGate > 0.001)
            {
                // Broad, natural 3.5km..8km slanted rain-curtain shafts (zero high-frequency stripe aliasing!)
                float2 shearedXZ = p.xz - wind2 * ((topH - p.y) * tilt + time * windSpeed * 1.2);
                float uCross = dot(shearedXZ, float2(-wind2.y, wind2.x)) * 0.00028;
                float uAlong = dot(shearedXZ, wind2) * 0.00019;
                float curtain = 0.68
                    + 0.21 * sin(uCross * 6.28318 + sin(uAlong * 3.7) * 1.2)
                    + 0.11 * cos(uCross * 11.3 - uAlong * 4.2 + p.y * 0.0008);
                curtain = clamp(curtain, 0.35, 1.0);

                float ext = virgaAmt * elevEnv * overheadCloud * altGate * distGate * curtain * lerp(0.000038, 0.000068, snowAmt);
                float segT = exp(-ext * shellWidths[s]);

                float3 flashLit = 0.0;
                if (c0.power > 0.005)
                {
                    float d0Sq = dot(p - c0.posWS, p - c0.posWS);
                    flashLit += _StormLightningColor.rgb * (c0.power * 0.42 / (1.0 + d0Sq / 12000000.0));
                }
                if (c1.power > 0.005)
                {
                    float d1Sq = dot(p - c1.posWS, p - c1.posWS);
                    flashLit += _StormLightningColor.rgb * (c1.power * 0.32 / (1.0 + d1Sq / 16000000.0));
                }

                mistRad += trans * (1.0 - segT) * (baseMistLight + flashLit) * precipTint;
                trans *= segT;
            }
        }
    }

    return float4(mistRad + boltRad * trans, trans);
}

#endif
