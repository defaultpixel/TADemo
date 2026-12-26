#ifndef MINIMAX_PBR_PASSES_INCLUDED
#define MINIMAX_PBR_PASSES_INCLUDED

// =============================================================================
// MiniMax PBR · 辅助通道（ShadowCaster / DepthOnly / DepthNormals）
// 只用到 URP 的空间变换、阴影偏移工具和法线打包约定，不涉及 BRDF。
// =============================================================================

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
#include "MiniMaxPBR_Common.hlsl"

// URP 渲染阴影贴图时设置的全局量（阴影投射方向 / 点光位置）
float3 _LightDirection;
float3 _LightPosition;

struct MiniMaxPBRDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct MiniMaxPBRDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float4 tangentWS  : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// ---------------- ShadowCaster ----------------
MiniMaxPBRDepthVaryings MiniMaxPBR_ShadowVertex(MiniMaxPBRDepthAttributes input)
{
    MiniMaxPBRDepthVaryings output = (MiniMaxPBRDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif

    // 阴影偏移在投射端应用（沿法线内缩 + 沿光方向偏移）
    positionWS = ApplyShadowBias(positionWS, normalWS, lightDirectionWS);
    float4 positionCS = TransformWorldToHClip(positionWS);

    // 钳到近裁剪面，避免方向光阴影贴图近平面之外被裁掉
#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
#endif

    output.positionCS = positionCS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.normalWS = normalWS;
    return output;
}

half4 MiniMaxPBR_ShadowFragment(MiniMaxPBRDepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
#if defined(MINIMAX_PBR_UNLIT_SHADOW_CATCHER)
    if (_ShadowMultiplier > 0.5)
        clip(-1.0);
#endif
#if defined(_ALPHATEST_ON)
    float alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a;
    clip(alpha - _Cutoff);
#endif
    return half4(0.0, 0.0, 0.0, 0.0);
}

// ---------------- DepthOnly ----------------
MiniMaxPBRDepthVaryings MiniMaxPBR_DepthVertex(MiniMaxPBRDepthAttributes input)
{
    MiniMaxPBRDepthVaryings output = (MiniMaxPBRDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);

    VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.normalWS = normalInputs.normalWS;
    output.tangentWS = float4(normalInputs.tangentWS, input.tangentOS.w);
    return output;
}

half4 MiniMaxPBR_DepthFragment(MiniMaxPBRDepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
#if defined(MINIMAX_PBR_UNLIT_SHADOW_CATCHER)
    if (_ShadowMultiplier > 0.5)
        clip(-1.0);
#endif
#if defined(_ALPHATEST_ON)
    float alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a;
    clip(alpha - _Cutoff);
#endif
    return half4(0.0, 0.0, 0.0, 0.0);
}

// ---------------- DepthNormals（供 SSAO 使用，支持法线贴图与双面翻转）----------------
half4 MiniMaxPBR_DepthNormalsFragment(MiniMaxPBRDepthVaryings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
#if defined(MINIMAX_PBR_UNLIT_SHADOW_CATCHER)
    if (_ShadowMultiplier > 0.5)
        clip(-1.0);
#endif
#if defined(_ALPHATEST_ON)
    float alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a;
    clip(alpha - _Cutoff);
#endif

    float3 N = MiniMaxPBR_SafeNormalize(input.normalWS, float3(0.0, 1.0, 0.0));
#if !defined(MINIMAX_PBR_NO_NORMALMAP)
    float3 T = MiniMaxPBR_SafeNormalize(input.tangentWS.xyz - N * dot(N, input.tangentWS.xyz), float3(1.0, 0.0, 0.0));
    float sgn = input.tangentWS.w * GetOddNegativeScale();
    float3 B = cross(N, T) * sgn;
    float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv), _NormalScale);
    N = MiniMaxPBR_SafeNormalize(normalTS.x * T + normalTS.y * B + normalTS.z * N, N);
#endif
    if (!isFrontFace)
        N = -N;

    return half4(PackNormalWSToTexture(N), 0.0);
}

#endif // MINIMAX_PBR_PASSES_INCLUDED
