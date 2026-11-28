Shader "Hidden/CloudSky/SkyView"
{
    Properties
    {
        _AtmosphereTransmittanceLUT ("Transmittance", 2D) = "white" {}
        _AtmosphereMultipleScatteringLUT ("Multiple Scattering", 2D) = "black" {}
        _SpectralTransmittanceLUT ("Spectral Transmittance", 2D) = "white" {}
        _SpectralMultiScatteringLUT ("Spectral Multi Scattering", 2D) = "black" {}
        _AtmosphereModel ("Atmosphere Model", Float) = 0
        _AirDensity ("Air Density", Float) = 1
        _AerosolDensity ("Aerosol Density", Float) = 1
        _OzoneDensity ("Ozone Density", Float) = 1
        _AtmosphereParams ("Atmosphere Parameters", Vector) = (0.80, 0.972, 1.0, 0.0)
        _SunDirection ("Sun", Vector) = (0, 1, 0, 0)
        _GroundColor ("Ground", Color) = (0.12, 0.14, 0.16, 1)
        _ObserverHeightKm ("Observer Height", Float) = 0.2
        _Samples ("Samples", Float) = 40
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Includes/CloudSkyAtmosphere.cginc"
            float4 _SunDirection;
            float4 _GroundColor;
            float _ObserverHeightKm;
            float _Samples;

            float4 frag(v2f_img i) : SV_Target
            {
                float2 pixel = floor(saturate(i.uv) * float2(256.0, 128.0));
                pixel = min(pixel, float2(255.0, 127.0));
                float height = clamp(_ObserverHeightKm, 0.001, 99.0);
                float planetRadius = _AtmosphereModel > 0.5
                    ? CSSpectralPlanetRadius : CSAtmosPlanetRadius;
                float radius = planetRadius + height;
                float horizon = acos(-sqrt(height * (2.0 * planetRadius + height)) / radius);
                bool ground = pixel.y >= 64.0;
                float coordinate = (ground ? pixel.y - 64.0 : pixel.y) / 63.0;
                float zenith = ground
                    ? horizon + 1e-5 + (CSAtmosPi - horizon - 1e-5) * coordinate * coordinate
                    : (horizon - 1e-5) * (1.0 - (1.0 - coordinate) * (1.0 - coordinate));
                float3 sun = normalize(_SunDirection.xyz + float3(0.0, 1e-6, 0.0));
                float2 forward = length(sun.xz) > 1e-5 ? normalize(sun.xz) : float2(0.0, 1.0);
                float2 right = float2(forward.y, -forward.x);
                float azimuth = CSAtmosPi * pixel.x / 255.0;
                float2 horizontal = forward * cos(azimuth) + right * sin(azimuth);
                float3 direction = float3(horizontal.x * sin(zenith), cos(zenith),
                    horizontal.y * sin(zenith));
                float3 value = CloudSkyEvaluateAtmosphere(direction, sun, height,
                    (int)_Samples, _GroundColor.rgb);
                return float4(value, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
