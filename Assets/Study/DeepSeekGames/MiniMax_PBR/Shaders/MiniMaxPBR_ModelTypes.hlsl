#ifndef MINIMAX_PBR_MODEL_TYPES_INCLUDED
#define MINIMAX_PBR_MODEL_TYPES_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// =============================================================================
// MiniMax PBR · 各着色模型共用的结构
// =============================================================================

struct MiniMaxPBRAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct MiniMaxPBRVaryings
{
    float4 positionCS  : SV_POSITION;
    float2 uv          : TEXCOORD0;
    float3 positionWS  : TEXCOORD1;
    float3 normalWS    : TEXCOORD2;
    float4 tangentWS   : TEXCOORD3; // w = 切线手性
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord : TEXCOORD4;
#endif
    float  fogFactor   : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// LIGHT_LOOP_BEGIN 宏在集群模式下会引用 inputData.normalizedScreenSpaceUV / positionWS
struct MiniMaxPBRInputData
{
    float2 normalizedScreenSpaceUV;
    float3 positionWS;
};

// 逐像素着色参数。
//   几何部分由 MiniMaxPBR_Surface.hlsl 填充，材质部分由各模型实现 MiniMaxPBR_GetMaterialParams 填充。
struct MiniMaxPBRPixelParams
{
    // ---- 几何（框架填充）----
    float3 normalWS;
    float3 geometricNormalWS;
    float3 tangentWS;
    float3 bitangentWS;
    float3 viewWS;
    float  NoV;
    float  iblValid;            // 场景里有 MiniMaxPBREnvironment 组件时为 1
    bool   frontFace;

    // ---- 材质（模型填充）----
    float3 baseColor;
    float3 diffuseColor;
    float3 f0;
    float  f90;
    float  metallic;
    float  perceptualRoughness;
    float  roughness;           // α = perceptualRoughness²
    float3 energyCompensation;  // 多次散射补偿，布料模型恒为 1
    float  ao;
    float3 emission;

    // ---- DFG ----
    float2 dfg;                 // (DFG1, DFG2)
    float  dfgCloth;            // 布料 / 光泽层的 DFG（查找表 b 通道）

    // ---- 清漆层（Clear Coat）----
    float  clearCoat;
    float  clearCoatPerceptualRoughness;
    float  clearCoatRoughness;
    float3 clearCoatNormalWS;

    // ---- 光泽层（Standard Sheen）----
    float3 sheenColor;
    float  sheenPerceptualRoughness;
    float  sheenRoughness;
    float  sheenDFG;
    float  sheenScaling;

    // ---- 次表面 ----
    float3 subsurfaceColor;
    float  subsurfacePower;
    float  subsurfaceDistortion;
    float  thickness;

    // ---- 各向异性 ----
    float  anisotropy;          // [-1, 1]：沿切线 / 副切线方向的粗糙度拉伸
    float3 anisotropicT;        // 世界空间各向异性切线
    float3 anisotropicB;        // 世界空间各向异性副切线
};

#endif // MINIMAX_PBR_MODEL_TYPES_INCLUDED
