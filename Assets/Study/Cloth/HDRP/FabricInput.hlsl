#ifndef CUSTOM_FABRIC_INPUT_INCLUDED
#define CUSTOM_FABRIC_INPUT_INCLUDED

// Keep Core's GGX denominator and probe mip calculation in float on mobile.
#define PREFER_HALF 0
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"

TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
TEXTURE2D(_MaskMap);   SAMPLER(sampler_MaskMap);
TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
TEXTURE2D(_ThreadMap); SAMPLER(sampler_ThreadMap);
TEXTURE2D(_FuzzMap);   SAMPLER(sampler_FuzzMap);
#ifndef FABRIC_APPROX_FGD
TEXTURE2D(_FabricFGD); SAMPLER(sampler_FabricFGD);
#endif

CBUFFER_START(UnityPerMaterial)
    float4 _BaseUVScaleTransform;
    float4 _ThreadUVScaleTransform;
    float4 _BaseColor;
    float4 _SpecularColor;
    float4 _EmissionColor;
    float _SmoothnessMin, _SmoothnessMax, _NormalMapStrength;
#ifdef FABRIC_SILK
    float _Anisotropy;
#endif
    float _UseThreadMap, _ThreadAOStrength, _ThreadNormalStrength, _ThreadSmoothnessScale;
    float _FuzzMapUVScale, _FuzzStrength, _Cutoff, _CullMode;
CBUFFER_END

struct FabricAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 tangentOS  : TANGENT;
    float2 uv         : TEXCOORD0;
    float2 lightmapUV : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct FabricSurface
{
    float3 albedo;
    float3 normalTS;
    float smoothness;
    float ao;
};

float3 FabricNormalStrength(float3 n, float strength)
{
    return SafeNormalize(float3(n.xy * strength, lerp(1.0, n.z, saturate(strength))));
}

// Shared with the auxiliary passes so fuzz and thread coverage agree at cut edges.
// Unused surface channels and samples are stripped from depth/shadow variants.
FabricSurface SampleFabric(float2 uv)
{
    float2 baseUV = uv * _BaseUVScaleTransform.xy + _BaseUVScaleTransform.zw;
    float2 threadUV = uv * _ThreadUVScaleTransform.xy + _ThreadUVScaleTransform.zw;

    float4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, baseUV) * _BaseColor;
    float fuzz = SAMPLE_TEXTURE2D(_FuzzMap, sampler_FuzzMap, threadUV * _FuzzMapUVScale).r;
    base = saturate(base + fuzz * _FuzzStrength);

    float4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, baseUV);
    float3 n = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, baseUV));
    FabricSurface s;
    s.ao = mask.g;
    s.smoothness = lerp(_SmoothnessMin, _SmoothnessMax, mask.a);
    s.normalTS = FabricNormalStrength(n, _NormalMapStrength);

    if (_UseThreadMap > 0.5)
    {
        float4 thread = SAMPLE_TEXTURE2D(_ThreadMap, sampler_ThreadMap, threadUV);
        base.a *= thread.r;
        s.ao *= lerp(1.0, thread.r, saturate(_ThreadAOStrength));
        s.smoothness = saturate(s.smoothness + (thread.b * 2.0 - 1.0) * saturate(_ThreadSmoothnessScale));

        float2 xy = thread.ag * 2.0 - 1.0;
        float3 detail = float3(xy, sqrt(saturate(1.0 - dot(xy, xy))));
        detail = FabricNormalStrength(detail, _ThreadNormalStrength);
        s.normalTS = SafeNormalize(BlendNormalRNM(s.normalTS, detail));
    }
#ifdef _ALPHATEST_ON
    clip(base.a - _Cutoff);
#endif
    s.albedo = base.rgb * s.ao;
#ifdef _ENERGY_CONSERVING_SPECULAR
    s.albedo *= 1.0 - Max3(_SpecularColor.r, _SpecularColor.g, _SpecularColor.b);
#endif
#ifndef FABRIC_SILK
    s.smoothness *= 0.6;
#endif
    return s;
}

float3 FabricTangent(float3 n, float3 t)
{
    t -= n * dot(n, t);
    if (dot(t, t) < 1e-8)
        t = cross(abs(n.z) < 0.99 ? float3(0,0,1) : float3(0,1,0), n);
    return normalize(t);
}

// The source flips the normal axis only. Preserve both texture axes on the back.
float3 FabricNormalWS(float3 normalTS, float3 normalWS, float4 tangentWS, float faceSign)
{
    float3 n = normalize(normalWS);
    float3 t = FabricTangent(n, tangentWS.xyz);
    float3 b = cross(n, t) * (tangentWS.w < 0 ? -1.0 : 1.0);
    return SafeNormalize(TransformTangentToWorld(normalTS, float3x3(t, b, n * faceSign)));
}

#endif
