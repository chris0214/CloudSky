#ifndef CLOUDSKY_WEATHER_OPTICS_INCLUDED
#define CLOUDSKY_WEATHER_OPTICS_INCLUDED

float4 _Rainbow, _RainbowPose, _SecondaryBowPose, _Meteor, _MeteorRadiant;
float _RainbowAutoCoupling;

float3 CSBowSpectrum(float t)
{
    return lerp(float3(0.15, 0.02, 0.55), float3(0.02, 0.32, 1.0), smoothstep(0.0, 0.20, t))
        * (1.0 - smoothstep(0.22, 0.44, t)) +
        lerp(float3(0.02, 0.8, 0.09), float3(1.0, 0.60, 0.025), smoothstep(0.47, 0.78, t))
        * smoothstep(0.20, 0.45, t) * (1.0 - smoothstep(0.78, 1.0, t)) +
        float3(1.0, 0.10, 0.025) * smoothstep(0.65, 0.98, t);
}

float3 CSBow(float angle, float center, float span, float sign, float footprint)
{
    span = max(span, 1e-4);
    float band = (angle - center) / span * sign + 0.5;
    float aa = clamp(footprint / span, 0.03, 0.48);
    float edge = smoothstep(-aa, 0.17 + aa, band) * (1.0 - smoothstep(0.83 - aa, 1.0 + aa, band));
    return CSBowSpectrum(saturate(band)) * (edge * min(1.0, span / max(footprint, 0.00001)));
}

float3 CSPositionedBow(float3 view, float3 axis, float4 pose, float center, float span, float sign, float footprint)
{
    if (pose.x == 0.0 && pose.y == 0.0 && pose.w >= 359.999)
        return CSBow(acos(clamp(dot(view, axis), -1.0, 1.0)), center, span, sign, footprint);

    float azimuth = atan2(axis.x, axis.z) + radians(pose.x);
    float elevation = asin(clamp(axis.y, -1.0, 1.0));
    if (pose.y != 0.0)
        elevation = clamp(elevation + radians(pose.y), radians(-89.9), radians(89.9));

    float sineAzimuth, cosineAzimuth, sineElevation, cosineElevation;
    sincos(azimuth, sineAzimuth, cosineAzimuth);
    sincos(elevation, sineElevation, cosineElevation);
    float3 bowAxis = float3(sineAzimuth * cosineElevation, sineElevation, cosineAzimuth * cosineElevation);
    float angle = acos(clamp(dot(view, bowAxis), -1.0, 1.0));
    float3 band = CSBow(angle, center, span, sign, footprint);
    if (pose.w >= 359.999)
        return band;

    float3 right = float3(cosineAzimuth, 0.0, -sineAzimuth);
    float3 up = cross(bowAxis, right);
    float sineRotation, cosineRotation;
    sincos(radians(pose.z), sineRotation, cosineRotation);
    float2 radial = float2(dot(view, right), dot(view, up));
    float facing = dot(radial, float2(sineRotation, cosineRotation)) / max(length(radial), 0.0001);
    float halfArc = radians(0.5 * pose.w);
    return band * smoothstep(cos(halfArc), cos(max(0.0, halfArc - radians(6.0))), facing);
}

float CSMeteorRandom(float index, float seed)
{
    return frac(sin(fmod(abs(index), 16381.0) * 31.416 + seed * 12.9898) * 43758.5453);
}

float3 CSRainbowOptics(float3 view, float3 sun, float3 light, float heightKm, float footprint)
{
    float3 radiance = 0.0;
    int flags = (int)_Rainbow.w;
    [branch] if ((flags & 3) != 0 && sun.y > 0.0 && view.y > -0.005)
    {
        float3 bows = 0.0;
        if ((flags & 1) != 0)
            bows += _Rainbow.x * CSPositionedBow(view, -sun, _RainbowPose, radians(41.1),
                radians(2.1) * _Rainbow.z, 1.0, footprint);
        if ((flags & 2) != 0)
            bows += _Rainbow.y * CSPositionedBow(view, -sun, (flags & 4) != 0 ? _SecondaryBowPose : _RainbowPose,
                radians(52.2), radians(3.4) * _Rainbow.z, -1.0, footprint);
        radiance += bows * light * CloudSkySunTransmittance(heightKm, sun.y)
            * smoothstep(-0.005, 0.035, view.y) * 0.12;
    }
    return radiance;
}

