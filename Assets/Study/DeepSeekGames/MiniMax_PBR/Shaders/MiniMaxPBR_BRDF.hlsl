#ifndef MINIMAX_PBR_BRDF_INCLUDED
#define MINIMAX_PBR_BRDF_INCLUDED

#include "MiniMaxPBR_Common.hlsl"

// =============================================================================
// MiniMax PBR · BRDF
//   镜面：Cook-Torrance 微表面  Fr = D · V · F
//   漫反射：Lambert（默认）/ Burley（定义 MINI_MAX_PBR_BURLEY_DIFFUSE 切换）
//   能量：直接光镜面项乘多次散射补偿 1 + f0·(1/E − 1)
// =============================================================================

// ---------------------------------------------------------------------------
// 法线分布函数 D
// ---------------------------------------------------------------------------
// [FS] D_GGX（Walter et al. 2007）。Filament 的写法用 (1 − NoH²) 避免高光处的
// 浮点抵消，并把 k 钳到 453.5 以免 fp16 溢出。roughness 传入的是 α（线性粗糙度）。
float MiniMaxPBR_D_GGX(float roughness, float NoH)
{
    float oneMinusNoHSquared = 1.0 - NoH * NoH;
    float a = NoH * roughness;
    float k = min(roughness / (oneMinusNoHSquared + a * a), 453.5);
    return k * k * MINI_MAX_PBR_INV_PI;
}

// 无 fp16 钳位的 float32 D_GGX，供离线预滤波计算精确的 ipdf / mipLevel 使用
float MiniMaxPBR_D_GGX_Full(float roughness, float NoH)
{
    float oneMinusNoHSquared = 1.0 - NoH * NoH;
    float a = NoH * roughness;
    float denom = max(oneMinusNoHSquared + a * a, 1e-12);
    float k = roughness / denom;
    return k * k * MINI_MAX_PBR_INV_PI;
}

// ---------------------------------------------------------------------------
// 可见性项 V = G / (4·NoL·NoV)
// ---------------------------------------------------------------------------
// [FS] V_SmithGGXCorrelated：Heitz 2014，高度相关 Smith-GGX
float MiniMaxPBR_V_SmithGGXCorrelated(float roughness, float NoV, float NoL)
{
    float a2 = roughness * roughness;
    float lambdaV = NoL * sqrt((NoV - a2 * NoV) * NoV + a2);
    float lambdaL = NoV * sqrt((NoL - a2 * NoL) * NoL + a2);
    return 0.5 / max(lambdaV + lambdaL, 1e-5);
}

// [FS] V_SmithGGXCorrelated_Fast（Hammon 2017）
// 与 [UE] Vis_SmithJointApprox 等价：0.5 / lerp(2·NoL·NoV, NoL + NoV, α)
float MiniMaxPBR_V_SmithGGXCorrelatedFast(float roughness, float NoV, float NoL)
{
    return 0.5 / max(lerp(2.0 * NoL * NoV, NoL + NoV, roughness), 1e-5);
}

// 定义 MINI_MAX_PBR_FAST_VISIBILITY 可切到快速近似（编译期开关，无运行期分支）
#ifdef MINI_MAX_PBR_FAST_VISIBILITY
#define MiniMaxPBR_Visibility MiniMaxPBR_V_SmithGGXCorrelatedFast
#else
#define MiniMaxPBR_Visibility MiniMaxPBR_V_SmithGGXCorrelated
#endif

// ---------------------------------------------------------------------------
// 菲涅尔项 F
// ---------------------------------------------------------------------------
// [FS]/[UE] F_Schlick（Schlick 1994）
float3 MiniMaxPBR_F_Schlick(float3 f0, float f90, float VoH)
{
    float f = MiniMaxPBR_Pow5(1.0 - VoH);
    return f0 + (f90 - f0) * f;
}

// [FS] fresnel()：f90 由 f0 推导；低于 2% 的反射率按"被遮挡"处理
// （[UE] F_Schlick 里的 saturate(50·SpecularColor.g) 是同一意图）
float MiniMaxPBR_F90(float3 f0)
{
    return saturate(dot(f0, float3(50.0 * 0.33, 50.0 * 0.33, 50.0 * 0.33)));
}

// ---------------------------------------------------------------------------
// 漫反射项 Fd
// ---------------------------------------------------------------------------
// [FS]/[UE] Fd_Lambert
float MiniMaxPBR_Fd_Lambert()
{
    return MINI_MAX_PBR_INV_PI;
}

