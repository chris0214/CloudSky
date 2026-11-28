#ifndef CLOUDSKY_WEATHER_CYCLE_INCLUDED
#define CLOUDSKY_WEATHER_CYCLE_INCLUDED

// ============================================================================
// Zero-Script Deterministic Multi-Player Dynamic Weather Cycle (VRChat Native)
//   - Driven 100% by shader time (_Time.y) or _WeatherCycleParams.z phase scrub
//   - Synchronizes Skybox + CloudSky Depth Volume + CloudSky Weather Volume +
//     CloudSky Weather Surface (puddles, ripples, snow accumulation, rainbow)
//     across all VRChat players, VR stereo eyes, hand cameras, and mirrors
//     with ZERO runtime MonoBehaviour / Udon scripts and ZERO extra samplers!
// ============================================================================

// x: Enabled (0/1), y: PeriodSeconds (60..3600), z: ManualPhase (-1 = live _Time.y, 0..1 = scrub), w: Mode (0 = StormRainbow, 1 = WinterSnow)
float4 _WeatherCycleParams;

struct CSWeatherCycleState
{
    bool  active;
    float phase;
    float udsInternalDensity;
    float nimboPannus;
    float sunDimMul;
    float rain;
    float snow;
    float virga;
    float lightningIntensity;
    float rainbowAuto;
    float surfaceWetness;
    float surfacePuddles;
    float surfaceSnow;
    float fogBoost;
    float blowingSnow;
};

float CSWeatherCoverage10ToInternal(float cov10)
{
    float cov03 = clamp(cov10, 0.0, 10.0) * 0.3;
    float zeroPush = (cov03 < 0.2) ? (0.2 * (1.0 - cov03 / 0.2)) : 0.0;
    return clamp((cov03 - zeroPush) * 1.15, -0.20, 3.00);
}

// Smooth periodic bump on circular phase [0..1)
float CSWeatherPhaseWindow(float p, float riseStart, float riseEnd, float fallStart, float fallEnd)
{
    return smoothstep(riseStart, riseEnd, p) * (1.0 - smoothstep(fallStart, fallEnd, p));
}

CSWeatherCycleState CSGetWeatherCycleState(float shaderTime)
{
    CSWeatherCycleState s;
    s.active = (_WeatherCycleParams.x > 0.5);
    s.phase = 0.0;
    s.udsInternalDensity = 0.0;
    s.nimboPannus = 0.0;
    s.sunDimMul = 1.0;
    s.rain = 0.0;
    s.snow = 0.0;
    s.virga = 0.0;
    s.lightningIntensity = 0.0;
    s.rainbowAuto = 0.0;
    s.surfaceWetness = 0.0;
    s.surfacePuddles = 0.0;
    s.surfaceSnow = 0.0;
    s.fogBoost = 0.0;
    s.blowingSnow = 0.0;

    if (!s.active)
        return s;

    float period = max(_WeatherCycleParams.y, 30.0);
    float p = (_WeatherCycleParams.z >= 0.0)
        ? frac(clamp(_WeatherCycleParams.z, 0.0, 0.9999))
        : frac(max(shaderTime, 0.0) / period);
    s.phase = p;

    bool winterMode = (_WeatherCycleParams.w > 0.5);
    if (!winterMode)
    {
        // Mode 0: Summer/Autumn 4-Act Loop
        //   [0.00..0.24] Fair Cumulus -> [0.24..0.44] Gathering Nimbostratus ->
        //   [0.44..0.72] Thunderstorm Downpour + 3D Lightning -> [0.72..0.92] Clearing Sunshower + Double Rainbow!
        float gatherEnv = CSWeatherPhaseWindow(p, 0.20, 0.42, 0.68, 0.84);
        float stormPeak = CSWeatherPhaseWindow(p, 0.40, 0.50, 0.66, 0.76);
        float rainEnv   = CSWeatherPhaseWindow(p, 0.38, 0.48, 0.70, 0.85);
        float clearBow  = CSWeatherPhaseWindow(p, 0.70, 0.76, 0.85, 0.94);

        float cov10 = lerp(2.10, 6.85, gatherEnv);
        // Keep broken scenic cumulus during post-rain rainbow [0.74..0.92] before returning to 2.10
        cov10 = max(cov10, 2.85 * clearBow);

        s.udsInternalDensity = CSWeatherCoverage10ToInternal(cov10);
        s.nimboPannus = gatherEnv * 0.95;
        s.sunDimMul = lerp(1.0, 0.46, stormPeak * 0.85 + gatherEnv * 0.15);
        s.rain = saturate(rainEnv * 0.92 + clearBow * 0.20);
        s.virga = saturate(CSWeatherPhaseWindow(p, 0.30, 0.44, 0.74, 0.90) * 0.82);
        s.lightningIntensity = stormPeak * 2.05;
        s.rainbowAuto = clearBow * 1.25;
        // Physical ground hysteresis: wets rapidly at storm onset, stays wet & puddled through rainbow clearing, then evaporates!
        s.surfaceWetness = CSWeatherPhaseWindow(p, 0.39, 0.47, 0.84, 0.97);
        s.surfacePuddles = CSWeatherPhaseWindow(p, 0.43, 0.54, 0.86, 0.985);
        s.fogBoost = CSWeatherPhaseWindow(p, 0.34, 0.48, 0.80, 0.94) * 0.65;
    }
    else
    {
        // Mode 1: Winter 4-Act Loop
        //   [0.00..0.24] Crisp Winter Fair Sky -> [0.24..0.42] Slate Overcast ->
        //   [0.42..0.72] Heavy 3D Snowfall + Ground Drifting Blizzard -> [0.72..0.96] Sunny Snow-Blanketed Clearing!
        float winterDeck = CSWeatherPhaseWindow(p, 0.20, 0.40, 0.68, 0.84);
        float snowEnv    = CSWeatherPhaseWindow(p, 0.36, 0.47, 0.68, 0.80);
        float blizzard   = CSWeatherPhaseWindow(p, 0.44, 0.53, 0.64, 0.74);

        float cov10 = lerp(1.95, 5.35, winterDeck);
        s.udsInternalDensity = CSWeatherCoverage10ToInternal(cov10);
        s.nimboPannus = winterDeck * 0.35;
        s.sunDimMul = lerp(1.0, 0.68, winterDeck);
        s.snow = snowEnv * 0.92;
        s.virga = CSWeatherPhaseWindow(p, 0.30, 0.44, 0.70, 0.84) * 0.60;
        s.blowingSnow = blizzard * 0.88;
        // Snow blanket builds up during snowfall and stays gleaming white during sunny clearing [0.72..0.92]!
        s.surfaceSnow = CSWeatherPhaseWindow(p, 0.40, 0.56, 0.90, 0.99);
        s.fogBoost = blizzard * 0.75 + snowEnv * 0.30;
    }
    return s;
}

#endif