// Evaluates Foreground Rain-Shaft & Post-Storm Sunshower Double Rainbow (in front of dark receding storm clouds!):
float3 CSForegroundRainRainbowOptics(float3 view, float3 sun, float3 light, float heightKm, float footprint, float cloudTransmittance, float time)
{
    CSWeatherCycleState cyc = CSGetWeatherCycleState(time);
    float rainNow = cyc.active ? max(saturate(_WeatherPrecip.x), cyc.rain) : saturate(_WeatherPrecip.x);
    float virgaNow = cyc.active ? max(saturate(_WeatherPrecip.z), cyc.virga) : saturate(_WeatherPrecip.z);
    float moisture = saturate(max(rainNow, virgaNow * 0.85));

    // Descartes 42-deg / 51-deg rainbow geometry requires sun above horizon and below ~41 deg
    float sunElevWindow = smoothstep(0.005, 0.055, sun.y) * (1.0 - smoothstep(0.54, 0.67, sun.y));
    float autoInt = max(_RainbowAutoCoupling * moisture * sunElevWindow, cyc.rainbowAuto * sunElevWindow);
    if (autoInt <= 0.002 || view.y <= -0.008)
        return 0.0;

    float ang = acos(clamp(dot(view, -sun), -1.0, 1.0));
    float widthScale = clamp(_Rainbow.z, 0.5, 2.0);
    float3 prim = CSBow(ang, radians(41.1), radians(2.65) * widthScale, 1.0, max(footprint, 0.0065));
    float3 sec  = CSBow(ang, radians(52.2), radians(3.85) * widthScale, -1.0, max(footprint, 0.0085)) * 0.38;
    float3 superNum = CSBow(ang, radians(39.5), radians(1.30) * widthScale, 1.0, max(footprint, 0.0065)) * 0.12;

    // Delicate, translucent atmospheric rainbow shimmering in foreground rain mist in front of receding clouds!
    float fgPresence = lerp(max(cloudTransmittance, 0.32), 0.86, saturate(moisture * 1.25 + 0.20));
    float horizFade = smoothstep(-0.005, 0.065, view.y);
    return (prim + sec + superNum) * (autoInt * fgPresence * horizFade * 0.034)
         * light * CloudSkySunTransmittance(heightKm, sun.y);
}

