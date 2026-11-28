Shader "CloudSky/BIRP/Ground Shadow Receiver"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _GroundShadowMap ("Cloud Sun Transmittance", 2D) = "white" {}
        _GroundShadowBounds ("Map Origin XZ and Size", Vector) = (0,0,1,1)
        _GroundShadowStrength ("Ground Cloud Shadow Strength", Range(0,1)) = 1
        _FogColor ("Distance Haze", Color) = (0.35,0.41,0.49,1)
        _HazeDensity ("Distance Haze Density", Float) = 0.000045
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                fixed4 color : COLOR;
                SHADOW_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _GroundShadowMap;
            float4 _GroundShadowBounds;
            half _GroundShadowStrength;
            half4 _Color;
            half4 _FogColor;
            float _HazeDensity;

            float GroundCell(float2 cell)
            {
                float3 hash = frac(float3(cell.xyx) * 0.1031);
                hash += dot(hash, hash.yzx + 33.33);
                return frac((hash.x + hash.y) * hash.z);
            }

            half GroundDetail(float2 p)
            {
                float2 cell = floor(p);
                float2 blend = frac(p);
                blend = blend * blend * (3.0 - 2.0 * blend);
                float a = lerp(GroundCell(cell), GroundCell(cell + float2(1, 0)), blend.x);
                float b = lerp(GroundCell(cell + float2(0, 1)), GroundCell(cell + 1.0), blend.x);
                float filterWeight = 1.0 - smoothstep(0.3, 1.0, length(fwidth(p)));
                return (lerp(a, b, blend.y) - 0.5) * filterWeight;
            }

            Varyings vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                TRANSFER_SHADOW(o);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = (input.world.xz - _GroundShadowBounds.xy) / max(_GroundShadowBounds.zw, 1e-4);
                float2 border = min(uv, 1.0 - uv);
                half mapWeight = smoothstep(0.0, 0.015, min(border.x, border.y));
                half directTransmission = lerp(1.0, tex2D(_GroundShadowMap, saturate(uv)).r,
                    _GroundShadowStrength * mapWeight);
                half3 normal = normalize(input.normal);
                half3 light = normalize(UnityWorldSpaceLightDir(input.world));
                UNITY_LIGHT_ATTENUATION(attenuation, input, input.world);
                half3 direct = _LightColor0.rgb * (saturate(dot(normal, light)) * attenuation * directTransmission);
                half3 ambient = max(ShadeSH9(half4(normal, 1.0)), 0.0);
                half groundDetail = 1.0 + 0.34 * GroundDetail(input.world.xz * 0.10)
                    + 0.24 * GroundDetail(input.world.xz * 1.2);
                half3 color = _Color.rgb * input.color.rgb * groundDetail * (ambient + direct);
                half haze = 1.0 - exp(-distance(_WorldSpaceCameraPos, input.world) * _HazeDensity);
                return half4(lerp(color, _FogColor.rgb, haze), 1.0);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback Off
}
