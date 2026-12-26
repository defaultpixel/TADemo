Shader "URP/CustomFabric/Silk_HLSL"
{
    Properties
    {
        [Header(Base Surface)]
        _BaseUVScaleTransform ("Base UV Scale (XY) Offset (ZW)", Vector) = (1, 1, 0, 0)
        [NoScaleOffset] _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.859, 0.553, 0.169, 1.0)

        [Header(Mask and Anisotropic Specular)]
        [NoScaleOffset] _MaskMap ("Mask Map (G AO, A Smoothness)", 2D) = "white" {}
        _SmoothnessMin ("Smoothness Min", Range(0.0, 1.0)) = 0.0
        _SmoothnessMax ("Smoothness Max", Range(0.0, 1.0)) = 0.2
        _Anisotropy ("Anisotropy", Range(-1.0, 1.0)) = -0.75
        _SpecularColor ("Specular Color", Color) = (0.859, 0.553, 0.169, 1.0)
        [Toggle(_ENERGY_CONSERVING_SPECULAR)] _EnergyConservingSpecular ("Energy Conserving Specular", Float) = 1

        [Header(Normal)]
        [NoScaleOffset] [Normal] _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalMapStrength ("Normal Map Strength", Range(0.0, 2.0)) = 1.0

        [Header(Thread Map Detail)]
        [ToggleUI] _UseThreadMap ("Use Thread Map", Float) = 0
        [NoScaleOffset] _ThreadMap ("Thread Map (R AO, G NY, B Smooth, A NX)", 2D) = "gray" {}
        _ThreadUVScaleTransform ("Thread UV Scale (XY) Offset (ZW)", Vector) = (150, 150, 0, 0)
        _ThreadAOStrength ("Thread AO Strength", Range(0.0, 1.0)) = 0.25
        _ThreadNormalStrength ("Thread Normal Strength", Range(0.0, 2.0)) = 0.2
        _ThreadSmoothnessScale ("Thread Smoothness Scale", Range(0.0, 1.0)) = 0.2

        [Header(Fuzz Detail)]
        [NoScaleOffset] _FuzzMap ("Fuzz Map", 2D) = "black" {}
        _FuzzMapUVScale ("Fuzz Map UV Scale", Float) = 0.2
        _FuzzStrength ("Fuzz Strength", Range(0.0, 1.0)) = 0.1

        [Header(Emission and Rendering)]
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _CullMode ("Cull Mode", Float) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaCutoffEnable ("Alpha Clipping", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        [HideInInspector] [NonModifiableTextureData] _FabricFGD ("Fabric FGD", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_CullMode]
        ZWrite On
        ZTest LEqual

        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_instancing
        #pragma shader_feature_local_fragment _ALPHATEST_ON
        #define FABRIC_SILK
        #include "FabricInput.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex FabricVertex
            #pragma fragment FabricFragment
            #pragma shader_feature_local_fragment _ENERGY_CONSERVING_SPECULAR
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog
            #include "FabricForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define FABRIC_SHADOW
            #include "FabricDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #include "FabricDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #define FABRIC_NORMALS
            #include "FabricDepth.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
