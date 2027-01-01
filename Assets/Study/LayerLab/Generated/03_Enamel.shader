// LayerLab generated from 99afe0aa1f8bd9b46a4b08d16b5fc549
// Edit the graph, then regenerate this file.
Shader "LayerLab/03_Enamel"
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
// Full   A / B / C / D   4 lighting evaluations
LabLight LabEvalFull(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.002732, 0.020289, 0.061246), 0.25, 0.47, 0.53, 0.75, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.002428, 0.177888, 0.177888), 0.24, 0.395, 0.32, 0.78, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(1.0, 0.491021, 0.088656), 1.0, 0.305, 0.405, 0.85, 0.25, 0.0);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABCD   Coat
    float m5 = saturate(1.0 * 1.0 * _Varnish);
    LabFilm coat5 = LabMakeFilm(c, f, 1.52, 0.145, 0.135, float3(0.913099, 0.955974, 1.0), 0.46);
    LabSlab s5 = LabFoldCoat(s4, coat5, m5);
    summary = s5;
    // Only the following groups are lit.
    LabLight l0 = LabShade(s0, c);
    LabLight l1 = LabShade(s1, c);
    LabLight l2 = LabMixLight(l0, l1, m2);
    LabLight l3 = LabShade(s3, c);
    LabLight l4 = LabMixLight(l2, l3, m4);
    LabLight l5 = LabVertical(l4, coat5, m5, c);
    return l5;
}
// Balanced   ABC / D   2 lighting evaluations
LabLight LabEvalBalanced(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.002732, 0.020289, 0.061246), 0.25, 0.47, 0.53, 0.75, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.002428, 0.177888, 0.177888), 0.24, 0.395, 0.32, 0.78, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(1.0, 0.491021, 0.088656), 1.0, 0.305, 0.405, 0.85, 0.25, 0.0);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABCD   Coat
    float m5 = saturate(1.0 * 1.0 * _Varnish);
    LabFilm coat5 = LabMakeFilm(c, f, 1.52, 0.145, 0.135, float3(0.913099, 0.955974, 1.0), 0.46);
    LabSlab s5 = LabFoldCoat(s4, coat5, m5);
    summary = s5;
    // Only the following groups are lit.
    LabLight l4 = LabShade(s4, c);
    LabLight l5 = LabVertical(l4, coat5, m5, c);
    return l5;
}
// Low   ABCD   1 lighting evaluations
LabLight LabEvalLow(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.002732, 0.020289, 0.061246), 0.25, 0.47, 0.53, 0.75, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.002428, 0.177888, 0.177888), 0.24, 0.395, 0.32, 0.78, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(1.0, 0.491021, 0.088656), 1.0, 0.305, 0.405, 0.85, 0.0, 0.0);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABCD   Coat
    float m5 = saturate(1.0 * 1.0 * _Varnish);
    LabFilm coat5 = LabMakeFilm(c, f, 1.52, 0.145, 0.135, float3(0.913099, 0.955974, 1.0), 0.46);
    LabSlab s5 = LabFoldCoat(s4, coat5, m5);
    summary = s5;
    // Only the following groups are lit.
    LabLight l5 = LabShade(s5, c);
    return l5;
}
// FoldOnly   ABCD   1 lighting evaluations
LabLight LabEvalFoldOnly(LabContext c, LabFields f, out LabSlab summary)
{
    // A   Slab
    LabSlab s0 = LabSurface(c, f, float3(0.002732, 0.020289, 0.061246), 0.25, 0.47, 0.53, 0.75, 0.0, 0.0);
    // B   Slab
    LabSlab s1 = LabSurface(c, f, float3(0.002428, 0.177888, 0.177888), 0.24, 0.395, 0.32, 0.78, 0.0, 0.0);
    // AB   Mix
    float m2 = saturate(f.pattern.g * 1.0);
    LabSlab s2 = LabMerge(s0, s1, m2);
    // C   Slab
    LabSlab s3 = LabSurface(c, f, float3(1.0, 0.491021, 0.088656), 1.0, 0.305, 0.405, 0.85, 0.25, 0.0);
    // ABC   Mix
    float m4 = saturate(f.pattern.r * 1.0 * _Blend);
    LabSlab s4 = LabMerge(s2, s3, m4);
    // ABCD   Coat
    float m5 = saturate(1.0 * 1.0 * _Varnish);
    LabFilm coat5 = LabMakeFilm(c, f, 1.52, 0.145, 0.135, float3(0.913099, 0.955974, 1.0), 0.46);
    LabSlab s5 = LabFoldCoat(s4, coat5, m5);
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
