Shader "Shediao/Stage"
{
    // 纸张、云纹、金轮与影子分层绘制。每张材质单独指定颜色混合因子，Zero One 保留目标 Alpha。
    Properties
    {
        [MainTexture][NoScaleOffset] _MainTex ("Layer (sqrt HDR, coverage)", 2D) = "white" {}
        _Range ("Radiance range", Float) = 1
        [MainColor] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _Src ("Source blend", Float) = 1
        [HideInInspector] _Dst ("Destination blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend [_Src] [_Dst], Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Range;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // 烘焙时把归一化的 HDR 颜色开方后存储。平方还原能给暗部留出更多量化级别。
                float4 layer = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float3 radiance = layer.rgb * layer.rgb * _Range * _Color.rgb;
                return float4(radiance, layer.a) * _Color.a;
            }
            ENDHLSL
        }
    }
}
