Shader "Hidden/CloudSky/SpectralTransmittance"
{
    Properties
    {
        _AirDensity ("Air Density", Float) = 1
        _AerosolDensity ("Aerosol Density", Float) = 1
        _OzoneDensity ("Ozone Density", Float) = 1
        _AtmosphereParams ("Atmosphere Parameters", Vector) = (0.80, 0.972, 1.0, 0.0)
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

            float4 frag(v2f_img i) : SV_Target
            {
                float2 pixel = min(floor(saturate(i.uv) * float2(256.0, 128.0)),
                    float2(255.0, 127.0));
                float heightKm;
                float cosine;
                CSSpectralUvToTransmittanceParams(pixel / float2(255.0, 127.0), heightKm, cosine);
                return CSSpectralIntegrateTransmittanceUnoccluded(heightKm, cosine, 64);
            }
            ENDCG
        }
    }
    Fallback Off
}
