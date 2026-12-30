Shader "Shediao/Studio Grade"
{
    // 相机的线性 HDR 结果由 Canvas 上的 RawImage 显示。先合并子像素样本，再在这里做锐化、泛光与调色。
    Properties
    {
        [PerRendererData] _MainTex ("Live HDR scene", 2D) = "black" {}
        [NoScaleOffset] _GradeLut ("Studio grade", 2D) = "white" {}
        [Toggle] _UnlitData ("Unlit fabric inspection", Float) = 0
        _Exposure ("Exposure (EV)", Range(-3, 3)) = 0
        _Bloom ("Soft glow", Range(0, 2)) = 1
        _Sharpness ("Detail", Range(0, 1)) = 0.14
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StudioGrade.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Exposure, _Bloom, _Sharpness, _UnlitData;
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

            float3 SampleScene(float2 uv, float lod)
            {
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, lod).rgb;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float3 scene = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;

                // 法线和遮罩的数值不应被锐化、曝光或调色改变。
                if (_UnlitData > 0.5)
                    return float4(scene, 1);

                // 直接复用相机的 mip 链。小数 LOD 在相邻两级间做三线性过滤。
                float3 fine = SampleScene(uv, 1.2);
                float3 glow = 0.0453 * SampleScene(uv, 2.78) + 0.0411 * SampleScene(uv, 4.48)
                            + 0.0170 * SampleScene(uv, 6.18) + 0.0208 * SampleScene(uv, 9.0);

                // 清晰层提取高频，模糊层近似多尺度泛光。限制增减幅度，避免绣线附近产生明显的亮边。
                float3 detail = clamp(scene - fine, -0.45 * scene, 0.45 * scene);
                float3 color = scene + detail * _Sharpness + _Bloom * 0.675 * glow;

                // EV 每增加 1 档，进入 LUT 的亮度翻倍。转回线性后交由最终 sRGB 目标编码。
                float3 display = StudioDisplay(color * exp2(_Exposure), uv);
                return float4(SRGBToLinear(display), 1);
            }
            ENDHLSL
        }
    }
}
