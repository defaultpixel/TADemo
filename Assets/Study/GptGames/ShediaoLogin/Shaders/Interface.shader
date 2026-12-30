Shader "Shediao/Interface"
{
    // 纸面上的字形和图标使用非预乘 Alpha。通过背景亮度近似原画面中墨迹的视觉浓淡。
    Properties
    {
        [PerRendererData] _MainTex ("Sprite or glyph atlas", 2D) = "white" {}
        [NoScaleOffset] _Studio ("Scene beneath artwork", 2D) = "black" {}
        [NoScaleOffset] _GradeLut ("Display grade", 2D) = "white" {}
        [Toggle] _UseStudio ("Account for underlying scene", Float) = 0
        _Text ("Use alpha only", Float) = 0
        _BlendCorrection ("Display blend compensation", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StudioGrade.hlsl"

            TEXTURE2D(_Studio);
            SAMPLER(sampler_Studio);
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Text, _BlendCorrection, _UseStudio;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 tint : COLOR)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = uv;
                output.color = half4(SRGBToLinear(tint.rgb), tint.a);
                return output;
            }

            // 片元阶段的 SV_POSITION.xy 已是像素坐标。去掉 CanvasScaler 的留边再读取相机图像。
            float EstimatePaperLuminance(float2 pixelPosition)
            {
                float2 uv = pixelPosition / _ScreenParams.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1 - uv.y;
                #endif
                float aspect = (_ScreenParams.x * 2035) / (_ScreenParams.y * 3840);
                uv = (uv - 0.5) * max(1, float2(aspect, rcp(aspect))) + 0.5;

                float3 scene = SAMPLE_TEXTURE2D_LOD(_Studio, sampler_Studio, uv, 0).rgb;
                float3 bloom = SAMPLE_TEXTURE2D_LOD(_Studio, sampler_Studio, uv, 5).rgb;
                return Luminance(StudioDisplay(scene + bloom * 0.08, uv));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // 字形只取图集的 A 通道，颜色来自顶点。普通图标额外乘上图集的 RGB。
                half4 artwork = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float3 color = lerp(artwork.rgb, 1, _Text) * input.color.rgb;
                float alpha = artwork.a * input.color.a;

                // 希望线性混合后的观感接近原始显示空间混合。用平方近似解码，反解所需的 Alpha。
                float ink = Luminance(LinearToSRGB(color));
                float paper = 0.82;
                if (_UseStudio > 0)
                    paper = EstimatePaperLuminance(input.positionCS.xy);
                float contrast = paper - ink;
                float corrected = alpha * (2 * paper - alpha * contrast) / max(0.001, paper + ink);
                return float4(color, saturate(lerp(alpha, corrected, _BlendCorrection)));
            }
            ENDHLSL
        }
    }
}
