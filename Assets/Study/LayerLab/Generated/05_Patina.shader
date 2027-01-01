// LayerLab generated from 83188454fe133a74f9a549ac23040ecb
// Edit the graph, then regenerate this file.
Shader "LayerLab/05_Patina"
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
#define LL_PATTERN 1
#define LL_SLOPES 1
// Full   A / B / C   3 lighting evaluations
LabLight LabEvalFull(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.366253, 0.184475), 1.0, 0.3, 0.33, 0.77, 0.83, 0.0);
    // A   Coverage
    float m1 = saturate(f.pattern.a * 1.0);
    LabSlab s1 = LabWeight(s0, m1);
    // B   Slab
    LabSlab s2 = LabSurface(c, f, float3(0.022174, 0.028426, 0.019382), 0.2, 0.78, 0.7, 0.77, 0.0, 0.0);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.052861, 0.296138, 0.205079), 0.03, 0.69, 0.92, 1.0, 0.0, 0.0);
    // BC   Mix
    float m4 = saturate(f.pattern.g * 1.0);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABC   Mix
    float m5 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s5 = LabMerge(s1, s4, m5);
    summary = s5;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    LabLight l1 = LabWeightLight(l0, m1);
    LabLight l2 = LabShade(s2, c);
    LabLight l3 = LabShade(s3, c);
    LabLight l4 = LabMixLight(l2, l3, m4);
    LabLight l5 = LabMixLight(l1, l4, m5);
    return l5;
}
// Balanced   A / BC   2 lighting evaluations
LabLight LabEvalBalanced(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.366253, 0.184475), 1.0, 0.3, 0.33, 0.77, 0.83, 0.0);
    // A   Coverage
    float m1 = saturate(f.pattern.a * 1.0);
    LabSlab s1 = LabWeight(s0, m1);
    // B   Slab
    LabSlab s2 = LabSurface(c, f, float3(0.022174, 0.028426, 0.019382), 0.2, 0.78, 0.7, 0.77, 0.0, 0.0);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.052861, 0.296138, 0.205079), 0.03, 0.69, 0.92, 1.0, 0.0, 0.0);
    // BC   Mix
    float m4 = saturate(f.pattern.g * 1.0);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABC   Mix
    float m5 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s5 = LabMerge(s1, s4, m5);
    summary = s5;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    LabLight l1 = LabWeightLight(l0, m1);
    LabLight l4 = LabShade(s4, c);
    LabLight l5 = LabMixLight(l1, l4, m5);
    return l5;
}
// Low   ABC   1 lighting evaluations
LabLight LabEvalLow(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.366253, 0.184475), 1.0, 0.3, 0.33, 0.77, 0.0, 0.0);
    // A   Coverage
    float m1 = saturate(f.pattern.a * 1.0);
    LabSlab s1 = LabWeight(s0, m1);
    // B   Slab
    LabSlab s2 = LabSurface(c, f, float3(0.022174, 0.028426, 0.019382), 0.2, 0.78, 0.7, 0.77, 0.0, 0.0);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.052861, 0.296138, 0.205079), 0.03, 0.69, 0.92, 1.0, 0.0, 0.0);
    // BC   Mix
    float m4 = saturate(f.pattern.g * 1.0);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABC   Mix
    float m5 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s5 = LabMerge(s1, s4, m5);
    summary = s5;
    // Only the following groups are lit.
    LabLight l5 = LabShade(s5, c);
    return l5;
}
// FoldOnly   ABC   1 lighting evaluations
LabLight LabEvalFoldOnly(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.896269, 0.366253, 0.184475), 1.0, 0.3, 0.33, 0.77, 0.83, 0.0);
    // A   Coverage
    float m1 = saturate(f.pattern.a * 1.0);
    LabSlab s1 = LabWeight(s0, m1);
    // B   Slab
    LabSlab s2 = LabSurface(c, f, float3(0.022174, 0.028426, 0.019382), 0.2, 0.78, 0.7, 0.77, 0.0, 0.0);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.052861, 0.296138, 0.205079), 0.03, 0.69, 0.92, 1.0, 0.0, 0.0);
    // BC   Mix
    float m4 = saturate(f.pattern.g * 1.0);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABC   Mix
    float m5 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s5 = LabMerge(s1, s4, m5);
    summary = s5;
    // Only the following groups are lit.
    LabLight l5 = LabShade(s5, c);
    return l5;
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
