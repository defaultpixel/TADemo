#ifndef MINIMAX_PBR_MODEL_STANDARD_INCLUDED
#define MINIMAX_PBR_MODEL_STANDARD_INCLUDED

#include "MiniMaxPBR_Model_StandardLighting.hlsl"

// =============================================================================
// 标准（Lit）模型的材质参数化：金属度 / 粗糙度工作流
//   diffuseColor = baseColor·(1 − metallic)
//   f0           = baseColor·metallic + 0.16·reflectance²·(1 − metallic)
//   ORM 贴图默认是 white：无贴图时 G = B = 1，由标量 _Roughness / _Metallic 驱动
// =============================================================================

void MiniMaxPBR_GetMaterialParams(MiniMaxPBRVaryings input, inout MiniMaxPBRPixelParams pixel)
{
    float3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
    float3 orm = SAMPLE_TEXTURE2D(_ORMMap, sampler_ORMMap, input.uv).rgb;
    float metallic = saturate(_Metallic * orm.b);
    float perceptualRoughness = clamp(_Roughness * orm.g, MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS, 1.0);
    perceptualRoughness = MiniMaxPBR_FilterPerceptualRoughness(perceptualRoughness, pixel.normalWS,
                                                               _SpecularAAVariance, _SpecularAAThreshold);

    float3 f0 = MiniMaxPBR_ComputeF0(baseColor, metallic, _Reflectance);

#if defined(_CLEARCOAT)
    float clearCoat = saturate(_ClearCoat);
    float ccPerceptualRoughness = clamp(_ClearCoatRoughness, MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS, 1.0);
    float3 ccNormalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_ClearCoatNormalMap, sampler_ClearCoatNormalMap, input.uv),
                                          _ClearCoatNormalScale);
    float3 ccN = MiniMaxPBR_SafeNormalize(ccNormalTS.x * pixel.tangentWS +
                                          ccNormalTS.y * pixel.bitangentWS +
                                          ccNormalTS.z * pixel.geometricNormalWS,
                                          pixel.geometricNormalWS);
    ccPerceptualRoughness = MiniMaxPBR_FilterPerceptualRoughness(ccPerceptualRoughness, ccN,
                                                                 _SpecularAAVariance, _SpecularAAThreshold);
    // [F] 清漆层覆盖会提高底层电介质有效 IOR，并对底层粗糙度做保底调整
    f0 = lerp(f0, MiniMaxPBR_F0ClearCoatToSurface(f0), clearCoat);
    pixel.clearCoat = clearCoat;
    pixel.clearCoatPerceptualRoughness = ccPerceptualRoughness;
    pixel.clearCoatRoughness = MiniMaxPBR_PerceptualRoughnessToRoughness(ccPerceptualRoughness);
    pixel.clearCoatNormalWS = ccN;
#endif

    pixel.baseColor = baseColor;
    pixel.metallic = metallic;
    pixel.diffuseColor = MiniMaxPBR_ComputeDiffuseColor(baseColor, metallic);
    pixel.f0 = f0;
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

#if defined(_SHEEN)
    float3 sheenColor = _SheenColor.rgb * SAMPLE_TEXTURE2D(_SheenColorMap, sampler_SheenColorMap, input.uv).rgb;
    float sheenPR = clamp(_SheenRoughness, MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS, 1.0);
    float sheenDFG = MiniMaxPBR_SampleDFGCloth(pixel.NoV, sheenPR);
    pixel.sheenColor = sheenColor;
    pixel.sheenPerceptualRoughness = sheenPR;
    pixel.sheenRoughness = MiniMaxPBR_PerceptualRoughnessToRoughness(sheenPR);
    pixel.sheenDFG = sheenDFG;
    pixel.sheenScaling = 1.0 - max(max(sheenColor.r, sheenColor.g), sheenColor.b) * sheenDFG;
#else
    pixel.sheenScaling = 1.0;
#endif
}

#endif // MINIMAX_PBR_MODEL_STANDARD_INCLUDED