// [FS]/[UE] Fd_Burley（Burley 2012, "Physically-Based Shading at Disney"）
float MiniMaxPBR_Fd_Burley(float roughness, float NoV, float NoL, float LoH)
{
    float f90 = 0.5 + 2.0 * roughness * LoH * LoH;
    float lightScatter = 1.0 + (f90 - 1.0) * MiniMaxPBR_Pow5(1.0 - NoL);
    float viewScatter = 1.0 + (f90 - 1.0) * MiniMaxPBR_Pow5(1.0 - NoV);
    return lightScatter * viewScatter * MINI_MAX_PBR_INV_PI;
}

// ---------------------------------------------------------------------------
// 材质参数化（[F] Standard model）
//   diffuseColor = baseColor·(1 − metallic)
//   f0           = baseColor·metallic + 0.16·reflectance²·(1 − metallic)
//   reflectance 0.5 → f0 = 0.04
// ---------------------------------------------------------------------------
float3 MiniMaxPBR_ComputeDiffuseColor(float3 baseColor, float metallic)
{
    return baseColor * (1.0 - metallic);
}

float3 MiniMaxPBR_ComputeF0(float3 baseColor, float metallic, float reflectance)
{
    float dielectricF0 = 0.16 * reflectance * reflectance;
    return baseColor * metallic + dielectricF0 * (1.0 - metallic);
}

// ---------------------------------------------------------------------------
// 镜面波瓣：Fr = D · V · F
// ---------------------------------------------------------------------------
float3 MiniMaxPBR_SpecularLobe(float roughness, float3 f0, float f90,
                               float NoV, float NoL, float NoH, float LoH)
{
    float D = MiniMaxPBR_D_GGX(roughness, NoH);
    float V = MiniMaxPBR_Visibility(roughness, NoV, NoL);
    float3 F = MiniMaxPBR_F_Schlick(f0, f90, LoH);
    return (D * V) * F;
}

// ---------------------------------------------------------------------------
// 多次散射能量补偿（[F] "Energy loss in specular reflectance"）
//   f_ms = f0·(1 − E)/E · f_ss   →   Fr *= 1 + f0·(1/E − 1)
// E 是方向反照率 r = Σ V·VoH/NoH·NoL，存在 DFG 查找表的第二个通道里。
// ---------------------------------------------------------------------------
float3 MiniMaxPBR_EnergyCompensation(float3 f0, float dfgR)
{
    return 1.0 + f0 * (1.0 / max(dfgR, 1e-4) - 1.0);
}

// ---------------------------------------------------------------------------
// [UE] EnvBRDFApprox（Lazarov 2013 / Karis 2014）：DFG 查找表的解析近似。
// [F] 指出该近似与上面的能量补偿项不兼容，因此只在
// MINI_MAX_PBR_ANALYTIC_DFG 下使用（此时不做多次散射补偿）。
// ---------------------------------------------------------------------------
float2 MiniMaxPBR_EnvBRDFApprox(float perceptualRoughness, float NoV)
{
    const float4 c0 = float4(-1.0, -0.0275, -0.572, 0.022);
    const float4 c1 = float4(1.0, 0.0425, 1.04, -0.04);
    float4 r = perceptualRoughness * c0 + c1;
    float a004 = min(r.x * r.x, exp2(-9.28 * NoV)) * r.x + r.y;
    return float2(-1.04, 1.04) * a004 + r.zw;
}

// ---------------------------------------------------------------------------
// 漫反射分派（[FS] diffuse()）
// ---------------------------------------------------------------------------
float MiniMaxPBR_Diffuse(float roughness, float NoV, float NoL, float LoH)
{
#ifdef MINI_MAX_PBR_BURLEY_DIFFUSE
    return MiniMaxPBR_Fd_Burley(roughness, NoV, NoL, LoH);
#else
    return MiniMaxPBR_Fd_Lambert();
#endif
}

// ---------------------------------------------------------------------------
// 布料模型（[FS] surface_brdf.fs：BRDF_CLOTH_D = SPECULAR_D_CHARLIE，
// BRDF_CLOTH_V = SPECULAR_V_NEUBELT）
// ---------------------------------------------------------------------------
// [FS] D_GGX_Anisotropic（Burley 2012, "Physically-Based Shading at Disney"）
// at / ab 是沿切线 / 副切线方向的 α（= 感知粗糙度²），a2 = at·ab 即感知粗糙度⁴
float MiniMaxPBR_D_GGX_Anisotropic(float at, float ab, float ToH, float BoH, float NoH)
{
    float a2 = at * ab;
    float3 d = float3(ab * ToH, at * BoH, a2 * NoH);
    float d2 = dot(d, d);
    float b2 = a2 / d2;
    return a2 * b2 * b2 * MINI_MAX_PBR_INV_PI;
}