float3 CSMeteorShowerOptics(float3 view, float3 sun, float heightKm, float footprint, float time)
{
    if (_Meteor.w <= 0.5 || _Meteor.x <= 0.0 || _Meteor.y <= 0.0 || sun.y >= -0.055 || view.y <= -0.01)
        return 0.0;

    float3 V = normalize(view);
    float2 address = radians(_MeteorRadiant.xy);
    float3 radiant = normalize(float3(cos(address.x) * sin(address.y), sin(address.x), cos(address.x) * cos(address.y)));
    float3 right = normalize(cross(abs(radiant.y) > 0.99 ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0), radiant));
    float3 up = cross(radiant, right);

    float rate = max(_Meteor.x, 0.05);
    float fireballRatio = saturate(_Meteor.z);
    // Offset clock so static frame time == 0 already shows natural mid-flight meteors
    float clock = max(time, 0.0) * rate + 19.35;

    // Exact sub-pixel optical Point-Spread Function matching CSRealStarsRadiance (CloudSkyStars.cginc):
    // Ensures 100% uniform ~1-pixel star-crisp needle streaks at any FOV/resolution with zero wedge/triangle distortion.
    const float starSigma = 0.00038;
    float pixelSigma = min(max(footprint, 1e-5) * 0.52, 0.004);
    float variance = starSigma * starSigma + pixelSigma * pixelSigma;
    float psfNorm = (starSigma * starSigma) / variance;

    float3 total = 0.0;

    // Tier 1: 22 Concurrent radiant-perspective hairline shower meteors (+3.0 to -0.5 mag)
    // Strictly matched to CSRealStarsRadiance PSF & HDR range (~0.25..1.85 HDR) so width is a uniform 1px needle
    [loop] for (int k = 0; k < 22; k++)
    {
        float id = floor(clock) - (float)k;
        float stagger = CSMeteorRandom(id, 1.0) * 0.92;
        float age = (clock - id - stagger) / rate;
        float life = lerp(0.48, 1.25, CSMeteorRandom(id, 2.0));
        if (age <= 0.0 || age >= life) continue;

        float ageNorm = saturate(age / life);
        float azimuth = CSMeteorRandom(id, 3.0) * 2.0 * UNITY_PI;
        float3 tangent = cos(azimuth) * right + sin(azimuth) * up;

        float thetaStart = lerp(0.15, 1.14, CSMeteorRandom(id, 4.0));
        float fore = clamp(sin(thetaStart), 0.26, 1.0);
        float omega = lerp(0.32, 0.64, CSMeteorRandom(id, 7.0)) * fore;
        float thetaHead = thetaStart + age * omega;
        if (thetaHead > 1.60) continue;

        float segLen = lerp(0.055, 0.19, CSMeteorRandom(id, 5.0)) * fore
            * smoothstep(0.0, 0.22, ageNorm) * (1.0 - 0.25 * smoothstep(0.76, 1.0, ageNorm));
        float thetaTail = max(thetaHead - max(segLen, 0.008), 0.02);

        float3 P0 = cos(thetaTail) * radiant + sin(thetaTail) * tangent;
        float3 P1 = cos(thetaHead) * radiant + sin(thetaHead) * tangent;
        float3 mid = normalize(P0 + P1);
        if (dot(V, mid) < cos(segLen * 0.60 + 0.025)) continue;

        float3 seg = P1 - P0;
        float uRaw = dot(V - P0, seg) / max(dot(seg, seg), 1e-8);
        if (uRaw < -0.02 || uRaw > 1.02) continue;
        float h = saturate(uRaw);
        float3 closest = normalize(P0 + seg * h);
        float3 diff = V - closest;
        float d2 = dot(diff, diff);
        if (d2 > 14.0 * variance) continue;

        // Smooth C1 needle-tapered spindle at BOTH ends (derivative -> 0 at h=0 and h=1: zero blunt nose / zero cone!)
        float spindle = pow(h, 2.1) * pow(1.0 - h, 1.35) * 4.85;
        float timeEnv = smoothstep(0.0, 0.15, ageNorm) * (1.0 - smoothstep(0.68, 1.0, ageNorm));
        float needle = exp(-0.5 * d2 / variance) * psfNorm;

        float rMag = CSMeteorRandom(id, 6.0);
        float peakFlux = lerp(0.28, 1.45, rMag * rMag);
        float3 col = lerp(float3(0.80, 0.88, 1.00), float3(1.00, 0.97, 0.92), smoothstep(0.30, 0.82, h));
        total += col * (needle * spindle * timeEnv * peakFlux);
    }

    // Tier 2: 3 Bright Perseid/Geminid Meteors (-1.5 to -3.0 mag):
    // Uniform ~1.2px star-matched needle + whisper-faint (<0.035 HDR) atmospheric ionization sheen (zero white cone!)
    if (fireballRatio > 0.01)
    {
        float fRate = max(rate * 0.36, 0.05);
        float fClock = max(time, 0.0) * fRate + 11.58;
        float haloVar = variance * 9.0;
        [loop] for (int b = 0; b < 3; b++)
        {
            float bid = floor(fClock) - (float)b;
            if (CSMeteorRandom(bid + 503.0, 11.0) > saturate(fireballRatio * 1.45)) continue;

            float staggerB = CSMeteorRandom(bid + 503.0, 12.0) * 0.42;
            float ageB = (fClock - bid - staggerB) / fRate;
            float lifeB = lerp(0.62, 1.28, CSMeteorRandom(bid + 503.0, 13.0));
            if (ageB <= 0.0 || ageB >= lifeB * 1.60) continue;

            float azB = CSMeteorRandom(bid + 503.0, 14.0) * 2.0 * UNITY_PI;
            float3 tangB = cos(azB) * right + sin(azB) * up;
            float3 binormB = cross(radiant, tangB);

            float thetaStartB = lerp(0.24, 1.04, CSMeteorRandom(bid + 503.0, 15.0));
            float foreB = clamp(sin(thetaStartB), 0.28, 1.0);
            float activeAge = min(ageB, lifeB);
            float normB = saturate(ageB / lifeB);
            float thetaHeadB = thetaStartB + activeAge * 0.44 * foreB;
            if (thetaHeadB > 1.58) continue;

            float segLenB = lerp(0.12, 0.26, CSMeteorRandom(bid + 503.0, 16.0)) * foreB * smoothstep(0.0, 0.18, normB);
            float thetaTailB = max(thetaHeadB - max(segLenB, 0.012), 0.02);

            float3 P0 = cos(thetaTailB) * radiant + sin(thetaTailB) * tangB;
            float3 P1 = cos(thetaHeadB) * radiant + sin(thetaHeadB) * tangB;
            float3 mid = normalize(P0 + P1);
            if (dot(V, mid) < cos(segLenB * 0.60 + 0.035)) continue;

            float3 seg = P1 - P0;
            float uRaw = dot(V - P0, seg) / max(dot(seg, seg), 1e-8);
            if (uRaw < -0.03 || uRaw > 1.03) continue;
            float h = saturate(uRaw);
            float3 closest = normalize(P0 + seg * h);
            float3 diff = V - closest;
            float d2 = dot(diff, diff);

            if (ageB < lifeB && d2 < 16.0 * haloVar)
            {
                // Smooth C2 taper at both ends (zero blunt head, zero Gaussian-bloom cone!)
                float spindleCore = pow(h, 1.95) * pow(1.0 - h, 1.45) * 4.95;
                float interiorBell = pow(sin(UNITY_PI * h), 3.2);
                float actEnv = smoothstep(0.0, 0.12, normB) * (1.0 - smoothstep(0.74, 1.0, normB));

                float coreNeedle = exp(-0.5 * d2 / variance) * psfNorm * spindleCore * 2.15;
                float airyGlow = exp(-0.5 * d2 / haloVar) * psfNorm * interiorBell * 0.014;

                float3 wakeTint = float3(0.68, 0.90, 0.86);
                float3 peakTint = float3(1.00, 0.96, 0.89);
                float3 colCore = lerp(float3(0.86, 0.94, 0.96), float3(1.00, 0.98, 0.93), smoothstep(0.25, 0.72, h));
                float3 colGlow = lerp(wakeTint, peakTint, smoothstep(0.35, 0.78, h));

                total += (colCore * coreNeedle + colGlow * airyGlow) * actEnv;
            }

            // Whisper-faint post-burn ionization train after meteor extinguishes
            float afterFade = smoothstep(lifeB * 0.78, lifeB * 1.04, ageB) * (1.0 - smoothstep(lifeB * 1.12, lifeB * 1.60, ageB));
            if (afterFade > 0.001)
            {
                float postTime = max(ageB - lifeB * 0.78, 0.0);
                float drift = sin(h * 8.0 + bid * 2.7) * 0.0005 * postTime;
                float3 drifted = normalize(closest + binormB * drift);
                float3 wDiff = V - drifted;
                float wd2 = dot(wDiff, wDiff);
                float trainVar = variance * lerp(2.5, 6.5, saturate(postTime));
                if (wd2 < 12.0 * trainVar)
                {
                    float trainShape = pow(sin(UNITY_PI * h), 2.4);
                    float trainGlow = exp(-0.5 * wd2 / trainVar) * psfNorm * 0.045;
                    total += float3(0.68, 0.86, 0.84) * (trainGlow * trainShape * afterFade);
                }
            }
        }
    }

    return total * _Meteor.y
        * smoothstep(0.055, 0.145, -sun.y)
        * smoothstep(-0.01, 0.09, V.y);
}

float3 CSWeatherOptics(float3 view, float3 sun, float3 light, float heightKm, float footprint, float time)
{
    return CSRainbowOptics(view, sun, light, heightKm, footprint)
        + CSMeteorShowerOptics(view, sun, heightKm, footprint, time);
}
#endif
