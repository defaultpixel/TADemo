Shader "GhostOf/Maple Carpet"
{
    // 两种显示方式都保留叶片轮廓和深度写入，让靴子能够被枫叶正确遮挡。
    // 按 M 可比较实时光照和原机位地面细节。
    Properties
    {
        [MainTexture] _BaseMap ("Maple colour and cutout", 2D) = "white" {}
        _Bump ("Normal, specular, roughness", 2D) = "gray" {}
        _Surface ("Translucency", 2D) = "gray" {}
        _Ground ("Contact and depth of field", 2D) = "gray" {}
        _Detail ("Leaf detail", 2D) = "gray" {}
        _Cut ("Cutout", Range(0, 1)) = .42
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+8" }
        Pass
        {
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Frag
            #include "GosakuStudio.hlsl"

            TEXTURE2D(_Bump);
            TEXTURE2D(_Surface);
            TEXTURE2D(_Ground);
            SAMPLER(sampler_Ground);
            TEXTURE2D(_Detail);

            CBUFFER_START(UnityPerMaterial)
                float _Cut;
            CBUFFER_END

            float3 ShadeLeaf(PixelIn input, float3 baseColor, FRONT_FACE_TYPE front)
            {
                // RG 与盔甲共用法线编码，B 控制高光。背面受光时额外加入透射颜色。
                float4 packed = READ(_Bump, input.uv);
                float3 normalWS = FrameNormal(input, UnpackRelief(packed.xy, 1), IS_FRONT_VFACE(front, 1, -1));
                float3 viewWS = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                float NdotL = saturate(dot(normalWS, LightDirection()));
                float3 lit = SRGBToLinear(baseColor) * (0.33 + NdotL * 1.1);
                lit += READ(_Surface, input.uv).rgb * 0.015 * saturate(-dot(normalWS, LightDirection()));
                lit += pow(saturate(dot(normalWS, SafeNormalize(viewWS + LightDirection()))), 24) * 0.25 * packed.b;
                return LinearToSRGB(saturate(lit));
            }

            float4 Frag(PixelIn input, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                if (_GosakuMode >= 1.5) discard;
                float4 leaf = READ(_BaseMap, input.uv);
                clip(leaf.a - _Cut);

                float3 natural = ShadeLeaf(input, leaf.rgb, front);
                if (_GosakuStudio < 0.5 || _GosakuRawMaples > 0.5)
                    return float4(Display(natural), 1);

                // 匹配原帧时保留景深和接触阴影。采样范围需和 AutumnStudio 的底部过渡带一致。
                float2 uv = OriginalPixel(input.capture) / float2(3840, 2160);
                float3 ground = SAMPLE_TEXTURE2D(_Ground, sampler_Ground, uv).rgb;
                float detailV = (uv.y * 2160 - 1468) / 692;
                float3 detail = SAMPLE_TEXTURE2D(_Detail, sampler_Ground, float2(uv.x, detailV)).rgb;
                return float4(lerp(ground, detail, saturate(detailV * 70)), 1);
            }
            ENDHLSL
        }
    }
}
