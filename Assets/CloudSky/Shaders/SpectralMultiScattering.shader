Shader "Hidden/CloudSky/SpectralMultiScattering"
{
    Properties
    {
        _SpectralTransmittanceLUT ("Spectral Transmittance", 2D) = "white" {}
        _AirDensity ("Air Density", Float) = 1
        _AerosolDensity ("Aerosol Density", Float) = 1
        _OzoneDensity ("Ozone Density", Float) = 1
        _AtmosphereParams ("Atmosphere Parameters", Vector) = (0.80, 0.972, 1.0, 0.0)
        _GroundColor ("Ground Albedo", Color) = (0.12, 0.14, 0.16, 1)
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
            #include "Includes/SpectralAtmosphere.cginc"

            float4 _GroundColor;

            float4 frag(v2f_img i) : SV_Target
            {
                float2 pixel = min(floor(saturate(i.uv) * float2(64.0, 64.0)),
                    float2(63.0, 63.0));
                float sunCosine = CSSpectralMultiScatteringUToSunCosine(pixel.x / 63.0);
                float coordinate = pixel.y / 63.0;
                float heightKm = clamp(100.0 * coordinate * coordinate, 0.001, 99.999);
                return CSSpectralIntegrateMultiScattering(heightKm, sunCosine, _GroundColor.rgb);
            }
            ENDCG
        }
    }
    Fallback Off
}
