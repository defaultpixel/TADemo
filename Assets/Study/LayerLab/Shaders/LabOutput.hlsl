// 此文件在生成的三段 LabEval 之后引用。三档着色与一个消融对照在编译时互斥。
float4 LabFragment(LabVaryings input) : SV_Target
{
    LabContext c = LabPrepare(input);
    #if defined(LL_PATTERN)
        const bool pattern = true;
    #else
        const bool pattern = false;
    #endif
    #if defined(LL_SLOPES)
        const bool detail = true;
    #else
        const bool detail = false;
    #endif

    LabFields f;
    LabSlab summary;
    LabLight light;
    #if defined(LL_LOW)
        f = LabSample(c.uv, pattern, false);
        light = LabEvalLow(c,f,summary);
    #elif defined(LL_FOLD)
        // 消融实验。只改变响应数，保留法线、各向异性和绒光。
        f = LabSample(c.uv, pattern, detail);
        light = LabEvalFoldOnly(c,f,summary);
    #elif defined(LL_MID)
        f = LabSample(c.uv, pattern, detail);
        light = LabEvalBalanced(c,f,summary);
    #else
        f = LabSample(c.uv, pattern, detail);
        light = LabEvalFull(c,f,summary);
    #endif

    float3 beauty = LabDisplay(light.direct + light.indirect);
    #if defined(LL_INSPECT)
        // 误差模式额外运行完整路径。只在教学视图打开，不参与耗时对比。
        if (_View < 1.5)
        {
            LabSlab ignored;
            LabLight reference = LabEvalFull(c, LabSample(c.uv,pattern,detail), ignored);
            float3 error = abs(beauty - LabDisplay(reference.direct + reference.indirect));
            return float4(saturate(error * 4.0),1);
        }
        if (_View < 2.5) return float4(f.pattern.rrr,1);
        // 多层材质没有唯一的法线 / 粗糙度，以下三项显示折叠至根的等效参数。
        if (_View < 3.5) return float4(summary.n * 0.5 + 0.5,1);
        if (_View < 4.5) return float4(summary.r.xxx,1);
        return float4(summary.f0,1);
    #else
        return float4(beauty,1);
    #endif
}
