Shader "MiniMax/PBR/Unlit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        [Toggle] _ShadowMultiplier("Shadow Multiplier (main light shadow)", Float) = 0
        _ShadowStrength("Shadow Strength", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst Blend", Float) = 0
        [Toggle] _ZWrite("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Enum(Final, 0, Base Color, 1, Alpha, 2)] _DebugMode("Debug View", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 300
        Cull [_Cull]
        ZWrite [_ZWrite]

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _EmissionColor;
                float _ShadowMultiplier;
                float _ShadowStrength;
                float _SrcBlend;
                float _DstBlend;
                float _ZWrite;
                float _Cull;
                float _DebugMode;
            CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "MiniMaxPBRUnlitForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex MiniMaxPBR_UnlitVertex
            #pragma fragment MiniMaxPBR_UnlitFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
            #include "MiniMaxPBR_Unlit.hlsl"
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
            #define MINIMAX_PBR_NO_NORMALMAP
            #define MINIMAX_PBR_UNLIT_SHADOW_CATCHER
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
            #define MINIMAX_PBR_NO_NORMALMAP
            #define MINIMAX_PBR_UNLIT_SHADOW_CATCHER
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
            #define MINIMAX_PBR_NO_NORMALMAP
            #define MINIMAX_PBR_UNLIT_SHADOW_CATCHER
            #include "MiniMaxPBR_Passes.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