// [FS] V_SmithGGXCorrelated_Anisotropic（Heitz 2014）
float MiniMaxPBR_V_SmithGGXCorrelated_Anisotropic(float at, float ab, float ToV, float BoV,
                                                 float ToL, float BoL, float NoV, float NoL)
{
    float lambdaV = NoL * length(float3(at * ToV, ab * BoV, NoV));
    float lambdaL = NoV * length(float3(at * ToL, ab * BoL, NoL));
    // 7.7e-6 = fp16 下 0.5 / MEDIUMP_FLT_MAX 的下一个可表示值，防止溢出
    return 0.5 / max(lambdaV + lambdaL, 7.7e-6);
}

// [FS] D_Charlie（Estevez & Kulla 2017, "Production Friendly Microfacet Sheen BRDF"）
float MiniMaxPBR_D_Charlie(float roughness, float NoH)
{
    float invAlpha = 1.0 / roughness;
    float cos2h = NoH * NoH;
    float sin2h = max(1.0 - cos2h, 0.0078125); // 2^(-14/2)：保证 fp16 下 sin2h^2 > 0
    return (2.0 + invAlpha) * pow(sin2h, invAlpha * 0.5) / (2.0 * PI);
}

// [FS] V_Neubelt（Neubelt & Pettineo 2013）
float MiniMaxPBR_V_Neubelt(float NoV, float NoL)
{
    return 1.0 / max(4.0 * (NoL + NoV - NoL * NoV), 1.5e-5);
}

// [FS] Fd_Wrap：能量守恒的环绕漫反射，**不含** 1/π
float MiniMaxPBR_Fd_Wrap(float NoL, float w)
{
    return saturate((NoL + w) / ((1.0 + w) * (1.0 + w)));
}

// [FS] 布料镜面波瓣：Fr = D_Charlie · V_Neubelt · f0
// 菲涅尔项直接取 f0（= sheenColor），不乘 Schlick，也不乘多次散射补偿
float3 MiniMaxPBR_ClothSpecularLobe(float roughness, float3 f0, float NoV, float NoL, float NoH)
{
    return (MiniMaxPBR_D_Charlie(roughness, NoH) * MiniMaxPBR_V_Neubelt(NoV, NoL)) * f0;
}

// ---------------------------------------------------------------------------
// 清漆层（[F] "Clear coat model" / [FS] surface_shading_model_standard.fs）
//   D = D_GGX，V = V_Kelemen，F = F_Schlick(f0 = 0.04, f90 = 1.0)
// ---------------------------------------------------------------------------
// [FS] V_Kelemen（Kelemen 2001）：用于清漆层的近似可见性项
float MiniMaxPBR_V_Kelemen(float LoH)
{
    return 0.25 / max(LoH * LoH, 1e-4);
}

// [FS] f0ClearCoatToSurface：清漆层（IOR = 1.5）覆盖下对底层电介质 f0 的重映射
float3 MiniMaxPBR_F0ClearCoatToSurface(float3 f0)
{
    return saturate(f0 * (f0 * (0.941892 - 0.263008 * f0) + 0.346479) - 0.0285998);
}

float MiniMaxPBR_ClearCoatLobe(float clearCoatRoughness, float clearCoat, float ccNoH, float LoH, out float Fc)
{
    float D = MiniMaxPBR_D_GGX(clearCoatRoughness, ccNoH);
    float V = MiniMaxPBR_V_Kelemen(LoH);
    Fc = MiniMaxPBR_F_Schlick(float3(0.04, 0.04, 0.04), 1.0, LoH).x * clearCoat;
    return D * V * Fc;
}

// ---------------------------------------------------------------------------
// KHR_materials_pbrSpecularGlossiness（[FS] surface_material.fs）
// ---------------------------------------------------------------------------
// [FS] computeMetallicFromSpecularColor
float MiniMaxPBR_MetallicFromSpecularColor(float3 specularColor)
{
    return max(max(specularColor.r, specularColor.g), specularColor.b);
}

// [FS] computeRoughnessFromGlossiness
float MiniMaxPBR_RoughnessFromGlossiness(float glossiness)
{
    return 1.0 - glossiness;
}

#endif // MINIMAX_PBR_BRDF_INCLUDED
