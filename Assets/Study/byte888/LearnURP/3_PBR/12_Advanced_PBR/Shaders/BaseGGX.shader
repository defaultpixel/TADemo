








// 第 12 章的“基准材质”：自己实现的 GGX 金属度工作流。
// 后面所有进阶材质都在它的基础上增加一层或替换某一项，所以先拿它和 URP Lit 对一下数
Shader "Cookbook/Ch12/BaseGGX"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Metallic ("Metallic", Range(0,1)) = 0
        _Smoothness ("Smoothness", Range(0,1)) = 0.5
        // 四个独立调试开关：任意勾选一个或多个，只显示对应分量之和；全部不勾选 = 完整光照
        [Toggle] _DebugDirectSpecular  ("Debug: Direct Specular", Float) = 0
        [Toggle] _DebugDirectDiffuse   ("Debug: Direct Diffuse", Float) = 0
        [Toggle] _DebugAmbientSpecular ("Debug: Ambient Specular", Float) = 0
        [Toggle] _DebugAmbientDiffuse  ("Debug: Ambient Diffuse", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalRenderPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // URP 的 Shadows.hlsl 用到 CommonMaterial.hlsl 里的 LerpWhiteTo；Lit 是经由 LitInput.hlsl 间接包含的，
        // 我们复用 URP 的 ShadowCaster/DepthNormals Pass 时要自己补上
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _Metallic;
            half   _Smoothness;
            half   _DebugDirectSpecular;
            half   _DebugDirectDiffuse;
            half   _DebugAmbientSpecular;
            half   _DebugAmbientDiffuse;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        // ForwardLit Pass
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Ch12Vert
            #pragma fragment frag
            //region keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            //endregion

            #include "Ch12Common.hlsl"

            //region shade
            struct MaterialCtx
            {
                float3 N, V;
                float3 diffuse;   // 漫反射颜色（已扣掉金属部分）
                float3 f0;        // 法向入射反射率
                float  a;         // α = 感知粗糙度²
            };

            // URP 的灯光约定：color 已经是“除过 π 的辐照度”，所以 BRDF 要整体乘 π
            // 把单盏灯的直接光拆成“漫反射 / 高光”两份返回，供调试视图分开显示
            void ShadeOneLightSplit(MaterialCtx m, Light light, out half3 diffuse, out half3 specular)
            {
                float NoL = saturate(dot(m.N, light.direction));
                float3 E = PI * light.color * (NoL * light.distanceAttenuation * light.shadowAttenuation);
                diffuse  = m.diffuse * ADV_INV_PI * E;
                specular = AdvSpecularGGX(m.N, m.V, light.direction, m.a, m.f0) * E;
            }
            //endregion

            // 打开 LightLoop.hlsl 的“分项累加”模式（调用 ShadeOneLightSplit）
            #define CH12_SPLIT_LIGHTING
            #include "LightLoop.hlsl"

            //region 片元着色器
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 T, B, N; Ch12BuildFrame(i, T, B, N);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                    TRANSFORM_TEX(i.uv, _BaseMap)) * _BaseColor;
                float perceptualRoughness = max(1.0 - _Smoothness, 0.089);

                MaterialCtx m;
                m.N = N; m.V = V;
                m.f0 = lerp(0.04, albedo.rgb, _Metallic);
                m.diffuse = albedo.rgb * (1.0 - _Metallic) * 0.96;
                m.a = max(perceptualRoughness * perceptualRoughness, 0.002);

                // ---- 直接光：漫反射与高光分开累加 ----
                half3 directDiffuse, directSpecular;
                AccumulateDirectLightingSplit(m, i.positionWS, screenUV, directDiffuse, directSpecular);

                // ---- 环境光（间接光）：漫反射用球谐，高光用反射探针 + 环境 BRDF 近似 ----
                float NoV = saturate(dot(N, V));
                float3 R = reflect(-V, N);
                float2 AB = AdvEnvBRDFApprox(perceptualRoughness, NoV);
                half3 ambientDiffuse  = SampleSH(N) * m.diffuse;
                half3 ambientSpecular = GlossyEnvironmentReflection(R, i.positionWS, perceptualRoughness,
                    1.0, screenUV) * (m.f0 * AB.x + AB.y);

                // 四个独立开关：任意勾选一个或多个，只显示对应分量之和；全部不勾选 = 完整光照
                bool debugAny = false;
                half3 color = 0;
                if (_DebugDirectSpecular > 0.5)  { color += directSpecular;  debugAny = true; }
                if (_DebugDirectDiffuse > 0.5)   { color += directDiffuse;   debugAny = true; }
                if (_DebugAmbientSpecular > 0.5) { color += ambientSpecular; debugAny = true; }
                if (_DebugAmbientDiffuse > 0.5)  { color += ambientDiffuse;  debugAny = true; }

                if (!debugAny)
                    color = directDiffuse + directSpecular + ambientDiffuse + ambientSpecular;

                // 分项调试时不叠加雾，方便直接读分量；完整光照保持原来的雾
                if (!debugAny)
                    color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            //endregion
            ENDHLSL
        }

        //region passes
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            // URP 自带的阴影 Pass 只在 _ALPHATEST_ON 时才读 _BaseMap，其余部分与材质无关，直接复用
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            // URP 17.7 的通用 DepthNormalsPass.hlsl 内部调用了 Utils/NormalMap.hlsl 里的 UseNormalMap()，需先引入该头文件
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
        //endregion
    }
}
