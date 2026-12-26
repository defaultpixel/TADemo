#ifndef MINIMAX_PBR_ENV_SKY_INCLUDED
#define MINIMAX_PBR_ENV_SKY_INCLUDED

// =============================================================================
// MiniMax PBR · 程序化"摄影棚"环境
//   渐变房间 + 四个矩形柔光箱。天空盒着色器与环境烘焙（采集 / 预滤波）共用这一份函数，
//   所以可见背景与 IBL 的来源完全一致。
//   输出是线性辐亮度（无上限，柔光箱远大于 1）。
// =============================================================================

// 球面上的矩形柔光箱：把方向投影到以 center 为法线、距离为 distance 的平面上
float MiniMaxPBR_Softbox(float3 dir, float3 center, float3 up, float halfWidth, float halfHeight, float distance, float softness)
{
    float cosA = dot(dir, center);
    if (cosA <= 1e-3)
        return 0.0;

    float t = distance / cosA;
    float3 hit = dir * t - center * distance;
    float3 right = normalize(cross(up, center));
    float3 boxUp = cross(center, right);

    float x = abs(dot(hit, right));
    float y = abs(dot(hit, boxUp));
    float mx = 1.0 - smoothstep(halfWidth - softness, halfWidth + softness, x);
    float my = 1.0 - smoothstep(halfHeight - softness, halfHeight + softness, y);
    return mx * my;
}

float3 MiniMaxPBR_StudioSky(float3 dir)
{
    dir = normalize(dir);

    // 房间底色：地面 → 墙面 → 天花板
    float3 floorColor = float3(0.030, 0.028, 0.026);
    float3 wallColor  = float3(0.090, 0.095, 0.105);
    float3 ceilColor  = float3(0.045, 0.047, 0.052);
    float3 color = lerp(floorColor, wallColor, smoothstep(-0.35, 0.0, dir.y));
    color = lerp(color, ceilColor, smoothstep(0.05, 0.8, dir.y));

    // 主光柔光箱：右前上方，暖白（与场景里方向光的方向一致）
    color += float3(1.00, 0.93, 0.82) * 14.0
           * MiniMaxPBR_Softbox(dir, normalize(float3(0.55, 0.62, -0.56)), float3(0.0, 1.0, 0.0), 0.55, 0.38, 1.0, 0.04);
    // 辅光：左侧长条，冷白
    color += float3(0.72, 0.84, 1.00) * 5.0
           * MiniMaxPBR_Softbox(dir, normalize(float3(-0.85, 0.25, -0.25)), float3(0.0, 1.0, 0.0), 0.22, 0.75, 1.0, 0.04);
    // 轮廓光：后上方
    color += float3(1.00, 0.98, 0.95) * 9.0
           * MiniMaxPBR_Softbox(dir, normalize(float3(-0.20, 0.55, 0.80)), float3(0.0, 1.0, 0.0), 0.60, 0.16, 1.0, 0.03);
    // 顶部大面板
    color += float3(0.95, 0.97, 1.00) * 3.0
           * MiniMaxPBR_Softbox(dir, float3(0.0, 1.0, 0.0), float3(0.0, 0.0, 1.0), 0.45, 0.45, 1.0, 0.06);

    return color;
}

#endif // MINIMAX_PBR_ENV_SKY_INCLUDED
