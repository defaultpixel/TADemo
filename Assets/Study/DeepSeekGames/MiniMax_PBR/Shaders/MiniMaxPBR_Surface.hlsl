#ifndef MINIMAX_PBR_SURFACE_INCLUDED
#define MINIMAX_PBR_SURFACE_INCLUDED

// =============================================================================
// MiniMax PBR · 表面着色框架（URP Forward / Forward+）
//
// 光照单位约定（Filament 的做法）：
//   光源辐亮度 = URP 的 light.color × intensity（不含 π）
//   BRDF 的漫反射项带 1/π，所以强度为 π 的方向光会让白色漫反射面在正入射时输出 1.0
//
// 管线接口（仅数据/空间变换，不含 Unity 的 BRDF）：
//   Core.hlsl            —— 坐标变换、UnpackNormalScale 等工具
//   RealtimeLights.hlsl  —— Light 结构、GetMainLight / GetAdditionalLight、阴影采样、
//                           LIGHT_LOOP_BEGIN/END（Forward+ 集群循环）
//
// 每个着色模型必须在 include 本文件之前提供：
//   void MiniMaxPBR_GetMaterialParams(MiniMaxPBRVaryings input, inout MiniMaxPBRPixelParams pixel);
//   void MiniMaxPBR_ModelLight(MiniMaxPBRPixelParams pixel, float3 L, float3 radiance, float occlusion,
//                              inout float3 diffuse, inout float3 specular);
//   void MiniMaxPBR_ModelIBL(MiniMaxPBRPixelParams pixel,
//                            out float3 indirectDiffuse, out float3 indirectSpecular);
//
// 并在 .shader 里声明本文件用到的材质量：
//   TEXTURE2D(_BaseMap) / sampler_BaseMap / _BaseMap_ST、TEXTURE2D(_ORMMap) / sampler_ORMMap、
//   TEXTURE2D(_NormalMap) / sampler_NormalMap、_NormalScale、_EmissionColor、_DebugMode
// =============================================================================

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
#include "MiniMaxPBR_Common.hlsl"
#include "MiniMaxPBR_ModelTypes.hlsl"

MiniMaxPBRVaryings MiniMaxPBR_Vertex(MiniMaxPBRAttributes input)
{
    MiniMaxPBRVaryings output = (MiniMaxPBRVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);

    VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    output.positionCS = positionInputs.positionCS;
    output.positionWS = positionInputs.positionWS;
    output.normalWS = normalInputs.normalWS;
    output.tangentWS = float4(normalInputs.tangentWS, input.tangentOS.w);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = TransformWorldToShadowCoord(positionInputs.positionWS, false);
#endif
    return output;
}

float4 MiniMaxPBR_Fragment(MiniMaxPBRVaryings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);

#if defined(_ALPHATEST_ON)
    float clipAlpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a;
    clip(clipAlpha - _Cutoff);
#endif

    MiniMaxPBRPixelParams pixel = (MiniMaxPBRPixelParams)0;

    // ---------------- 几何：法线（Gram-Schmidt 正交化 + 负缩放手性 + 切线空间法线贴图）+ 视线 ----------------
    float3 Ng = MiniMaxPBR_SafeNormalize(input.normalWS, float3(0.0, 1.0, 0.0));
    float3 T = input.tangentWS.xyz;
    T = MiniMaxPBR_SafeNormalize(T - Ng * dot(Ng, T), float3(1.0, 0.0, 0.0));
    float sgn = input.tangentWS.w * GetOddNegativeScale();
    float3 B = cross(Ng, T) * sgn;

    float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalScale);
    float3 N = MiniMaxPBR_SafeNormalize(normalTS.x * T + normalTS.y * B + normalTS.z * Ng, Ng);

    // 双面材质（_Cull = Off）背面翻转法线与几何法线
    if (!isFrontFace)
    {
        N = -N;
        Ng = -Ng;
    }

    pixel.normalWS = N;
    pixel.geometricNormalWS = Ng;
    pixel.tangentWS = T;
    pixel.bitangentWS = B;
    pixel.frontFace = isFrontFace;
    pixel.viewWS = MiniMaxPBR_SafeNormalize(GetWorldSpaceViewDir(input.positionWS), float3(0.0, 0.0, 1.0));
    pixel.NoV = MiniMaxPBR_ClampNoV(dot(N, pixel.viewWS));

    // 场景里没有 MiniMaxPBREnvironment 组件时 _MiniMaxPBR_EnvParams.z（查找表边长）为 0：
    // 自动回退到 URP 的 ReflectionProbe / SH 环境数据。
    pixel.iblValid = step(1e-6, _MiniMaxPBR_EnvParams.z);

    // ---------------- 材质参数（模型实现）----------------
    MiniMaxPBR_GetMaterialParams(input, pixel);

    // ---------------- 阴影坐标（级联与屏幕空间阴影必须逐像素计算）----------------
    float4 shadowCoord = float4(0.0, 0.0, 0.0, 1.0);
