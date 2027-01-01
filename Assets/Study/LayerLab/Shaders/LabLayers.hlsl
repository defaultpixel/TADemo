#ifndef LAYER_LAB_LAYERS
#define LAYER_LAB_LAYERS

#include "LabBRDF.hlsl"

// 第 2 课。横向混合是面积占比。Full 路径先求光再插值。
LabLight LabMixLight(LabLight a, LabLight b, float mask)
{
    LabLight result;
    result.direct = lerp(a.direct, b.direct, mask);
    result.indirect = lerp(a.indirect, b.indirect, mask);
    return result;
}

LabLight LabWeightLight(LabLight a, float coverage)
{
    a.direct *= coverage;
    a.indirect *= coverage;
    return a;
}

LabSlab LabWeight(LabSlab a, float coverage)
{
    a.coverage *= coverage;
    return a;
}

// 降档先混参数。合并漫反射和 F0，避免混完金属度再乘颜色造成交叉项。
// GGX 的 alpha 插值只是保持宽度的一种近似，不能恢复两个独立的峰。
LabSlab LabMerge(LabSlab a, LabSlab b, float mask)
{
    LabSlab s;
    s.coverage = lerp(a.coverage, b.coverage, mask);
    float w = b.coverage * mask / max(1e-6, s.coverage);
    s.diffuse = lerp(a.diffuse, b.diffuse, w);
    s.f0 = lerp(a.f0, b.f0, w);
    s.n = SafeNormalize(lerp(a.n, b.n, w));
    s.r = sqrt(lerp(a.r * a.r, b.r * b.r, w));
    s.anisotropy = lerp(a.anisotropy, b.anisotropy, w);
    s.fuzz = lerp(a.fuzz, b.fuzz, w);
    return s;
}

// 第 3 课。透明涂层由独立的 GGX 介质界面和有色吸收层组成。
// tint 表示单位厚度时垂直单程透过率，厚度为相对单位。
struct LabFilm
{
    LabSlab surface;
    float3 opticalDepth;
    float eta;
};

LabFilm LabMakeFilm(LabContext c, LabFields f, float ior, float r, float bump, float3 tint, float thickness)
{
    LabFilm coat;
    float rootF = (ior - 1.0) / (ior + 1.0);
    coat.surface.diffuse = 0.0;
    coat.surface.f0 = (rootF * rootF).xxx;
    coat.surface.n = SafeNormalize(c.N + bump * (f.slopes.z * c.T + f.slopes.w * c.B));
    coat.surface.r = clamp(r + _RoughnessShift, .075, 1.0);
    coat.surface.anisotropy = 0.0;
    coat.surface.fuzz = 0.0;
    coat.surface.coverage = 1.0;
    coat.opticalDepth = -log(max(tint, 0.001)) * thickness;
    coat.eta = 1.0 / ior;
    return coat;
}

float LabRefractedPath(float cosine, float eta)
{
    // Snell 定律给出膜内角。只估计路程，底层高光方向仍用外部半矢量。
    return rsqrt(max(1e-4, 1.0 - eta * eta * (1.0 - cosine * cosine)));
}

LabLight LabVertical(LabLight baseLight, LabFilm coat, float mask, LabContext c)
{
    const float3 f0 = coat.surface.f0;
    float nv = saturate(dot(coat.surface.n,c.V));
    float nl = saturate(dot(coat.surface.n,c.L));
    float3 exitT = 1.0 - LabFresnel(f0,nv);
    float3 entryT = 1.0 - LabFresnel(f0,nl);
    float exitPath = LabRefractedPath(nv, coat.eta);
    float entryPath = LabRefractedPath(nl, coat.eta);
    // 有方向的主光要穿过两次界面。Beer-Lambert 吸收作用在完整往返路径上。
    float3 attenuation = exitT * entryT * exp(-coat.opticalDepth * (exitPath + entryPath));
    // 环境从半球入射。1/21 是 Schlick 五次项的余弦加权平均，2/3 是平均入射余弦。
    float3 envEntryT = (1.0 - f0) * (20.0 / 21.0);
    float meanPath = LabRefractedPath(2.0 / 3.0, coat.eta);
    float3 envAttenuation = exitT * envEntryT * exp(-coat.opticalDepth * (exitPath + meanPath));
    LabLight layered = LabShade(coat.surface, c);
    layered.direct += baseLight.direct * attenuation;
    layered.indirect += baseLight.indirect * envAttenuation;
    return LabMixLight(baseLight, layered, mask);
}

// 预算只剩一组光照时，匹配正入射的反射与透过，再按高光能量估计有效宽度。
// 这会损失透明涂层的窄峰与视角相关吸收。不能把清漆当作普通不透明白漆插值。
LabSlab LabFoldCoat(LabSlab baseSlab, LabFilm coat, float mask)
{
    float3 f = coat.surface.f0;
    float3 t = (1.0 - f) * (1.0 - f) * exp(-2.0 * coat.opticalDepth);
    float3 baseF = baseSlab.f0 * t * baseSlab.coverage;
    float energy = dot(f + baseF, float3(.2126,.7152,.0722));
    float w = f.x / max(energy, .00001);
    LabSlab folded = LabMerge(baseSlab, coat.surface, saturate(w));
    folded.f0 = saturate(f + baseF);
    folded.diffuse = baseSlab.diffuse * t * baseSlab.coverage;
    folded.coverage = 1.0;
    return LabMerge(baseSlab, folded, mask);
}
#endif
