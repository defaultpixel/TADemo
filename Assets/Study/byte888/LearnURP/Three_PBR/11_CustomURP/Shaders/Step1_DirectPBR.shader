







// 第一步：只有主光、没有阴影、没有环境光的最小 PBR。
// 目的：先单独验证 BRDF（D、V、F、Lambert 与 π 的约定）是否正确，再往上加东西。
Shader "Cookbook/Ch11/Step1_DirectPBR"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _perceptualRoughness ("Roughness", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            HLSLPROGRAM

            #pragma vertex Step1_Vertex
            #pragma fragment Step1_Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Metallic;
                half _perceptualRoughness;
            CBUFFER_END

            #include "../ShaderLibs/MyPBR_BRDF.hlsl"

            struct Attributes
            {
                float4 positionOS  : POSITION;
                float3 normalOS    : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : NORMAL;
            };

            Varyings Step1_Vertex(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionWS  = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS    = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Step1_Fragment(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light light = GetMainLight();

                MyMaterial material = MyInitMaterial(_BaseColor.rgb, _Metallic, _perceptualRoughness);
                float3 Fd, Fs;
                float NdotL;
                MyDirectBRDF(material, N, V, light.direction, Fd, Fs, NdotL);

                float3 Lout = (Fd + Fs) * PI * light.color * light.distanceAttenuation * NdotL;
                return half4(ClampExposed(Lout), 1);
            }

            ENDHLSL
        }
    }
}
