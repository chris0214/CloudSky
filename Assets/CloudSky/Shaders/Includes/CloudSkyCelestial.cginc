#ifndef CLOUDSKY_CELESTIAL_INCLUDED
#define CLOUDSKY_CELESTIAL_INCLUDED

#if defined(SHADER_API_D3D11)
Texture2D _MoonAlbedoTex;
#else
sampler2D _MoonAlbedoTex;
#endif
CS_DECLARE_SKY_LUT(_MoonSkyViewLUT);
float4 _MoonSkyViewLUT_TexelSize;
float4 _MoonDirection;
float4 _MoonSunDirection;
float4 _MoonColor;
float _MoonEnabled;
float _MoonIntensity;
float _MoonPhaseBrightness;
float _MoonDiskIntensity;
float _MoonAngularRadius;
float _MoonRotation;
float _MoonSkyViewValid;

float3 CSMoonSky(float3 direction, float3 moonDirection, float heightKm,
                 int samples, float3 groundAlbedo)
{
#if !defined(_CLOUDSKY_DYNAMIC_SKY)
    if (_MoonSkyViewValid > 0.5)
    {
        // Both source views use the same horizon layout and 256x128 generator.
        float2 uv = CSAtmosSkyViewUV(normalize(direction), moonDirection);
        return CS_SAMPLE_SKY_LUT(_MoonSkyViewLUT, CSAtmosTexelUV(uv, _MoonSkyViewLUT_TexelSize)).rgb;
    }
#endif
    return CloudSkyEvaluateAtmosphere(direction, moonDirection, heightKm, samples, groundAlbedo);
}

float CSMoonReflectance(float incidentCosine, float viewingCosine, float phaseAngle)
{
    float mu0 = max(incidentCosine, 0.0);
    float mu = max(viewingCosine, 0.0);
    if (mu0 <= 0.0 || mu <= 0.0)
        return 0.0;

    // Jensen et al. 2001, Eqs. 2-4, normalized to the full-moon disk response.
    // This model already includes the incident cosine; do not apply it twice.
    float backscatter = 1.0;
    if (phaseAngle < 0.5 * CSAtmosPi)
    {
        float x = 0.6 / max(tan(phaseAngle), 1e-5);
        float attenuation = exp(-x);
        float integral = x < 0.001
            ? 1.0 - 0.5 * x + x * x / 6.0
            : (1.0 - attenuation) / x;
        backscatter = 2.0 - 0.5 * integral * (3.0 - attenuation);
    }
    float cosine = cos(phaseAngle);
    float phase = (sin(phaseAngle) + (CSAtmosPi - phaseAngle) * cosine) / CSAtmosPi
                + 0.1 * (1.0 - 0.5 * cosine) * (1.0 - 0.5 * cosine);
    return 2.0 * mu0 / max(mu0 + mu, 1e-5) * backscatter * phase / 2.05;
}

float CSMoonOcclusion(float3 direction, float3 moonDirection, float rayFootprint = 0.0015)
{
    float3 referenceUp = abs(moonDirection.y) < 0.999
        ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
    float3 right = normalize(cross(referenceUp, moonDirection));
    float3 up = cross(moonDirection, right);
    float radius = sin(clamp(_MoonAngularRadius, 0.01, 5.0) * (CSAtmosPi / 180.0));
    float projectedRadius = length(float2(dot(direction, right), dot(direction, up))) / radius;
    float edgeWidth = max(rayFootprint / max(radius, 1e-5), 0.0001);
    return dot(direction, moonDirection) > 0.0
        ? 1.0 - smoothstep(1.0 - edgeWidth, 1.0 + edgeWidth, projectedRadius) : 0.0;
}

float3 CSMoonDisk(float3 direction, float3 moonDirection, float heightKm)
{
    float3 referenceUp = abs(moonDirection.y) < 0.999
        ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
    float3 right = normalize(cross(referenceUp, moonDirection));
    float3 up = cross(moonDirection, right);
    float radius = sin(clamp(_MoonAngularRadius, 0.01, 5.0) * (CSAtmosPi / 180.0));
    float2 transverse = float2(dot(direction, right), dot(direction, up));
    float projectedRadius = length(transverse) / radius;
    float edgeWidth = max(fwidth(projectedRadius), 0.0001);
    float disk = 1.0 - smoothstep(1.0 - edgeWidth, 1.0 + edgeWidth, projectedRadius);
    float facing = dot(direction, moonDirection);
    if (disk <= 0.0 || facing <= 0.0)
        return 0.0;

    // A ray/sphere intersection retains the correct limb even for enlarged art moons.
    float transverseSquared = dot(transverse, transverse);
    float root = sqrt(max(radius * radius - transverseSquared, 0.0));
    float distance = facing - root;
    float2 tangentNormal = transverse * distance / radius;
    float nearNormal = (transverseSquared + facing * root) / radius;
    float3 localNormal = normalize(float3(tangentNormal, nearNormal));
    float3 normal = localNormal.x * right + localNormal.y * up - localNormal.z * moonDirection;
    float3 surfaceSun = normalize(_MoonSunDirection.xyz + float3(0.0, 1e-6, 0.0));
    float phaseAngle = acos(clamp(dot(-moonDirection, surfaceSun), -1.0, 1.0));
    float reflectance = CSMoonReflectance(dot(normal, surfaceSun),
                                         dot(normal, -direction), phaseAngle);

    float rotation = _MoonRotation * (CSAtmosPi / 180.0);
    float2 rotated = float2(localNormal.x * cos(rotation) + localNormal.y * sin(rotation),
                            localNormal.y * cos(rotation) - localNormal.x * sin(rotation));
    float2 uv = float2(0.5 + atan2(rotated.x, localNormal.z) / (2.0 * CSAtmosPi),
                      0.5 + asin(clamp(rotated.y, -1.0, 1.0)) / CSAtmosPi);
    float moonMip = clamp(log2(max(edgeWidth * 256.0, 1.0)), 0.0, 6.0);
#if defined(SHADER_API_D3D11)
    float3 albedo = _MoonAlbedoTex.SampleLevel(cloudSky_Linear_Clamp_sampler, saturate(uv), moonMip).rgb;
#else
    float3 albedo = tex2Dlod(_MoonAlbedoTex, float4(saturate(uv), 0.0, moonMip)).rgb;
#endif
    return albedo * reflectance * disk * max(_MoonDiskIntensity, 0.0) * _MoonColor.rgb
         * CloudSkySunTransmittance(heightKm, direction.y);
}

#endif
