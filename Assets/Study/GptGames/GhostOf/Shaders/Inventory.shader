Shader "GhostOf/Inventory Ink"
{
    // 装备界面的墨迹、图标和文字按预乘 Alpha 合成。颜色已乘过覆盖率，混合时源因子使用 One。
    Properties
    {
        _MainTex ("Premultiplied ink", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _GosakuStudio;
            float _GosakuMode;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                // 捕获图层以左上角为原点。此处只翻转一次 V。
                output.uv = float2(uv.x, 1 - uv.y);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // 只在专用相机的原机位和实时光照模式合成 UI，保留各通道的原始显示值。
                if (_GosakuStudio < 0.5 || _GosakuMode > 1.5) discard;
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
            }
            ENDHLSL
        }
    }
}
