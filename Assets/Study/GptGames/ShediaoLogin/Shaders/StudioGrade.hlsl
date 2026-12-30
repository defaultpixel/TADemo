#ifndef SHEDIAO_STUDIO_GRADE_INCLUDED
#define SHEDIAO_STUDIO_GRADE_INCLUDED

// Presentation 和 Interface 共用同一条显示曲线，避免 UI 估算的纸面亮度与场景脱节。
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

TEXTURE2D(_GradeLut);
SAMPLER(sampler_GradeLut);

// 输入为线性 HDR 辐亮度，输出为显示编码值。调色表取自截帧，参数按原画幅拟合。
float3 StudioDisplay(float3 radiance, float2 uv)
{
    // 1. 按原画幅修正径向距离，压暗边角。表中的颜色以对数亮度为索引。
    float2 offset = (uv * 2 - 1) * float2(1, 2035.0 / 3840.0);
    float vignette = rcp(1 + dot(offset, offset) * (0.16 * 2 / (1 + 0.53 * 0.53)));
    float3 lutIndex = saturate(log2(max(0, radiance) * (vignette * vignette) + 0.002668)
                             / 14.0 + 0.610727) * 31;

    // 2. 将 32³ 的 LUT 沿蓝色轴切成 32 张 32×32 的图，纵向堆叠为 32×1024。
    //    加半个像素对准纹素中心。RG 由硬件双线性插值，B 在相邻切片之间手动插值。
    float2 lowerUV = (lutIndex.xy + 0.5 + float2(0, floor(lutIndex.z) * 32)) / float2(32, 1024);
    float3 lower = SAMPLE_TEXTURE2D_LOD(_GradeLut, sampler_GradeLut, lowerUV, 0).rgb;
    float3 upper = SAMPLE_TEXTURE2D_LOD(_GradeLut, sampler_GradeLut, lowerUV + float2(0, 1.0 / 32.0), 0).rgb;
    return saturate(1.05 * lerp(lower, upper, frac(lutIndex.z)));
}

#endif
