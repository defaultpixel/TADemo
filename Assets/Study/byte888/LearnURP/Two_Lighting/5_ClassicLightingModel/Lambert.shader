









Shader "Cookbook/Ch05/Lambert"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _AmbientStrength("Ambient Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _AmbientStrength;
        CBUFFER_END

        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                // 法线要用“逆转置矩阵”变换，TransformObjectToWorldNormal 已经处理了非等比缩放
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            // 可选：由 MaterialPropertyBlock 覆盖主光方向，用于多排不同光照角度对比（默认 0 使用场景主光）
            float _UseCustomLightDir;
            float4 _CustomLightDir;

            half4 frag(Varyings input) : SV_Target
            {
                // 插值后的法线长度不再是 1，必须重新归一化
                half3 N = normalize(input.normalWS);

                Light mainLight = GetMainLight();
                // direction 指向光源; color 已经乘过 Intensity，是线性空间的 HDR 值
                half3 radiance = mainLight.color * mainLight.distanceAttenuation;
                half3 L = (_UseCustomLightDir > 0.5) ? normalize(_CustomLightDir.xyz) : mainLight.direction;

                // 余弦定律：背光面 N·L < 0，必须截断到 0，否则会“吸收”别的光
                half NdotL = saturate(dot(N, L));
                half3 diffuse = _BaseColor.rgb * radiance * NdotL;

                // 环境光：来自天空的球谐光照，第 8 章细讲。没有它，背光面会是纯黑
                half3 ambient = _BaseColor.rgb * SampleSH(N) * _AmbientStrength;

                return half4(diffuse + ambient, 1);
            }

            ENDHLSL
        }

        // 手写 ShadowCaster：让物体向主光/点光阴影贴图写入深度（不复用 Unity 自带的 ShadowCasterPass.hlsl）
        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            // 仅使用 URP 提供的 ApplyShadowBias 工具函数
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // URP 在渲染阴影贴图时设置的全局光照参数
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                // 点光/聚光阴影使用光源位置指向顶点的方向，方向光直接使用全局 _LightDirection
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                // 应用阴影偏移，减少自阴影条纹（shadow acne）
                positionWS = ApplyShadowBias(positionWS, normalWS, lightDirectionWS);
                float4 positionHCS = TransformWorldToHClip(positionWS);

                // 钳制到近裁剪面，避免方向光阴影贴图近平面之外的三角形被裁剪丢阴影
                #if UNITY_REVERSED_Z
                    positionHCS.z = min(positionHCS.z, positionHCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionHCS.z = max(positionHCS.z, positionHCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif

                output.positionHCS = positionHCS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 当前 Lambert 为纯色不透明材质，无需 Alpha Clip，直接写深度即可
                return 0;
            }

            ENDHLSL
        }

        // 手写 DepthOnly：供 URP 深度预通道 / _CameraDepthTexture 使用（不复用 Unity 自带的 DepthOnlyPass.hlsl）
        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return 0;
            }

            ENDHLSL
        }

    }
}














