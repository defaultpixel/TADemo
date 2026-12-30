Shader "Shediao/Stage"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _MainTex("Layer (sqrt HDR, coverage)",2D)="white"{}
        _Range("Radiance range",Float)=1
        [MainColor] _Color("Tint",Color)=(1,1,1,1)
        [HideInInspector] _Src("Source blend",Float)=1
        [HideInInspector] _Dst("Destination blend",Float)=10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend [_Src] [_Dst], Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Range;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float4 s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return float4(s.rgb * s.rgb * _Range * _Color.rgb, s.a) * _Color.a;
            }
            ENDHLSL
        }
    }
}
