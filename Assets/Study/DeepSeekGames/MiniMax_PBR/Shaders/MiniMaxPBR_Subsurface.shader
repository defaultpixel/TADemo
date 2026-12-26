Shader "MiniMax/PBR/Subsurface"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Metallic("Metallic", Range(0, 1)) = 0
        _Roughness("Perceptual Roughness", Range(0, 1)) = 0.5
        _Reflectance("Reflectance (0.5 = 4% f0)", Range(0, 1)) = 0.5
        [NoScaleOffset] _ORMMap("Occlusion(R) Roughness(G) Metallic(B)", 2D) = "white" {}
        [NoScaleOffset] _NormalMap("Normal Map", 2D) = "bump" {}
        _NormalScale("Normal Scale", Range(0, 2)) = 1
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)

        [NoScaleOffset] _ThicknessMap("Thickness Map (R)", 2D) = "white" {}
        _Thickness("Thickness", Range(0, 1)) = 0.5
        _SubsurfacePower("Subsurface Power", Range(0, 64)) = 12.234
        _SubsurfaceDistortion("Subsurface Normal Distortion", Range(0, 1)) = 0
        _SubsurfaceColor("Subsurface Color", Color) = (1, 1, 1, 1)

        [Toggle(_SPECULAR_AA)] _SpecularAA("Geometric Specular AA", Float) = 0
        _SpecularAAVariance("Specular AA Variance", Range(0, 1)) = 0.25
        _SpecularAAThreshold("Specular AA Threshold", Range(0, 1)) = 0.18

        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clipping", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2

        [Enum(Final, 0, Base Color, 1, Metallic, 2, Perceptual Roughness, 3, World Normal, 4, F0, 5, Direct Diffuse, 6, Direct Specular, 7, Indirect Diffuse, 8, Indirect Specular, 9, Energy Compensation, 10, Subsurface Color, 11, Thickness, 12, Subsurface Power, 13, AO, 18)]
        _DebugMode("Debug View", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 300
        Cull [_Cull]

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_ORMMap);
            SAMPLER(sampler_ORMMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_ThicknessMap);
            SAMPLER(sampler_ThicknessMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float4 _SubsurfaceColor;
                float _Metallic;
                float _Roughness;
                float _Reflectance;
                float _NormalScale;
                float _Thickness;
                float _SubsurfacePower;
                float _SubsurfaceDistortion;
                float _SpecularAAVariance;
                float _SpecularAAThreshold;
                float _Cutoff;
                float _DebugMode;
            CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "MiniMaxPBRForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex MiniMaxPBR_Vertex
            #pragma fragment MiniMaxPBR_Fragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _SPECULAR_AA
            #pragma shader_feature_local _ALPHATEST_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
            #include "MiniMaxPBR_Model_Subsurface.hlsl"
            #include "MiniMaxPBR_Surface.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex MiniMaxPBR_ShadowVertex
            #pragma fragment MiniMaxPBR_ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #include "MiniMaxPBR_Passes.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex MiniMaxPBR_DepthVertex
            #pragma fragment MiniMaxPBR_DepthFragment
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #include "MiniMaxPBR_Passes.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex MiniMaxPBR_DepthVertex
            #pragma fragment MiniMaxPBR_DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON
            #include "MiniMaxPBR_Passes.hlsl"
            ENDHLSL
        }
    }

    CustomEditor "MiniMaxPBR.MiniMaxPBRShaderGUI"
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
