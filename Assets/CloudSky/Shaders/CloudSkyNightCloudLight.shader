Shader "Hidden/CloudSky/NightCloudLight"
{
    Properties
    {
        [HideInInspector] _MainTex ("Incident Radiance", 2D) = "black" {}
        [HideInInspector] _AuroraRampTex ("Aurora Ramp", 2D) = "white" {}
        [HideInInspector] _AtmosphereTransmittanceLUT ("Transmittance", 2D) = "white" {}
        [HideInInspector] _SpectralTransmittanceLUT ("Spectral Transmittance", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Includes/CloudSkyAtmosphere.cginc"
        #include "Includes/CloudSkyNight.cginc"
        sampler2D _MainTex;
        float _CloudTime;
        float2 _CloudLightHeights;
        float _AuroraCloudIntensity;
        float _AirglowCloudIntensity;

        float3 CSCloudLightDirection(float2 cell)
        {
            float mu = (cell.y + 0.5) / 32.0;
            float phi = (cell.x + 0.5) * (2.0 * CSAtmosPi / 64.0);
            float horizontal = sqrt(max(1.0 - mu * mu, 0.0));
            return float3(sin(phi) * horizontal, mu, cos(phi) * horizontal);
        }

        float4 Incident(v2f_img i) : SV_Target
        {
            float2 cell = min(floor(saturate(i.uv) * 64.0), 63.0);
            float layer = step(32.0, cell.y);
            cell.y -= layer * 32.0;
            float3 direction = CSCloudLightDirection(cell);
            float height = lerp(_CloudLightHeights.x, _CloudLightHeights.y, layer);
            float3 emission = CSNightAirglow(height, direction) * max(_AirglowCloudIntensity, 0.0);
            #if defined(_CLOUDSKY_NIGHT_AURORA_INCIDENT)
            float time = _CloudTime >= 0.0 ? _CloudTime : _Time.y;
            float horizontal = sqrt(max(1.0 - direction.y * direction.y, 0.001));
            float footprint = max(2.0 * CSAtmosPi * horizontal / 64.0,
                (1.0 / 32.0) / horizontal);
            emission += CSNightAurora(height, direction, footprint, time)
                * max(_AuroraCloudIntensity, 0.0);
            #endif
            return float4(max(emission, 0.0), 1.0);
        }

        float4 Project(v2f_img i) : SV_Target
        {
            int coefficient = min((int)(saturate(i.uv.x) * 4.0), 3);
            int layer = min((int)(saturate(i.uv.y) * 2.0), 1);
            float3 sum = 0.0;
            [loop] for (int y = 0; y < 32; ++y)
            {
                [loop] for (int x = 0; x < 64; ++x)
                {
                    float3 direction = CSCloudLightDirection(float2(x, y));
                    float weight = 1.0;
                    if (coefficient == 1) weight = direction.x;
                    if (coefficient == 2) weight = direction.y;
                    if (coefficient == 3) weight = direction.z;
                    float2 uv = float2((x + 0.5) / 64.0, (y + layer * 32 + 0.5) / 64.0);
                    sum += tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb * weight;
                }
            }
            return float4(sum / 2048.0, 1.0);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment Incident
            #pragma multi_compile_local _ _CLOUDSKY_NIGHT_AURORA_INCIDENT
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment Project
            ENDCG
        }
    }
    Fallback Off
}
