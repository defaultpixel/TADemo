#ifndef MINIMAX_PBR_MODEL_SPECGLOSS_INCLUDED
#define MINIMAX_PBR_MODEL_SPECGLOSS_INCLUDED

#include "MiniMaxPBR_Model_StandardLighting.hlsl"

// =============================================================================
// SpecularGlossiness 模型的材质参数化（KHR_materials_pbrSpecularGlossiness）
// [FS] surface_shading_lit.fs：
//   metallic     = max3(specularColor)
//   diffuseColor = baseColor·(1 − metallic)
//   f0           = specularColor
//   roughness    = 1 − glossiness
// 光照部分与标准模型完全一致，所以直接复用 MiniMaxPBR_Model_StandardLighting.hlsl。
// =============================================================================

void MiniMaxPBR_GetMaterialParams(MiniMaxPBRVaryings input, inout MiniMaxPBRPixelParams pixel)
{
    float3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
    float3 orm = SAMPLE_TEXTURE2D(_ORMMap, sampler_ORMMap, input.uv).rgb;

    float3 specularColor = _SpecularColor.rgb;
    float glossiness = _Glossiness * orm.g;
#if defined(_SPECGLOSS_MAP)
    float4 specGlossSample = SAMPLE_TEXTURE2D(_SpecGlossMap, sampler_SpecGlossMap, input.uv);
    specularColor *= specGlossSample.rgb;
    glossiness = _Glossiness * specGlossSample.a;
#endif
    glossiness = saturate(glossiness);

    float metallic = MiniMaxPBR_MetallicFromSpecularColor(specularColor);
    float perceptualRoughness = clamp(MiniMaxPBR_RoughnessFromGlossiness(glossiness),
                                      MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS, 1.0);
    perceptualRoughness = MiniMaxPBR_FilterPerceptualRoughness(perceptualRoughness, pixel.normalWS,
                                                               _SpecularAAVariance, _SpecularAAThreshold);

    pixel.baseColor = baseColor;
    pixel.metallic = metallic;
    pixel.diffuseColor = MiniMaxPBR_ComputeDiffuseColor(baseColor, metallic);
    pixel.f0 = specularColor;
    pixel.f90 = MiniMaxPBR_F90(pixel.f0);
    pixel.perceptualRoughness = perceptualRoughness;
    pixel.roughness = MiniMaxPBR_PerceptualRoughnessToRoughness(perceptualRoughness);
    pixel.ao = orm.r;
    pixel.emission = _EmissionColor.rgb * SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
    pixel.dfg = MiniMaxPBR_SampleDFG(pixel.NoV, perceptualRoughness);
    pixel.dfgCloth = 0.0;
#ifdef MINI_MAX_PBR_ANALYTIC_DFG
    pixel.energyCompensation = float3(1.0, 1.0, 1.0);
#else
    pixel.energyCompensation = pixel.iblValid > 0.5
        ? MiniMaxPBR_EnergyCompensation(pixel.f0, pixel.dfg.y)
        : float3(1.0, 1.0, 1.0);
#endif
}

#endif // MINIMAX_PBR_MODEL_SPECGLOSS_INCLUDED
