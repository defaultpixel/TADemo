Shader "MiniMax/PBR/StudioSky"
{
    Properties
    {
        // 只影响可见背景的亮度；环境烘焙始终使用 1.0 的原始辐亮度
        _Intensity("Background Intensity", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "StudioSky"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MiniMaxPBR_EnvSky.hlsl"

            float _Intensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.dirWS = positionWS - GetCameraPositionWS();

                // 天空盒画在远裁剪面上
                float4 positionCS = TransformObjectToHClip(input.positionOS.xyz);
                #if UNITY_REVERSED_Z
                    positionCS.z = 0.0;
                #else
                    positionCS.z = positionCS.w * 0.999999;
                #endif
                output.positionCS = positionCS;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return float4(MiniMaxPBR_StudioSky(input.dirWS) * _Intensity, 1.0);
            }
            ENDHLSL
        }
    }
}
