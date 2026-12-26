#ifndef MINIMAX_PBR_MODEL_CLOTH_INCLUDED
#define MINIMAX_PBR_MODEL_CLOTH_INCLUDED

#include "MiniMaxPBR_BRDF.hlsl"
#include "MiniMaxPBR_IBL.hlsl"
#include "MiniMaxPBR_ModelTypes.hlsl"

// =============================================================================
// Cloth（布料）模型
// [FS] surface_shading_model_cloth.fs：Cook-Torrance 微表面模型，但分布与可见性项
// 换成 Charlie / Neubelt，用来表现布料柔软的高光。缎面、皮革这类高反射材质仍应使用标准模型。
// 定义 _CLOTH_SUBSURFACE 时额外启用 subsurfaceColor（环绕漫反射 + 廉价的次表面散射）。
// =============================================================================

void MiniMaxPBR_GetMaterialParams(MiniMaxPBRVaryings input, inout MiniMaxPBRPixelParams pixel)
{
    float3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
    // 贴图约定：R = 环境遮蔽，G = 粗糙度
    float3 orm = SAMPLE_TEXTURE2D(_ORMMap, sampler_ORMMap, input.uv).rgb;
    float perceptualRoughness = clamp(_Roughness * orm.g, MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS, 1.0);
    perceptualRoughness = MiniMaxPBR_FilterPerceptualRoughness(perceptualRoughness, pixel.normalWS,
                                                               _SpecularAAVariance, _SpecularAAThreshold);

    float3 sheenColor = _SheenColor.rgb * SAMPLE_TEXTURE2D(_SheenColorMap, sampler_SheenColorMap, input.uv).rgb;

    // [FS] 布料：漫反射颜色直接取 baseColor，f0 取 sheenColor（没有金属度 / 反射率）
    pixel.baseColor = baseColor;
    pixel.metallic = 0.0;
    pixel.diffuseColor = baseColor;
    pixel.f0 = sheenColor;
    pixel.f90 = 1.0;
    pixel.sheenColor = sheenColor;
    pixel.perceptualRoughness = perceptualRoughness;
    pixel.roughness = MiniMaxPBR_PerceptualRoughnessToRoughness(perceptualRoughness);
    pixel.ao = orm.r;
    pixel.emission = _EmissionColor.rgb * SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
    pixel.dfg = float2(0.0, 0.0);
    pixel.dfgCloth = MiniMaxPBR_SampleDFGCloth(pixel.NoV, perceptualRoughness);
    // 布料用的是另一套 BRDF，[FS] 里 energyCompensation 恒为 1
    pixel.energyCompensation = float3(1.0, 1.0, 1.0);
    pixel.thickness = 0.0;
    pixel.subsurfacePower = 0.0;
#if defined(_CLOTH_SUBSURFACE)
    pixel.subsurfaceColor = _SubsurfaceColor.rgb;
#else
    pixel.subsurfaceColor = float3(0.0, 0.0, 0.0);
#endif
}

// [FS] surfaceShading()
void MiniMaxPBR_ModelLight(MiniMaxPBRPixelParams pixel, float3 L, float3 radiance, float occlusion,
                           inout float3 diffuse, inout float3 specular)
{
    float rawNoL = dot(pixel.normalWS, L);
    float NoL = saturate(rawNoL);

    float3 hv = pixel.viewWS + L;
    float lenH = length(hv);
    float3 H = lenH > 1e-5 ? hv / lenH : pixel.normalWS;
    float NoH = saturate(dot(pixel.normalWS, H));
    float LoH = saturate(dot(L, H));

    // 镜面：Fr = D_Charlie · V_Neubelt · f0
    float3 Fr = MiniMaxPBR_ClothSpecularLobe(pixel.roughness, pixel.f0, pixel.NoV, NoL, NoH);

    // 漫反射不乘菲涅尔（Neubelt & Pettineo 2013）
    float diffuseBRDF = MiniMaxPBR_Diffuse(pixel.roughness, pixel.NoV, NoL, LoH);

#if defined(_CLOTH_SUBSURFACE)
    // 能量守恒的环绕漫反射：必须传入未钳位的 rawNoL，使背光面平滑衰减到 -0.5 处归零
    diffuseBRDF *= MiniMaxPBR_Fd_Wrap(rawNoL, 0.5);
    float3 Fd = diffuseBRDF * pixel.diffuseColor * saturate(pixel.subsurfaceColor + NoL);

    // 漫反射里已经带上了环绕衰减，镜面波瓣要单独乘 NoL
    diffuse += Fd * radiance * occlusion;
    specular += Fr * radiance * (NoL * occlusion);
#else
    float3 Fd = diffuseBRDF * pixel.diffuseColor;
    float3 scale = radiance * (NoL * occlusion);
    diffuse += Fd * scale;
    specular += Fr * scale;
#endif
}

// [FS] evaluateIBL（specularDFG 用 f0·dfg.z）+ evaluateClothIndirectDiffuseBRDF + evaluateSubsurfaceIBL
void MiniMaxPBR_ModelIBL(MiniMaxPBRPixelParams pixel, out float3 indirectDiffuse, out float3 indirectSpecular)
{
    float3 E = pixel.f0 * pixel.dfgCloth;
    float envIntensity = _MiniMaxPBR_EnvParams.y;

    float3 r = reflect(-pixel.viewWS, pixel.normalWS);
    float3 dominant = normalize(lerp(r, pixel.normalWS, pixel.roughness * pixel.roughness));
    float3 radiance = MiniMaxPBR_PrefilteredRadiance(dominant, pixel.perceptualRoughness) * envIntensity;
    float specularAO = MiniMaxPBR_SpecularAO(pixel.NoV, pixel.ao, pixel.roughness);
    indirectSpecular = radiance * E * specularAO;

    float3 diffuseIrradiance = MiniMaxPBR_IrradianceSH(pixel.normalWS) * envIntensity;
    float diffuseBRDF = pixel.ao;
#if defined(_CLOTH_SUBSURFACE)
    diffuseBRDF *= MiniMaxPBR_Fd_Wrap(pixel.NoV, 0.5);
#endif
    float3 Fd = pixel.diffuseColor * diffuseIrradiance * (1.0 - E) * diffuseBRDF;
#if defined(_CLOTH_SUBSURFACE)
    Fd *= saturate(pixel.subsurfaceColor + pixel.NoV);
#endif

    indirectDiffuse = Fd;
}

#endif // MINIMAX_PBR_MODEL_CLOTH_INCLUDED
