#ifndef MINIMAX_PBR_IBL_INCLUDED
#define MINIMAX_PBR_IBL_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"
#include "MiniMaxPBR_BRDF.hlsl"

// =============================================================================
// MiniMax PBR · 基于图像的间接光
//   镜面：split-sum —— [F] Lout ≈ [f0·DFG1 + f90·DFG2]·LD(n, α)
//         LD 存在按粗糙度预滤波的立方体贴图 mip 里，DFG 存在查找表里
//   漫反射：9 个球谐系数（已预卷积 cos，系数内含 1/π）
//   全部数据由场景里的 MiniMaxPBREnvironment 组件烘焙后写成全局量
// =============================================================================

// 预滤波环境立方体贴图（GGX 预滤波，粗糙度越大 mip 越高）
TEXTURECUBE(_MiniMaxPBR_EnvMap);
SAMPLER(sampler_MiniMaxPBR_EnvMap);
// DFG 查找表：x = NoV，y = 感知粗糙度；r = Fc 加权项，g = 方向反照率 r
TEXTURE2D(_MiniMaxPBR_DFGLUT);
SAMPLER(sampler_MiniMaxPBR_DFGLUT);
// 预卷积 cos 的 9 个球谐系数（[F] irradianceSH 的基）
float3 _MiniMaxPBR_SH[9];
// x = 粗糙度 1 所在的 mip 级 L；y = 环境强度；z = DFG 查找表边长；w = 保留
float4 _MiniMaxPBR_EnvParams;

// [FS] perceptualRoughnessToLod：lod = L·pr·(2 − pr)
float MiniMaxPBR_RoughnessToLod(float perceptualRoughness)
{
    return _MiniMaxPBR_EnvParams.x * perceptualRoughness * (2.0 - perceptualRoughness);
}

// [F]/[FS] irradianceSH：返回 E(n)/π（Fd_Lambert 已烘进系数）
float3 MiniMaxPBR_IrradianceSH(float3 n)
{
    float3 result = _MiniMaxPBR_SH[0];
    result += _MiniMaxPBR_SH[1] * n.y;
    result += _MiniMaxPBR_SH[2] * n.z;
    result += _MiniMaxPBR_SH[3] * n.x;
    result += _MiniMaxPBR_SH[4] * (n.y * n.x);
    result += _MiniMaxPBR_SH[5] * (n.y * n.z);
    result += _MiniMaxPBR_SH[6] * (3.0 * n.z * n.z - 1.0);
    result += _MiniMaxPBR_SH[7] * (n.z * n.x);
    result += _MiniMaxPBR_SH[8] * (n.x * n.x - n.y * n.y);
    return max(result, 0.0);
}

float3 MiniMaxPBR_PrefilteredRadiance(float3 r, float perceptualRoughness)
{
    return SAMPLE_TEXTURECUBE_LOD(_MiniMaxPBR_EnvMap, sampler_MiniMaxPBR_EnvMap, r,
                                  MiniMaxPBR_RoughnessToLod(perceptualRoughness)).rgb;
}

// DFG 查找，返回 (DFG1, DFG2)
float2 MiniMaxPBR_SampleDFG(float NoV, float perceptualRoughness)
{
#ifdef MINI_MAX_PBR_ANALYTIC_DFG
    return MiniMaxPBR_EnvBRDFApprox(perceptualRoughness, NoV);
#else
    // 查找表纹素中心对应 [0,1] 的两个端点：uv = (x·(N − 1) + 0.5) / N
    float size = max(_MiniMaxPBR_EnvParams.z, 1.0); // 组件未烘焙时为 0，避免除零
    float2 uv = (saturate(float2(NoV, perceptualRoughness)) * (size - 1.0) + 0.5) / size;
    return SAMPLE_TEXTURE2D_LOD(_MiniMaxPBR_DFGLUT, sampler_MiniMaxPBR_DFGLUT, uv, 0.0).rg;
#endif
}

// 镜面环境项系数
//   查找表：[F] multiscatterIBLEvaluation —— mix(DFG1, DFG2, f0)（f90 = 1）
//   解析近似：[UE] EnvBRDFApprox —— f0·A + B
float3 MiniMaxPBR_SpecularDFG(float2 dfg, float3 f0)
{
#ifdef MINI_MAX_PBR_ANALYTIC_DFG
    return f0 * dfg.x + dfg.y;
#else
    return lerp(dfg.xxx, dfg.yyy, f0);
#endif
}

// [FS] SpecularAO_Lagarde（Lagarde & de Rousiers 2014）
float MiniMaxPBR_SpecularAO(float NoV, float visibility, float roughness)
{
    return saturate(pow(max(NoV + visibility, 0.0), exp2(-16.0 * roughness - 1.0)) - 1.0 + visibility);
}

