Shader "GhostOf/Helmet Plume"
{
    // 白色盔缨、毛发与眉毛使用带透明裁剪的面片。和布料对照看高光方向如何由纤维控制。
    Properties
    {
        [MainTexture] _BaseMap ("Hair colour", 2D) = "white" {}
        _Coverage ("Strand coverage", 2D) = "white" {}
        _Flow ("Strand lines", 2D) = "gray" {}
        _Cut ("Coverage threshold", Range(0, 1)) = .38
        _Pearl ("Pearl white", Range(0, 1)) = 0
        [MainColor] _Dye ("Tint", Color) = (1, 1, 1, 1)
        _Glint ("Anisotropic glint", Range(0, 2)) = 1
        _Response ("Reference exposure and depth", 2D) = "black" {}
        _Transfer ("Reference influence", Range(0, 1)) = 1
        [HideInInspector] _Part ("Section", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Name "Horsehair"
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "GosakuStudio.hlsl"

            TEXTURE2D(_Coverage);
            TEXTURE2D(_Flow);

            CBUFFER_START(UnityPerMaterial)
                float4 _Dye;
                float _Cut, _Pearl, _Glint, _Transfer, _Part;
            CBUFFER_END

            // 半程向量垂直于发丝时最亮。指数 18 给宽高光，90 给窄亮线。
            float StrandHighlight(float3 halfWS, float3 strandWS)
            {
                float projection = dot(halfWS, strandWS);
                float sinSquared = saturate(1 - projection * projection);
                return pow(sinSquared, 18) * 0.20 + pow(sinSquared, 90) * 0.13;
            }

            float4 Fragment(PixelIn input, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float2 uv = input.uv;
                float coverage = READ(_Coverage, uv).r;
                float flow = READ(_Flow, uv).r;
                float4 baseSample = READ(_BaseMap, uv);
                clip(coverage - _Cut);

                // 沿副切线取发丝的基础方向。Flow 是单通道扰动，0.5 让发丝方向保持不变。
                float3 albedo = baseSample.rgb * LinearToSRGB(max(0, _Dye.rgb));
                float3 normalWS = normalize(input.normalWS) * IS_FRONT_VFACE(front, 1, -1);
                float3 strandWS = normalize(cross(normalWS, input.tangentWS.xyz) + normalWS * (flow - 0.5) * 0.27);
                float3 viewWS = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                float3 halfWS = SafeNormalize(viewWS + LightDirection());
                float highlight = StrandHighlight(halfWS, strandWS);

                // 深色毛发允许背面受光。_Pearl 将盔缨推向明亮的白色，同时增强丝状高光。
                float diffuse = 0.19 + 0.45 * abs(dot(normalWS, LightDirection())) + 0.22 * input.occlusion.y;
                float brightness = lerp(diffuse, 0.8 + 0.1 * saturate(dot(normalWS, LightDirection())), _Pearl);
                float3 lit = SRGBToLinear(saturate(albedo)) * brightness + highlight * lerp(0.11, 0.34, _Pearl) * _Glint;
                lit *= lerp(0.91, 1.05, flow) * lerp(0.84, 1, coverage) * LampColour()
                     * (_GosakuStudio > 0.5 ? _GosakuControl.x : 1);

                // 毛发的“表面参数”与甲片不同，RGB 依次为覆盖、流向扰动与环境可见度。
                float3 channels = float3(coverage, flow, input.occlusion.x);
                return FinishSurface(input, LinearToSRGB(saturate(lit)), albedo, normalWS, channels, _Transfer, _Part);
            }
            ENDHLSL
        }
    }
}
