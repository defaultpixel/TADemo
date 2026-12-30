Shader "GhostOf/Autumn Studio"
{
    // 摄影棚背景不写深度。相机保持同一光心，特写改变旋转和视角，按世界方向反投到原帧。
    Properties
    {
        _Background ("Defocused set", 2D) = "gray" {}
        _Bare ("Empty set", 2D) = "gray" {}
        _Detail ("Focused leaf carpet", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "GosakuStudio.hlsl"

            TEXTURE2D(_Background);
            SAMPLER(sampler_Background);
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);
            TEXTURE2D(_Bare);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.positionWS = TransformObjectToWorld(positionOS);
                return output;
            }

            float2 BackgroundUV(float3 positionWS)
            {
                // 用原相机俯仰角还原竖轴与前轴，再按水平、垂直视场缩放。
                float3 ray = positionWS - _WorldSpaceCameraPos;
                float2 upright = float2(0.9998195, 0.01899885);
                float forwardDepth = dot(ray.yz, float2(-upright.y, upright.x));
                float2 projected = float2(1.36293227 * ray.x, -2.42299152 * dot(ray.yz, upright));
                return saturate(0.5 + projected / max(0.01, forwardDepth));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // 深度与编号通道用 0 表示背景，材质检查使用中性灰底。
                if (_GosakuMode >= 5.5 && _GosakuMode < 6.5) return 0;
                if (_GosakuMode >= 1.5) return float4(0.19, 0.205, 0.235, 1);

                float2 uv = BackgroundUV(input.positionWS);
                float3 background = SAMPLE_TEXTURE2D(_Background, sampler_Background, uv).rgb;

                // 与 Maples 共享同一条过渡带，原图底部 692 行有额外的清晰落叶细节。
                float detailV = (uv.y * 2160 - 1468) / 692;
                float3 detail = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, float2(uv.x, detailV)).rgb;
                background = lerp(background, detail, saturate(detailV * 70));

                // 按 M 直接看三维枫叶时使用无叶底图，避免在同一位置画两次落叶。
                if (_GosakuRawMaples > 0.5)
                    background = SAMPLE_TEXTURE2D(_Bare, sampler_Background, uv).rgb;
                return float4(Display(background), 1);
            }
            ENDHLSL
        }
    }
}
