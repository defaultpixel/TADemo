#ifndef LAYER_LAB_PASS
#define LAYER_LAB_PASS
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
TEXTURE2D(_Slopes); SAMPLER(sampler_Slopes);
TEXTURECUBE(_Studio); SAMPLER(sampler_Studio);
CBUFFER_START(UnityPerMaterial)
    float4 _EnvRotation;
    float _Blend, _Varnish, _RoughnessShift, _Environment;
    float _Exposure, _Presentation, _View, _NormalScale;
CBUFFER_END

#include "LabLayers.hlsl"

struct LabAttributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
};
struct LabVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 tangentWS : TEXCOORD2;
    float2 uv : TEXCOORD3;
};

LabVaryings LabVertex(LabAttributes v)
{
    LabVaryings o;
    o.positionWS = TransformObjectToWorld(v.positionOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
    o.uv = v.uv;
    return o;
}

LabContext LabPrepare(LabVaryings v)
{
    LabContext c;
    c.N = SafeNormalize(v.normalWS);
    c.T = SafeNormalize(v.tangentWS.xyz - c.N * dot(c.N, v.tangentWS.xyz));
    c.B = cross(c.N, c.T) * v.tangentWS.w;
    c.V = GetWorldSpaceNormalizeViewDir(v.positionWS);
    Light key = GetMainLight();
    c.L = key.direction;
    c.H = SafeNormalize(c.V + c.L);
    c.key = key.color * key.distanceAttenuation;
    c.uv = v.uv;
    return c;
}

LabFields LabSample(float2 uv, bool usePattern, bool useSlopes)
{
    LabFields f;
    f.pattern = 0.5;
    if (usePattern) f.pattern = SAMPLE_TEXTURE2D(_Pattern,sampler_Pattern,uv);
    f.slopes = 0.0;
    // useSlopes 只接收编译期常量。低档不发起第二次材质贴图采样。
    if (useSlopes)
        f.slopes = (SAMPLE_TEXTURE2D(_Slopes,sampler_Slopes,uv) * 2.0 - 1.0) * _NormalScale;
    return f;
}

float3 LabDisplay(float3 linearLight)
{
    float3 x = max(linearLight * _Exposure,0.0);
    // 展台用中性压肩曲线，关闭 Presentation 即可输出线性 HDR 给外部后处理。
    float3 over = max(0.0, x - .56);
    return lerp(x, min(.56,x) + .44 * over / (.44 + over), _Presentation);
}
#endif
