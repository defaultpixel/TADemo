#ifndef MINIMAX_PBR_ENV_COMMON_INCLUDED
#define MINIMAX_PBR_ENV_COMMON_INCLUDED

// 采集 / 预滤波着色器直接用 TEXTURECUBE、SAMPLER、SAMPLE_TEXTURECUBE_LOD，这些宏来自 Core.hlsl
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#include "MiniMaxPBR_Common.hlsl"
#include "MiniMaxPBR_EnvSky.hlsl"

struct MiniMaxPBREnvVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
};

// 全屏三角形（SV_VertexID，不依赖顶点缓冲）：uv ∈ [0,1]²，v 向上
MiniMaxPBREnvVaryings MiniMaxPBR_EnvFullscreenVertex(uint vertexID : SV_VertexID)
{
    MiniMaxPBREnvVaryings output;
    float x = vertexID == 0 ? -1.0 : (vertexID == 1 ? 3.0 : -1.0);
    float y = vertexID == 0 ? -1.0 : (vertexID == 1 ? -1.0 : 3.0);
    output.positionCS = float4(x, y, 0.0, 1.0);
    output.uv = float2(x, y) * 0.5 + 0.5;
    return output;
}

// 立方体贴图面 → 世界方向。
// (u, v) 是渲染到该面时的屏幕 uv（v 向上），面序号 0..5 = +X −X +Y −Y +Z −Z。
// 该映射是实测得到的：把 (face, u, v) 编码进立方体贴图，再按 32768 个方向反查被采样到的纹素，
// 下面第一张表 32768/32768 精确命中（Unity 6000.7.1f1 / URP 17.7.0 / Direct3D12）。
// 直观解释：原始光栅化下裁剪空间 y 向上对应立方体贴图内存的第 0 行，
// 再配合 Direct3D 的立方体贴图约定（±X / ±Z 面的 t 向下，±Y 面的 t 沿 z）。
float3 MiniMaxPBR_CubeFaceDirection(int face, float2 uv)
{
    float u = uv.x * 2.0 - 1.0;
    float v = uv.y * 2.0 - 1.0;
    float3 dir;
#if UNITY_UV_STARTS_AT_TOP
    // Direct3D 系（实测）
    if (face == 0)      dir = float3( 1.0,  v, -u);
    else if (face == 1) dir = float3(-1.0,  v,  u);
    else if (face == 2) dir = float3( u,  1.0, -v);
    else if (face == 3) dir = float3( u, -1.0,  v);
    else if (face == 4) dir = float3( u,  v,  1.0);
    else                dir = float3(-u,  v, -1.0);
#else
    // OpenGL 系：裁剪空间 y 向上对应内存最后一行。按同一套约定推导，未实测。
    if (face == 0)      dir = float3( 1.0, -v, -u);
    else if (face == 1) dir = float3(-1.0, -v,  u);
    else if (face == 2) dir = float3( u,  1.0,  v);
    else if (face == 3) dir = float3( u, -1.0, -v);
    else if (face == 4) dir = float3( u, -v,  1.0);
    else                dir = float3(-u, -v, -1.0);
#endif
    return normalize(dir);
}

// 等距柱状图 uv → 世界方向（与 MiniMaxPBREnvironment 里读回球谐的映射一致）
float3 MiniMaxPBR_EquirectDirection(float2 uv)
{
    float phi = uv.x * 2.0 * PI;
    float theta = (uv.y - 0.5) * PI;
    float cosTheta = cos(theta);
    return float3(cosTheta * cos(phi), sin(theta), cosTheta * sin(phi));
}

#endif // MINIMAX_PBR_ENV_COMMON_INCLUDED
