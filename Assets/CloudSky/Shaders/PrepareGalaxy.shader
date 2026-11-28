Shader "Hidden/CloudSky/PrepareGalaxy"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _Axis ("Filter Axis", Vector) = (0, 0, 0, 0)
        _Blur ("Smooth Reconstruction", Float) = 0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float2 _Axis;
            float _Blur;
            float4 frag(v2f_img input) : SV_Target
            {
                if (_Blur > 0.5)
                {
                    float3 total = 0.0;
                    float weightSum = 0.0;
                    [unroll] for (int tap = -2; tap <= 2; ++tap)
                    {
                        float weight = exp(-0.5 * tap * tap);
                        float2 uv = input.uv + _Axis * tap;
                        uv.x = frac(uv.x);
                        uv.y = saturate(uv.y);
                        total += tex2D(_MainTex, uv).rgb * weight;
                        weightSum += weight;
                    }
                    return float4(total / weightSum, 1);
                }
                float values[25];
                [loop] for (int i = 0; i < 25; ++i)
                {
                    float2 offset = float2(i % 5 - 2, i / 5 - 2);
                    float2 uv = input.uv + offset * _MainTex_TexelSize.xy;
                    uv.x = frac(uv.x);
                    uv.y = saturate(uv.y);
                    float3 color = tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb;
                    values[i] = dot(color, float3(0.2126, 0.7152, 0.0722));
                }
                // A local median suppresses compact positive outliers without
                // the broad plateaus produced by morphological reconstruction.
                [loop] for (int rank = 1; rank < 25; ++rank)
                {
                    float value = values[rank];
                    int position = rank;
                    [loop] while (position > 0)
                    {
                        if (values[position - 1] <= value) break;
                        values[position] = values[position - 1];
                        --position;
                    }
                    values[position] = value;
                }
                float3 center = tex2D(_MainTex, input.uv).rgb;
                float luminance = dot(center, float3(0.2126, 0.7152, 0.0722));
                return float4(center * min(1.0, values[12] / max(luminance, 1e-8)), 1);
            }
            ENDCG
        }
    }
}
