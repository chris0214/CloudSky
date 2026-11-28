Shader "CloudSky/BIRP/Baked Sky"
{
    Properties
    {
        [NoScaleOffset] _Tex ("HDR Sky", Cube) = "" {}
        _Exposure ("Exposure", Range(0.1, 4)) = 1
        [Toggle(_CLOUDSKY_TONEMAP)] _ToneMap ("Apply Sky Tone Mapping", Float) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ _CLOUDSKY_TONEMAP
            #include "UnityCG.cginc"
            samplerCUBE _Tex;
            float _Exposure;
            float _Rotation;
            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float angle = _Rotation * UNITY_PI / 180.0;
                float sine, cosine;
                sincos(angle, sine, cosine);
                float3 rotated = float3(cosine * v.vertex.x - sine * v.vertex.z,
                    v.vertex.y, sine * v.vertex.x + cosine * v.vertex.z);
                o.vertex = UnityObjectToClipPos(float4(rotated, 1.0));
                o.direction = v.vertex.xyz;
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 color = max(texCUBE(_Tex, normalize(i.direction)).rgb * _Exposure, 0.0);
            #if defined(_CLOUDSKY_TONEMAP)
                color = saturate((color * (2.51 * color + 0.03))
                    / (color * (2.43 * color + 0.59) + 0.14));
            #endif
            #if defined(UNITY_COLORSPACE_GAMMA)
                color = LinearToGammaSpace(color);
            #endif
                return float4(color, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
