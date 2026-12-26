#ifndef MINIMAX_PBR_MODEL_STANDARD_LIGHTING_INCLUDED
#define MINIMAX_PBR_MODEL_STANDARD_LIGHTING_INCLUDED

#include "MiniMaxPBR_BRDF.hlsl"
#include "MiniMaxPBR_IBL.hlsl"
#include "MiniMaxPBR_ModelTypes.hlsl"

// =============================================================================
// 标准（Lit）模型的逐光与间接光求值
// [FS] surface_shading_model_standard.fs（未实现清漆 / 各向异性 / 第二波瓣 / 光泽层）
// 标准模型与 SpecularGlossiness 模型共用这一份光照代码，只是材质参数化不同。
// =============================================================================

// 单个解析光源的贡献：color = (Fd·diffuseColor + Fr)·radiance·NoL·occlusion
// 在 Standard 模型下额外支持可选的 Clear Coat 与 Sheen 层（由 shader_feature_local 控制，关闭时零开销）。
void MiniMaxPBR_ModelLight(MiniMaxPBRPixelParams pixel, float3 L, float3 radiance, float occlusion,
                           inout float3 diffuse, inout float3 specular)
{
    float NoL = saturate(dot(pixel.normalWS, L));

    // V 与 L 反向时 V + L 长度趋近 0，回退到法线避免 NaN
    float3 hv = pixel.viewWS + L;
    float lenH = length(hv);
    float3 H = lenH > 1e-5 ? hv / lenH : pixel.normalWS;
    float NoH = saturate(dot(pixel.normalWS, H));
    float LoH = saturate(dot(L, H));

    float3 Fr = MiniMaxPBR_SpecularLobe(pixel.roughness, pixel.f0, pixel.f90, pixel.NoV, NoL, NoH, LoH)
              * pixel.energyCompensation;
    float3 Fd = pixel.diffuseColor * MiniMaxPBR_Diffuse(pixel.roughness, pixel.NoV, NoL, LoH);

#if defined(_SHEEN)
    float3 FrSheen = MiniMaxPBR_ClothSpecularLobe(pixel.sheenRoughness, pixel.sheenColor, pixel.NoV, NoL, NoH);
    Fd *= pixel.sheenScaling;
    Fr = Fr * pixel.sheenScaling + FrSheen;
#endif

    float3 scale = radiance * (NoL * occlusion);
    float3 baseDiffuse = Fd * scale;
    float3 baseSpecular = Fr * scale;

#if defined(_CLEARCOAT)
    float ccNoL = saturate(dot(pixel.clearCoatNormalWS, L));
    float ccNoH = saturate(dot(pixel.clearCoatNormalWS, H));
    float Fc;
    float Fcc = MiniMaxPBR_ClearCoatLobe(pixel.clearCoatRoughness, pixel.clearCoat, ccNoH, LoH, Fc);
    float attenuation = 1.0 - Fc;
    diffuse += baseDiffuse * attenuation;
    specular += baseSpecular * attenuation + Fcc * (radiance * (ccNoL * occlusion));
#else
    diffuse += baseDiffuse;
    specular += baseSpecular;
#endif
}

void MiniMaxPBR_ModelIBL(MiniMaxPBRPixelParams pixel, out float3 indirectDiffuse, out float3 indirectSpecular)
{
    MiniMaxPBR_EvaluateIBL(pixel.normalWS, pixel.viewWS, pixel.NoV, pixel.diffuseColor, pixel.f0,
                           pixel.perceptualRoughness, pixel.roughness, pixel.ao, pixel.dfg,
                           pixel.energyCompensation, indirectDiffuse, indirectSpecular);

    float envIntensity = _MiniMaxPBR_EnvParams.y;

#if defined(_SHEEN)
    indirectDiffuse *= pixel.sheenScaling;
    indirectSpecular *= pixel.sheenScaling;
    float3 rSheen = reflect(-pixel.viewWS, pixel.normalWS);
    float3 dominantSheen = normalize(lerp(rSheen, pixel.normalWS, pixel.sheenRoughness * pixel.sheenRoughness));
    float3 radianceSheen = MiniMaxPBR_PrefilteredRadiance(dominantSheen, pixel.sheenPerceptualRoughness) * envIntensity;
    float specularAOSheen = MiniMaxPBR_SpecularAO(pixel.NoV, pixel.ao, pixel.sheenRoughness);
    indirectSpecular += radianceSheen * (pixel.sheenColor * pixel.sheenDFG) * specularAOSheen;
#endif

#if defined(_CLEARCOAT)
    float ccNoV = MiniMaxPBR_ClampNoV(dot(pixel.clearCoatNormalWS, pixel.viewWS));
    float ccF = MiniMaxPBR_F_Schlick(float3(0.04, 0.04, 0.04), 1.0, ccNoV).x * pixel.clearCoat;
    float attenuation = 1.0 - ccF;
    indirectDiffuse *= attenuation;
    indirectSpecular *= attenuation;
    float3 ccR = reflect(-pixel.viewWS, pixel.clearCoatNormalWS);
    float3 ccRadiance = MiniMaxPBR_PrefilteredRadiance(ccR, pixel.clearCoatPerceptualRoughness) * envIntensity;
    float ccSpecAO = MiniMaxPBR_SpecularAO(ccNoV, pixel.ao, pixel.clearCoatRoughness);
    indirectSpecular += ccRadiance * (ccF * ccSpecAO);
#endif
}

#endif // MINIMAX_PBR_MODEL_STANDARD_LIGHTING_INCLUDED
