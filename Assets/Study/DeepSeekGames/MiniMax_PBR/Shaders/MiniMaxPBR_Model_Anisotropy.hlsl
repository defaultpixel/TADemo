#ifndef MINIMAX_PBR_MODEL_ANISOTROPY_INCLUDED
#define MINIMAX_PBR_MODEL_ANISOTROPY_INCLUDED

#include "MiniMaxPBR_BRDF.hlsl"
#include "MiniMaxPBR_IBL.hlsl"
#include "MiniMaxPBR_ModelTypes.hlsl"

// =============================================================================
// Anisotropy（各向异性）模型
// [FS] surface_shading_model_standard.fs 的 anisotropicLobe()、
//      surface_lighting.fs 的 getAnisotropyPixelParams() / getReflectedVector()：
//   材质参数化与标准模型完全一致，只有镜面波瓣换成各向异性 GGX（Burley 2012 / Heitz 2014），
//   间接光的反射向量按各向异性方向"掰弯"（bent normal）。
//
//   at = max(α·(1 + anisotropy), MIN_ROUGHNESS)   沿切线方向
//   ab = max(α·(1 − anisotropy), MIN_ROUGHNESS)   沿副切线方向
//   anisotropy > 0 → at > ab：沿切线方向更粗糙，高光沿切线方向拉长
//   anisotropy < 0 → ab > at：沿副切线方向更粗糙，高光沿副切线方向拉长
//   anisotropy = 0 → 退化成标准模型（各向同性 GGX）
// =============================================================================

void MiniMaxPBR_GetMaterialParams(MiniMaxPBRVaryings input, inout MiniMaxPBRPixelParams pixel)
{
    float3 baseColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
    // 贴图约定：R = 环境遮蔽，G = 粗糙度，B = 金属度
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

    // [FS] getAnisotropyPixelParams：使用已经过正交化、负缩放修正与背面翻转的几何切线帧
    float3 Ng = pixel.geometricNormalWS;
    float3 T = pixel.tangentWS;
    float3 B = pixel.bitangentWS;
    if (!pixel.frontFace)
    {
        // Ng 已翻转，重新用叉乘保持右手/左手一致性
        B = cross(Ng, T) * (input.tangentWS.w * GetOddNegativeScale());
    }

    float3 direction = _AnisotropyDirection.xyz;
    float anisotropy = _Anisotropy;
#if defined(_ANISOTROPY_MAP)
    float4 dirSample = SAMPLE_TEXTURE2D(_AnisotropyDirectionMap, sampler_AnisotropyDirectionMap, input.uv);
    float2 dirXY = dirSample.rg * 2.0 - 1.0;
    direction = float3(dirXY.x, dirXY.y, 0.0);
    anisotropy *= dirSample.b;
#endif
    direction = MiniMaxPBR_SafeNormalize(direction, float3(1.0, 0.0, 0.0));

    pixel.anisotropy = clamp(anisotropy, -1.0, 1.0);
    pixel.anisotropicT = MiniMaxPBR_SafeNormalize(T * direction.x + B * direction.y + Ng * direction.z, T);
    float3 anisotropicB = cross(Ng, pixel.anisotropicT);
    // 方向与法线平行时叉乘退化成 0，退回顶点副切线避免 NaN
    pixel.anisotropicB = MiniMaxPBR_SafeNormalize(anisotropicB, B);
}

// [FS] anisotropicLobe() + surfaceShading()（漫反射与标准模型相同）
void MiniMaxPBR_ModelLight(MiniMaxPBRPixelParams pixel, float3 L, float3 radiance, float occlusion,
                           inout float3 diffuse, inout float3 specular)
{
    float NoL = saturate(dot(pixel.normalWS, L));

    float3 hv = pixel.viewWS + L;
    float lenH = length(hv);
    float3 H = lenH > 1e-5 ? hv / lenH : pixel.normalWS;
    float NoH = saturate(dot(pixel.normalWS, H));
    float LoH = saturate(dot(L, H));

    float3 t = pixel.anisotropicT;
    float3 b = pixel.anisotropicB;
    float ToV = dot(t, pixel.viewWS);
    float BoV = dot(b, pixel.viewWS);
    float ToL = dot(t, L);
    float BoL = dot(b, L);
    float ToH = dot(t, H);
    float BoH = dot(b, H);

    // [FS] Kulla 2017, "Revisiting Physically Based Shading at Imageworks"
    float at = max(pixel.roughness * (1.0 + pixel.anisotropy), MINI_MAX_PBR_MIN_ROUGHNESS);
    float ab = max(pixel.roughness * (1.0 - pixel.anisotropy), MINI_MAX_PBR_MIN_ROUGHNESS);

    float D = MiniMaxPBR_D_GGX_Anisotropic(at, ab, ToH, BoH, NoH);
    float V = MiniMaxPBR_V_SmithGGXCorrelated_Anisotropic(at, ab, ToV, BoV, ToL, BoL, pixel.NoV, NoL);
    float3 F = MiniMaxPBR_F_Schlick(pixel.f0, pixel.f90, LoH);
    float3 Fr = (D * V) * F * pixel.energyCompensation;

    float Fd = MiniMaxPBR_Diffuse(pixel.roughness, pixel.NoV, NoL, LoH);

    float3 scale = radiance * (NoL * occlusion);
    diffuse += pixel.diffuseColor * Fd * scale;
    specular += Fr * scale;
}

// [FS] evaluateIBL：反射向量用弯曲后的法线，DFG / 能量补偿仍用各向同性的那一份
void MiniMaxPBR_ModelIBL(MiniMaxPBRPixelParams pixel, out float3 indirectDiffuse, out float3 indirectSpecular)
{
    float3 E = MiniMaxPBR_SpecularDFG(pixel.dfg, pixel.f0);
    float envIntensity = _MiniMaxPBR_EnvParams.y;

    // [FS] getReflectedVector(pixel, v, n)：把法线朝各向异性方向掰弯
    float3 anisotropyDirection = pixel.anisotropy >= 0.0 ? pixel.anisotropicB : pixel.anisotropicT;
    float3 anisotropicTangent = cross(anisotropyDirection, pixel.viewWS);
    float3 anisotropicNormal = cross(anisotropicTangent, anisotropyDirection);
    float bendFactor = abs(pixel.anisotropy) * saturate(5.0 * pixel.perceptualRoughness);
    float3 bentNormal = normalize(lerp(pixel.normalWS, anisotropicNormal, bendFactor));
    float3 r = reflect(-pixel.viewWS, bentNormal);

    // [FS] getSpecularDominantDirection：mix(r, n, α²)
    float3 dominant = normalize(lerp(r, pixel.normalWS, pixel.roughness * pixel.roughness));
    float3 radiance = MiniMaxPBR_PrefilteredRadiance(dominant, pixel.perceptualRoughness) * envIntensity;
    float specularAO = MiniMaxPBR_SpecularAO(pixel.NoV, pixel.ao, pixel.roughness);
    indirectSpecular = radiance * E * pixel.energyCompensation * specularAO;

    float3 diffuseIrradiance = MiniMaxPBR_IrradianceSH(pixel.normalWS) * envIntensity;
    indirectDiffuse = pixel.diffuseColor * diffuseIrradiance * (1.0 - E) * pixel.ao;
}

#endif // MINIMAX_PBR_MODEL_ANISOTROPY_INCLUDED
