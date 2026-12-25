#ifndef PROCEDURAL_LIB_H
#define PROCEDURAL_LIB_H

// ---------------------------------------------------------------- 重映射与插值
// 把 x 从 [inMin, inMax] 线性映射到 [outMin, outMax]（不夹取）
float Remap_custom(float x, float inMin, float inMax, float outMin, float outMax)
{
    return outMin + (x - inMin) * (outMax - outMin) / (inMax - inMin);
}

// smoothstep 去掉两端 S 形：纯线性的 0→1 过渡（Unity core 里也有同名思路的 Remap01）
float LinearStep(float edge0, float edge1, float x)
{
    return saturate((x - edge0) / (edge1 - edge0));
}

// ---------------------------------------------------------------- 2D 变换
// 将二维向量 p 逆时针旋转 angle（弧度）
float2 Rotate2D(float2 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(c * p.x - s * p.y, s * p.x + c * p.y);
}

// ---------------------------------------------------------------- 2D SDF
// 点 p 到圆心在原点、半径为 r 的圆的有符号距离（圆内 < 0，圆外 > 0）
float SdCircle(float2 p, float r)
{
    return length(p) - r;
}

// 利用 fwidth 对 SDF 填充做抗锯齿（d < 0 返回 1，d > 0 返回 0）
float FillAA(float d)
{
    float aa = max(fwidth(d), 1e-6);
    return 1.0 - smoothstep(-aa, aa, d);
}

// 点 p 到线段 ab 的距离（保护 ba 退化为零长度时的除零）
float SdSegment(float2 p, float2 a, float2 b)
{
    float2 pa = p - a;
    float2 ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-8));
    return length(pa - ba * h);
}

#endif
