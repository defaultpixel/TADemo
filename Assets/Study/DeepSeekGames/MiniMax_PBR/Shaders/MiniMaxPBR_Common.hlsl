#ifndef MINIMAX_PBR_COMMON_INCLUDED
#define MINIMAX_PBR_COMMON_INCLUDED

// =============================================================================
// MiniMax PBR · 公共常量与小工具
//
// 数学依据（全部来自公开的官方资料，未参考 Unity 自带着色器的 BRDF 实现）：
//   [F]  Google Filament 文档《Physically Based Rendering in Filament》
//        https://google.github.io/filament/Filament.md.html
//   [FS] Filament 着色器源码 shaders/src/*.fs
//        https://github.com/google/filament/tree/main/shaders/src
//   [UE] Unreal Engine Engine/Shaders/Private/BRDF.ush（公开镜像，4.x 分支）
// =============================================================================

#ifndef PI
#define PI 3.14159265358979323846
#endif
#define MINI_MAX_PBR_INV_PI (1.0 / PI)

// [F] 非移动端最小感知粗糙度 0.045（α≈0.002）：避免高光除零，同时抑制镜面闪烁
#define MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS 0.045
#define MINI_MAX_PBR_MIN_ROUGHNESS 0.002025
// [F] MIN_N_DOT_V
#define MINI_MAX_PBR_MIN_N_DOT_V 1e-4

float MiniMaxPBR_Pow5(float x)
{
    float x2 = x * x;
    return x2 * x2 * x;
}

// [F] perceptualRoughnessToRoughness：α = perceptualRoughness²
float MiniMaxPBR_PerceptualRoughnessToRoughness(float perceptualRoughness)
{
    return perceptualRoughness * perceptualRoughness;
}

float MiniMaxPBR_RoughnessToPerceptualRoughness(float roughness)
{
    return sqrt(roughness);
}

// [F] clampNoV（Neubelt & Pettineo 2013）
float MiniMaxPBR_ClampNoV(float NoV)
{
    return max(NoV, MINI_MAX_PBR_MIN_N_DOT_V);
}

// 位反转（Radical Inverse），用于 Hammersley 低差异序列
float MiniMaxPBR_RadicalInverse(uint bits)
{
    bits = (bits << 16u) | (bits >> 16u);
    bits = ((bits & 0x55555555u) << 1u) | ((bits & 0xAAAAAAAAu) >> 1u);
    bits = ((bits & 0x33333333u) << 2u) | ((bits & 0xCCCCCCCCu) >> 2u);
    bits = ((bits & 0x0F0F0F0Fu) << 4u) | ((bits & 0xF0F0F0F0u) >> 4u);
    bits = ((bits & 0x00FF00FFu) << 8u) | ((bits & 0xFF00FF00u) >> 8u);
    return float(bits) * 2.3283064365386963e-10;
}

// [FS] hammersley
float2 MiniMaxPBR_Hammersley(uint index, uint sampleCount)
{
    return float2(float(index) / float(sampleCount), MiniMaxPBR_RadicalInverse(index));
}

// 围绕 N 的正交基（Duff et al. 2017, "Building an Orthonormal Basis, Revisited"）
void MiniMaxPBR_OrthonormalBasis(float3 n, out float3 t, out float3 b)
{
    float s = n.z >= 0.0 ? 1.0 : -1.0;
    float a = -1.0 / (s + n.z);
    float c = n.x * n.y * a;
    t = float3(1.0 + s * n.x * n.x * a, s * c, -s * n.x);
    b = float3(c, s + n.y * n.y * a, -n.y);
}

// 安全归一化：零向量时回退到 fallback，避免 NaN
float3 MiniMaxPBR_SafeNormalize(float3 v, float3 fallback)
{
    float lenSq = dot(v, v);
    return lenSq > 1e-10 ? v * rsqrt(lenSq) : fallback;
}

// [F] 几何镜面抗锯齿（Kaplanyan & Hill 2016, "Filtering Distributions of Normals for Shading Antialiasing"）
// 用世界空间法线的屏幕空间导数估计亚像素法线方差，膨胀粗糙度以抑制高光闪烁。
float MiniMaxPBR_NormalFiltering(float perceptualRoughness, float3 worldNormal, float variance, float threshold)
{
    float3 du = ddx(worldNormal);
    float3 dv = ddy(worldNormal);
    float varianceSq = variance * (dot(du, du) + dot(dv, dv));
    float roughness = perceptualRoughness * perceptualRoughness;
    float kernelRoughness = min(2.0 * varianceSq, threshold);
    float squareRoughness = saturate(roughness * roughness + kernelRoughness);
    return clamp(pow(squareRoughness, 0.25), MINI_MAX_PBR_MIN_PERCEPTUAL_ROUGHNESS, 1.0);
}

// [F] 根据开关应用几何镜面抗锯齿（放在模型 GetMaterialParams 采样 DFG 之前）
float MiniMaxPBR_FilterPerceptualRoughness(float perceptualRoughness, float3 worldNormal, float variance, float threshold)
{
#if defined(_SPECULAR_AA)
    return MiniMaxPBR_NormalFiltering(perceptualRoughness, worldNormal, variance, threshold);
#else
    return perceptualRoughness;
#endif
}

#endif // MINIMAX_PBR_COMMON_INCLUDED
