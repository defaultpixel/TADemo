// LayerLab generated from e72f738cf0f5e4f42a4237d534d4dab7
// Edit the graph, then regenerate this file.
Shader "LayerLab/01_Copper"
{
    Properties
    {
        [NoScaleOffset] _Pattern ("Pattern / wear / value / glaze", 2D) = "gray" {}
        [NoScaleOffset] _Slopes ("Slopes / base RG / film BA", 2D) = "gray" {}
        [NoScaleOffset] _Studio ("GGX studio", Cube) = "black" {}
        _Blend ("Mix coverage", Range(0,1)) = 1
        _Varnish ("Coat coverage", Range(0,1)) = 1
        _RoughnessShift ("Roughness offset", Range(-.4,.4)) = 0
        _NormalScale ("Detail normal scale", Range(0,2)) = 1
        _Environment ("Studio energy", Range(0,3)) = 1
        _Exposure ("Exposure gain", Range(.05,5)) = 1
        [ToggleUI] _Presentation ("Studio tone curve", Float) = 0
        [HideInInspector] _EnvRotation ("Studio rotation", Vector) = (1,0,0,0)
        [HideInInspector] _View ("View", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "LayerLab"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LabVertex
            #pragma fragment LabFragment
            #pragma multi_compile_local_fragment _ LL_MID LL_LOW LL_FOLD
            #pragma multi_compile_local_fragment _ LL_INSPECT
            #include "../Shaders/LabPass.hlsl"
// Full   A   1 lighting evaluations
LabLight LabEvalFull(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.417885, 0.23074), 1.0, 0.34, 0.0, 0.0, 0.0, 0.0);
    summary = s0;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    return l0;
}
// Balanced   A   1 lighting evaluations
LabLight LabEvalBalanced(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.417885, 0.23074), 1.0, 0.34, 0.0, 0.0, 0.0, 0.0);
    summary = s0;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    return l0;
}
// Low   A   1 lighting evaluations
LabLight LabEvalLow(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.417885, 0.23074), 1.0, 0.34, 0.0, 0.0, 0.0, 0.0);
    summary = s0;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    return l0;
}
// FoldOnly   A   1 lighting evaluations
LabLight LabEvalFoldOnly(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.417885, 0.23074), 1.0, 0.34, 0.0, 0.0, 0.0, 0.0);
    summary = s0;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    return l0;
}

            #include "../Shaders/LabOutput.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LabDepth
            #pragma fragment LabWriteDepth
            #include "../Shaders/LabDepth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LabShadow
            #pragma fragment LabWriteDepth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "../Shaders/LabDepth.hlsl"
            ENDHLSL
        }
    }
}