#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
#endif

    float3 directDiffuse = float3(0.0, 0.0, 0.0);
    float3 directSpecular = float3(0.0, 0.0, 0.0);

    // ---------------- 主光（方向光，阴影由 URP 阴影贴图提供）----------------
    {
        Light mainLight = GetMainLight(shadowCoord, true, false);
        MiniMaxPBR_ModelLight(pixel, normalize(mainLight.direction),
                              mainLight.color * mainLight.distanceAttenuation,
                              mainLight.shadowAttenuation,
                              directDiffuse, directSpecular);
    }

    // ---------------- 附加光 ----------------
#if defined(_ADDITIONAL_LIGHTS)
    {
        MiniMaxPBRInputData inputData;
        inputData.positionWS = input.positionWS;
        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
        half4 shadowMask = half4(1.0, 1.0, 1.0, 1.0);

#if USE_CLUSTER_LIGHT_LOOP
        // Forward+：集群之外的方向光单独遍历
        for (uint dirIndex = 0u; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
        {
            Light light = GetAdditionalLight(dirIndex, input.positionWS, shadowMask, true);
            MiniMaxPBR_ModelLight(pixel, normalize(light.direction),
                                  light.color * light.distanceAttenuation, light.shadowAttenuation,
                                  directDiffuse, directSpecular);
        }
#endif

        int lightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask, true);
            MiniMaxPBR_ModelLight(pixel, normalize(light.direction),
                                  light.color * light.distanceAttenuation, light.shadowAttenuation,
                                  directDiffuse, directSpecular);
        LIGHT_LOOP_END
    }
#endif

    // ---------------- 间接光 ----------------
    float3 indirectDiffuse = float3(0.0, 0.0, 0.0);
    float3 indirectSpecular = float3(0.0, 0.0, 0.0);
    if (pixel.iblValid > 0.5)
    {
        MiniMaxPBR_ModelIBL(pixel, indirectDiffuse, indirectSpecular);
    }
    else
    {
        MiniMaxPBR_EvaluateFallbackIBL(pixel.normalWS, pixel.viewWS, pixel.NoV, pixel.diffuseColor, pixel.f0,
                                       pixel.perceptualRoughness, pixel.roughness, pixel.ao,
                                       indirectDiffuse, indirectSpecular);
    }

    float3 color = directDiffuse + directSpecular + indirectDiffuse + indirectSpecular + pixel.emission;
    color = MixFog(color, input.fogFactor);

    // ---------------- 调试视图 ----------------
    int debugMode = (int)(_DebugMode + 0.5);
    if (debugMode != 0)
    {
        if (debugMode == 1)       color = pixel.baseColor;
        else if (debugMode == 2)  color = pixel.metallic;
        else if (debugMode == 3)  color = pixel.perceptualRoughness;
        else if (debugMode == 4)  color = pixel.normalWS * 0.5 + 0.5;
        else if (debugMode == 5)  color = pixel.f0;
        else if (debugMode == 6)  color = directDiffuse;
        else if (debugMode == 7)  color = directSpecular;
        else if (debugMode == 8)  color = indirectDiffuse;
        else if (debugMode == 9)  color = indirectSpecular;
        else if (debugMode == 10) color = pixel.energyCompensation * 0.5;
        else if (debugMode == 11) color = pixel.subsurfaceColor;
        else if (debugMode == 12) color = pixel.thickness;
        else if (debugMode == 13) color = pixel.subsurfacePower;
        // 14 / 15 与 4 一样按 0.5 + 0.5·v 编码（各向异性切线帧有负分量）
        else if (debugMode == 14) color = pixel.anisotropicT * 0.5 + 0.5;
        else if (debugMode == 15) color = pixel.anisotropicB * 0.5 + 0.5;
        else if (debugMode == 16) color = pixel.clearCoat;
        else if (debugMode == 17) color = pixel.sheenColor;
        else if (debugMode == 18) color = pixel.ao;
    }

    return float4(color, 1.0);
}

#endif // MINIMAX_PBR_SURFACE_INCLUDED
