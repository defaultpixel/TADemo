Shader "GhostOf/Rec709 Display"
{
    // 最终 Canvas 显示材质。摄影棚相机中角色与 UI 先按编码值混合，最终显示时才做一次输出转换。
    Properties
    {
        [PerRendererData] _MainTex ("Studio buffer", 2D) = "black" {}
        [Toggle] _Data ("Display channel values directly", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Data;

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
                float3 encoded = saturate(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb);
                float3 linearColor = SRGBToLinear(encoded);

                // 输出目标会自动做 sRGB 编码。检查法线与遮罩时只抵消这次转换，保持原通道值。
                if (_Data > 0.5)
                    return float4(linearColor, 1);

                // 分段的 Rec.709 曲线。暗部使用线性段，亮部使用幂函数段。
                float3 signal = lerp(linearColor * 4.5, 1.099 * pow(max(0, linearColor), 0.45) - 0.099,
                                     step(0.018, linearColor));
                return float4(SRGBToLinear(saturate(signal)), 1);
            }
            ENDHLSL
        }
    }
}
