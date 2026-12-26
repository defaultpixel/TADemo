#ifndef MINIMAX_PBR_UNLIT_INCLUDED
#define MINIMAX_PBR_UNLIT_INCLUDED

// =============================================================================
// MiniMax PBR · Unlit（无光照）模型
// [FS] surface_shading_unlit.fs：finalColor = baseColor + emissive
//
// shadowMultiplier（材质开关 _ShadowMultiplier）：
//   [FS] 里最终颜色（含 alpha）乘以 (1 − 主方向光可见性)，用来做 AR 里的"隐形阴影平面"——
//   受光处整段 RGBA 归零（完全透明），阴影处保留 baseColor 的颜色与不透明度。
//   透明使用时把材质的 Src/Dst Blend 设为 One / OneMinusSrcAlpha、ZWrite 关掉、队列设为 Transparent。
// =============================================================================

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
#include "MiniMaxPBR_ModelTypes.hlsl"

MiniMaxPBRVaryings MiniMaxPBR_UnlitVertex(MiniMaxPBRAttributes input)
{
    MiniMaxPBRVaryings output = (MiniMaxPBRVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);

    VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    output.positionCS = positionInputs.positionCS;
    output.positionWS = positionInputs.positionWS;
    output.normalWS = normalInputs.normalWS;
    output.tangentWS = float4(normalInputs.tangentWS, input.tangentOS.w);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = TransformWorldToShadowCoord(positionInputs.positionWS, false);
#endif
    return output;
}

float4 MiniMaxPBR_UnlitFragment(MiniMaxPBRVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);

    float4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
    float4 color = baseSample;

    if (_ShadowMultiplier > 0.5)
    {
        float4 shadowCoord = float4(0.0, 0.0, 0.0, 1.0);
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
#endif
        // [FS] 只处理主方向光的阴影
        Light mainLight = GetMainLight(shadowCoord, true, false);
        float visibility = mainLight.shadowAttenuation; // 1 = 受光
        // [FS] applyShadowStrength
        visibility = 1.0 - (1.0 - visibility) * _ShadowStrength;
        color *= 1.0 - visibility;
    }

    // [FS] addEmissive：自发光在阴影之后叠加
    color.rgb += _EmissionColor.rgb;
    if (_ShadowMultiplier < 0.5)
    {
        color.rgb = MixFog(color.rgb, input.fogFactor);
    }

    int debugMode = (int)(_DebugMode + 0.5);
    if (debugMode == 1) color.rgb = baseSample.rgb;
    else if (debugMode == 2) color = float4(color.a, color.a, color.a, color.a);

    return color;
}

#endif // MINIMAX_PBR_UNLIT_INCLUDED
