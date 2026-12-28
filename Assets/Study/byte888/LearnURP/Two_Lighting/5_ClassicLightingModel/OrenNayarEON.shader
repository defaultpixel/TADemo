// 案例 5.4 Energy-Preserving Oren-Nayar (EON)：能量守恒版粗糙漫反射
// 参考 Portsmouth, Kutz, Hill (2025) "EON: A Practical Energy-Preserving Rough Diffuse BRDF" (arXiv:2410.18026v2)
// 相比经典 Oren-Nayar 补齐了多次散射补偿项，避免高粗糙度下能量丢失和暗边环带
Shader "Cookbook/Ch05/OrenNayarEON"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Roughness("Roughness (0 = Lambert, 1 = 最粗糙)", Range(0, 1)) = 0.85
        [Toggle(_EON_EXACT)] _ExactAlbedo("Exact Albedo (关闭 = 快速多项式近似)", Float) = 0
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
            half  _Roughness;
            half  _AmbientStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _EON_EXACT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            static const float CONSTANT1_FON = 0.5 - 2.0 / (3.0 * PI);
            static const float CONSTANT2_FON = 2.0 / 3.0 - 28.0 / (15.0 * PI);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            // Fujii Oren-Nayar (FON) 精确方向反照率
            float E_FON_exact(float mu, float r)
            {
                float AF = 1.0 / (1.0 + CONSTANT1_FON * r);
                float BF = r * AF;
                float muSafe = max(mu, 1e-5);
                float si = sqrt(saturate(1.0 - mu * mu));
                float G = si * (acos(clamp(mu, -1.0, 1.0)) - si * mu)
                        + (2.0 / 3.0) * ((si / muSafe) * (1.0 - si * si * si) - si);
                return AF + (BF / PI) * G;
            }

            // FON 方向反照率快速多项式近似（与论文 GLSL mat2 列主序逐元素等价）
            float E_FON_approx(float mu, float r)
            {
                float mucomp = 1.0 - mu;
                float mucomp2 = mucomp * mucomp;
                float g0 = 0.0571085289 * mucomp + 0.491881867 * mucomp2;
                float g1 = -0.332181442 * mucomp + 0.0714429953 * mucomp2;
                float GoverPi = g0 + g1 * mucomp2;
                return (1.0 + r * GoverPi) / (1.0 + CONSTANT1_FON * r);
            }

            // 计算 EON BRDF（返回值乘了 PI，以与本目录省略 1/PI 的 Lambert 亮度直接对齐）
            float3 EvalEON_TimesPi(float3 rho, float r, float3 N, float3 L, float3 V)
            {
                float mu_i = saturate(dot(N, L));
                float mu_o = saturate(dot(N, V));

                // 与论文局部空间等价：dot(wi, wo) - wi.z * wo.z
                float s = dot(L, V) - mu_i * mu_o;
                float sovertF = (s > 0.0) ? (s / max(max(mu_i, mu_o), 1e-5)) : s;

                float AF = 1.0 / (1.0 + CONSTANT1_FON * r);
                // 单次散射项 (乘 PI 后)
                float3 f_ss = rho * AF * (1.0 + r * sovertF);

            #if defined(_EON_EXACT)
                float EFo = E_FON_exact(mu_o, r);
                float EFi = E_FON_exact(mu_i, r);
            #else
                float EFo = E_FON_approx(mu_o, r);
                float EFi = E_FON_approx(mu_i, r);
            #endif
                float avgEF = AF * (1.0 + CONSTANT2_FON * r);

                // 多次散射能量补偿项（通过白炉测试，保证能量守恒）
                float3 rho_ms = (rho * rho) * avgEF / max(1e-5, 1.0 - rho * (1.0 - avgEF));
                const float eps = 1e-7;
                float3 f_ms = rho_ms * max(eps, 1.0 - EFo) * max(eps, 1.0 - EFi) / max(eps, 1.0 - avgEF);

                return f_ss + f_ms;
            }

            // 可选：由 MaterialPropertyBlock 覆盖主光方向，用于多排不同光照角度对比（默认 0 使用场景主光）
            float _UseCustomLightDir;
            float4 _CustomLightDir;

            half4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light mainLight = GetMainLight();
                float3 L = (_UseCustomLightDir > 0.5) ? normalize(_CustomLightDir.xyz) : mainLight.direction;
                float3 radiance = mainLight.color * mainLight.distanceAttenuation;

                float NdotL = saturate(dot(N, L));
                // r = 0 时严格退化为 Lambert: _BaseColor.rgb * radiance * NdotL
                float3 brdfTimesPi = (NdotL > 0.0)
                    ? EvalEON_TimesPi(_BaseColor.rgb, _Roughness, N, L, V)
                    : 0.0;
                half3 diffuse = brdfTimesPi * radiance * NdotL;

                half3 ambient = _BaseColor.rgb * SampleSH(N) * _AmbientStrength;
                return half4(diffuse + ambient, 1);
            }
            ENDHLSL
        }

        // 手写 ShadowCaster：让物体向主光/点光阴影贴图写入深度
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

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

                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                positionWS = ApplyShadowBias(positionWS, normalWS, lightDirectionWS);
                float4 positionHCS = TransformWorldToHClip(positionWS);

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
                return 0;
            }
            ENDHLSL
        }

        // 手写 DepthOnly：供 URP 深度预通道 / _CameraDepthTexture 使用
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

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
