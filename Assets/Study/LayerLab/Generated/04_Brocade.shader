// LayerLab generated from 67ae7ec73a257d54580cf8b0f85cd630
// Edit the graph, then regenerate this file.
Shader "LayerLab/04_Brocade"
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
    LabSlab s0 = LabSurface(c, f, float3(0.008568, 0.019382, 0.090842), 0.07, 0.42, 0.36, 0.75, 0.9, 0.74);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.017642, 0.064803, 0.23074), 0.09, 0.47, 0.26, 0.95, -0.82, 1.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.991102, 0.552012, 0.135633), 0.93, 0.34, 0.49, 0.94, -0.92, 0.14);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    summary = s4;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    LabLight l1 = LabShade(s1, c);
    LabLight l2 = LabMixLight(l0, l1, m2);
    LabLight l3 = LabShade(s3, c);
    LabLight l4 = LabMixLight(l2, l3, m4);
    return l4;
}
// Balanced   AB / C   2 lighting evaluations
LabLight LabEvalBalanced(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.008568, 0.019382, 0.090842), 0.07, 0.42, 0.36, 0.75, 0.9, 0.74);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.017642, 0.064803, 0.23074), 0.09, 0.47, 0.26, 0.95, -0.82, 1.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.991102, 0.552012, 0.135633), 0.93, 0.34, 0.49, 0.94, -0.92, 0.14);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    summary = s4;
    // Only the following groups are lit.
    LabLight l2 = LabShade(s2, c);
    LabLight l3 = LabShade(s3, c);
    LabLight l4 = LabMixLight(l2, l3, m4);
    return l4;
}
// Low   ABC   1 lighting evaluations
LabLight LabEvalLow(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.008568, 0.019382, 0.090842), 0.07, 0.42, 0.36, 0.75, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.017642, 0.064803, 0.23074), 0.09, 0.47, 0.26, 0.95, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.991102, 0.552012, 0.135633), 0.93, 0.34, 0.49, 0.94, 0.0, 0.0);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    summary = s4;
    // Only the following groups are lit.
    LabLight l4 = LabShade(s4, c);
    return l4;
}
// FoldOnly   ABC   1 lighting evaluations
LabLight LabEvalFoldOnly(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.008568, 0.019382, 0.090842), 0.07, 0.42, 0.36, 0.75, 0.9, 0.74);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.017642, 0.064803, 0.23074), 0.09, 0.47, 0.26, 0.95, -0.82, 1.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(0.991102, 0.552012, 0.135633), 0.93, 0.34, 0.49, 0.94, -0.92, 0.14);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    summary = s4;
    // Only the following groups are lit.
    LabLight l4 = LabShade(s4, c);
    return l4;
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
