#ifndef MINIMAX_PBR_MODEL_SUBSURFACE_INCLUDED
#define MINIMAX_PBR_MODEL_SUBSURFACE_INCLUDED

#include "MiniMaxPBR_BRDF.hlsl"
#include "MiniMaxPBR_IBL.hlsl"
#include "MiniMaxPBR_ModelTypes.hlsl"

// =============================================================================
// Subsurface（次表面）模型
// [FS] surface_shading_model_subsurface.fs：标准模型的 BRDF + 一个近似的 BTDF。
// 透射项本身不是物理正确的，只用来表现"光从背面透过来"的效果。
// =============================================================================

void MiniMaxPBR_GetMaterialParams(MiniMaxPBRVaryings input, inout MiniMaxPBRPixelParams pixel)
{
    float3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
    float3 orm = SAMPLE_TEXTURE2D(_ORMMap, sampler_ORMMap, input.uv).rgb;
    float metallic = saturate(_Metallic * orm.b);
    float perceptualRoughness = clamp(_Roughness * orm.g, MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS, 1.0);
    perceptualRoughness = MiniMaxPBR_FilterPerceptualRoughness(perceptualRoughness, pixel.normalWS,
                                                               _SpecularAAVariance, _SpecularAAThreshold);

    pixel.baseColor = baseColor;
    pixel.metallic = metallic;
    pixel.diffuseColor = MiniMaxPBR_ComputeDiffuseColor(baseColor, metallic);
    pixel.f0 = MiniMaxPBR_ComputeF0(baseColor, metallic, _Reflectance);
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

    // [FS] getSubsurfacePixelParams
    float thicknessSample = SAMPLE_TEXTURE2D(_ThicknessMap, sampler_ThicknessMap, input.uv).r;
    pixel.thickness = saturate(_Thickness * thicknessSample);
    pixel.subsurfacePower = _SubsurfacePower;
    pixel.subsurfaceDistortion = _SubsurfaceDistortion;
    pixel.subsurfaceColor = _SubsurfaceColor.rgb;
}

// [FS] surfaceShading()：透射项 +（NoL > 0 时）标准模型的反射项
void MiniMaxPBR_ModelLight(MiniMaxPBRPixelParams pixel, float3 L, float3 radiance, float occlusion,
                           inout float3 diffuse, inout float3 specular)
{
    float NoL = saturate(dot(pixel.normalWS, L));

    // ---- 次表面散射 ----
    // 前向散射：用球面高斯近似 pow()，并支持法线扭曲 distortion（默认 0 保持旧材质一致）
    float3 distortedL = MiniMaxPBR_SafeNormalize(L + pixel.normalWS * pixel.subsurfaceDistortion, L);
    float scatterVoH = saturate(dot(pixel.viewWS, -distortedL));
    float forwardScatter = exp2((scatterVoH - 1.0) * pixel.subsurfacePower);
    float backScatter = (NoL * pixel.thickness + (1.0 - pixel.thickness)) * 0.5;
    float subsurface = lerp(backScatter, 1.0, forwardScatter) * (1.0 - pixel.thickness);
    float3 scattered = pixel.subsurfaceColor * (subsurface * MiniMaxPBR_Fd_Lambert());

    // 透射光不乘 NoL，也不乘阴影（[FS] 源码里同样标着 TODO）
    diffuse += scattered * radiance;

    if (NoL > 0.0)
    {
        float3 hv = pixel.viewWS + L;
        float lenH = length(hv);
        float3 H = lenH > 1e-5 ? hv / lenH : pixel.normalWS;
        float NoH = saturate(dot(pixel.normalWS, H));
        float LoH = saturate(dot(L, H));

        float D = MiniMaxPBR_D_GGX(pixel.roughness, NoH);
        float V = MiniMaxPBR_Visibility(pixel.roughness, pixel.NoV, NoL);
        float3 F = MiniMaxPBR_F_Schlick(pixel.f0, pixel.f90, LoH);
        float3 Fr = (D * V) * F * pixel.energyCompensation;

        // 漫反射固定用 Lambert（[FS] 这里没有走 diffuse() 分派）
        float3 Fd = pixel.diffuseColor * MiniMaxPBR_Fd_Lambert();
        // 彩色半影：半影颜色直接取散射光，按 occlusion⁴ 混合
        float o2 = occlusion * occlusion;
        Fd = lerp(scattered, Fd, o2 * o2);

        float3 scale = radiance * (NoL * occlusion);
        diffuse += Fd * scale;
        specular += Fr * scale;
    }
}

// [FS] evaluateIBL + evaluateSubsurfaceIBL
void MiniMaxPBR_ModelIBL(MiniMaxPBRPixelParams pixel, out float3 indirectDiffuse, out float3 indirectSpecular)
{
    float3 E = MiniMaxPBR_SpecularDFG(pixel.dfg, pixel.f0);
    float envIntensity = _MiniMaxPBR_EnvParams.y;

    // 镜面：先取"主导方向"（[FS] getSpecularDominantDirection：mix(r, n, α²)），再查预滤波贴图
    float3 r = reflect(-pixel.viewWS, pixel.normalWS);
    float3 dominant = normalize(lerp(r, pixel.normalWS, pixel.roughness * pixel.roughness));
    float3 radiance = MiniMaxPBR_PrefilteredRadiance(dominant, pixel.perceptualRoughness) * envIntensity;
    float specularAO = MiniMaxPBR_SpecularAO(pixel.NoV, pixel.ao, pixel.roughness);
    indirectSpecular = radiance * E * pixel.energyCompensation * specularAO;

    // 漫反射：球谐辐照度 × (1 − E) 做能量守恒
    float3 diffuseIrradiance = MiniMaxPBR_IrradianceSH(pixel.normalWS) * envIntensity;
    float3 Fd = pixel.diffuseColor * diffuseIrradiance * (1.0 - E) * pixel.ao;

    // 次表面层：与视角无关的辐照度 + 沿视线反方向的环境光（lod = L·α + 1 + thickness），受环境遮蔽调制
    float3 viewDependent = MiniMaxPBR_PrefilteredRadianceLod(
        -pixel.viewWS, _MiniMaxPBR_EnvParams.x * pixel.roughness + 1.0 + pixel.thickness) * envIntensity;
    float attenuation = (1.0 - pixel.thickness) / (2.0 * PI);
    Fd += pixel.subsurfaceColor * (diffuseIrradiance + viewDependent) * (attenuation * pixel.ao);

    indirectDiffuse = Fd;
}

#endif // MINIMAX_PBR_MODEL_SUBSURFACE_INCLUDED
