// 案例 5.3 Wrap Lighting：让光“绕过”明暗交界线，可选能量守恒和交界线染色
// 次表面散射的粗略近似
Shader "Cookbook/Ch05/WrapLighting"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (0.85, 0.5, 0.25, 1)
        _Wrap("Wrap", Range(0, 1)) = 0.5
        [Toggle(_WRAP_ENERGY_CONSERVING)] _EnergyConserving("Energy Conserving", Float) = 0
        _TerminatorTint("Terminator Tint", Color) = (0, 0, 0, 1)
        _AmbientStrength("Ambient Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half  _Wrap;
            half4 _TerminatorTint;
            half  _AmbientStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _WRAP_ENERGY_CONSERVING
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half WrapDiffuse(half NdotL, half w)
            {
            #if defined(_WRAP_ENERGY_CONSERVING)
                // 分母 (1+w)^2：被照亮的范围变大了，峰值相应压低，总能量与 Lambert 相同
                return saturate((NdotL + w) / ((1 + w) * (1 + w)));
            #else
                // 经典写法：w = 0 时退化为 Lambert，w = 1 时等价于未平方的 Half-Lambert
                return saturate((NdotL + w) / (1 + w));
            #endif
            }

            // 可选：由 MaterialPropertyBlock 覆盖主光方向，用于多排不同光照角度对比（默认 0 使用场景主光）
            float _UseCustomLightDir;
            float4 _CustomLightDir;

            half4 frag(Varyings input) : SV_Target
            {
                half3 N = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                half3 radiance = mainLight.color * mainLight.distanceAttenuation;
                half3 L = (_UseCustomLightDir > 0.5) ? normalize(_CustomLightDir.xyz) : mainLight.direction;

                half NdotL = dot(N, L);
                half wrap = WrapDiffuse(NdotL, _Wrap);

                // 交界线染色：只在“Wrap 有、Lambert 没有”的那一圈加颜色，模拟光在皮下散射后带出的红色
                half scatter = saturate(wrap - saturate(NdotL));
                half3 diffuse = _BaseColor.rgb * radiance * wrap
                              + _TerminatorTint.rgb * radiance * scatter;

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
