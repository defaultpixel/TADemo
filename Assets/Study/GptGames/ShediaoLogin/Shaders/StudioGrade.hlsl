#ifndef SHEDIAO_STUDIO_GRADE_INCLUDED
#define SHEDIAO_STUDIO_GRADE_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
TEXTURE2D(_GradeLut); SAMPLER(sampler_GradeLut);

// 32^3 display LUT from the colour-grading pass, packed in Z slices from top to bottom.
float3 StudioDisplay(float3 radiance, float2 uv)
{
    float2 offset = (uv * 2 - 1) * float2(1, 2035.0 / 3840.0);
    float vignette = rcp(1 + dot(offset, offset) * (0.16 * 2 / (1 + 0.53 * 0.53)));
    float3 p = saturate(log2(max(0, radiance) * (vignette * vignette) + 0.002668) / 14.0 + 0.610727) * 31;
    float2 tc = (p.xy + 0.5 + float2(0, floor(p.z) * 32)) / float2(32,1024);
    float3 a = SAMPLE_TEXTURE2D_LOD(_GradeLut, sampler_GradeLut, tc, 0).rgb;
    float3 b = SAMPLE_TEXTURE2D_LOD(_GradeLut, sampler_GradeLut, tc + float2(0, 1.0/32.0), 0).rgb;
    return saturate(1.05 * lerp(a,b,frac(p.z)));
}
#endif