// 间接光求值
void MiniMaxPBR_EvaluateIBL(float3 N, float3 V, float NoV, float3 diffuseColor, float3 f0,
                            float perceptualRoughness, float roughness, float ao,
                            float2 dfg, float3 energyCompensation,
                            out float3 indirectDiffuse, out float3 indirectSpecular)
{
    float3 E = MiniMaxPBR_SpecularDFG(dfg, f0);
    float envIntensity = _MiniMaxPBR_EnvParams.y;

    // 镜面：先取"主导方向"（[FS] getSpecularDominantDirection：mix(r, n, α²)），再查预滤波贴图
    float3 r = reflect(-V, N);
    float3 dominant = normalize(lerp(r, N, roughness * roughness));
    float3 radiance = MiniMaxPBR_PrefilteredRadiance(dominant, perceptualRoughness) * envIntensity;
    float specularAO = MiniMaxPBR_SpecularAO(NoV, ao, roughness);
    indirectSpecular = radiance * E * energyCompensation * specularAO;

    // 漫反射：球谐辐照度 × (1 − E) 做能量守恒（[FS] Fd *= (1.0 − E)）
    indirectDiffuse = diffuseColor * MiniMaxPBR_IrradianceSH(N) * envIntensity * (1.0 - E) * ao;
}

// 按 mip 级直接采样（[FS] prefilteredRadiance(r, roughness, offset)：lod = L·α + offset）
float3 MiniMaxPBR_PrefilteredRadianceLod(float3 r, float lod)
{
    return SAMPLE_TEXTURECUBE_LOD(_MiniMaxPBR_EnvMap, sampler_MiniMaxPBR_EnvMap, r, lod).rgb;
}

// 布料 / 光泽层的 DFG（[FS] specularDFG：cloth 用 pixel.f0 * pixel.dfg.z）。
// 查找表的 b 通道由 MiniMaxPBREnvironment 按 Charlie 分布精确重要性采样得到；
// 未绑定查找表或处于解析近似模式时安全回退到 0，避免读取无效贴图。
float MiniMaxPBR_SampleDFGCloth(float NoV, float perceptualRoughness)
{
#ifdef MINI_MAX_PBR_ANALYTIC_DFG
    return 0.0;
#else
    if (_MiniMaxPBR_EnvParams.z < 1e-6)
        return 0.0;
    float size = _MiniMaxPBR_EnvParams.z;
    float2 uv = (saturate(float2(NoV, perceptualRoughness)) * (size - 1.0) + 0.5) / size;
    return SAMPLE_TEXTURE2D_LOD(_MiniMaxPBR_DFGLUT, sampler_MiniMaxPBR_DFGLUT, uv, 0.0).b;
#endif
}

// ---------------------------------------------------------------------------
// URP ReflectionProbe / SH 回退（场景未挂载 MiniMaxPBREnvironment 时启用）
// 只复用 URP 的环境数据与解码宏，不依赖 Unity 的 BRDF。
// ---------------------------------------------------------------------------
float3 MiniMaxPBR_UnityFallbackSH(float3 normalWS)
{
    real4 SHCoefficients[7];
    SHCoefficients[0] = unity_SHAr;
    SHCoefficients[1] = unity_SHAg;
    SHCoefficients[2] = unity_SHAb;
    SHCoefficients[3] = unity_SHBr;
    SHCoefficients[4] = unity_SHBg;
    SHCoefficients[5] = unity_SHBb;
    SHCoefficients[6] = unity_SHC;
    return max(SampleSH9(SHCoefficients, normalWS), 0.0);
}

float3 MiniMaxPBR_UnityFallbackPrefilteredRadiance(float3 r, float perceptualRoughness)
{
    float mip = perceptualRoughness * (1.7 - 0.7 * perceptualRoughness) * 6.0;
    half4 encoded = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, r, mip);
    return DecodeHDREnvironment(encoded, unity_SpecCube0_HDR);
}

void MiniMaxPBR_EvaluateFallbackIBL(float3 N, float3 V, float NoV, float3 diffuseColor, float3 f0,
                                    float perceptualRoughness, float roughness, float ao,
                                    out float3 indirectDiffuse, out float3 indirectSpecular)
{
    float2 dfgApprox = MiniMaxPBR_EnvBRDFApprox(perceptualRoughness, NoV);
    float3 E = f0 * dfgApprox.x + dfgApprox.y;
    float3 r = reflect(-V, N);
    float3 dominant = normalize(lerp(r, N, roughness * roughness));
    float3 radiance = MiniMaxPBR_UnityFallbackPrefilteredRadiance(dominant, perceptualRoughness);
    float specularAO = MiniMaxPBR_SpecularAO(NoV, ao, roughness);
    indirectSpecular = radiance * E * specularAO;
    indirectDiffuse = diffuseColor * MiniMaxPBR_UnityFallbackSH(N) * (1.0 - E) * ao;
}

#endif // MINIMAX_PBR_IBL_INCLUDED
