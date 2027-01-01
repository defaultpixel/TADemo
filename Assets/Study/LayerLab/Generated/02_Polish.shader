// LayerLab generated from 6b32fa52ec773504c9c42db1d016a855
// Edit the graph, then regenerate this file.
Shader "LayerLab/02_Polish"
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
// Full   A / B   2 lighting evaluations
LabLight LabEvalFull(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.72, 0.0, 0.0, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.19, 0.0, 0.0, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(1.0 * 1.0 * _Blend);
    LabSlab s2 = LabMerge(s0, s1, m2);
    summary = s2;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    LabLight l1 = LabShade(s1, c);
    LabLight l2 = LabMixLight(l0, l1, m2);
    return l2;
}
// Balanced   A / B   2 lighting evaluations
LabLight LabEvalBalanced(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.72, 0.0, 0.0, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.19, 0.0, 0.0, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(1.0 * 1.0 * _Blend);
    LabSlab s2 = LabMerge(s0, s1, m2);
    summary = s2;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    LabLight l1 = LabShade(s1, c);
    LabLight l2 = LabMixLight(l0, l1, m2);
    return l2;
}
// Low   AB   1 lighting evaluations
LabLight LabEvalLow(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.72, 0.0, 0.0, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.19, 0.0, 0.0, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(1.0 * 1.0 * _Blend);
    LabSlab s2 = LabMerge(s0, s1, m2);
    summary = s2;
    // Only the following groups are lit.
    LabLight l2 = LabShade(s2, c);
    return l2;
}
// FoldOnly   AB   1 lighting evaluations
LabLight LabEvalFoldOnly(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.72, 0.0, 0.0, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.846873, 0.467784, 0.177888), 1.0, 0.19, 0.0, 0.0, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(1.0 * 1.0 * _Blend);
    LabSlab s2 = LabMerge(s0, s1, m2);
    summary = s2;
    // Only the following groups are lit.
    LabLight l2 = LabShade(s2, c);
    return l2;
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
