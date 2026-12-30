#ifndef SHEDIAO_PORTRAIT_LIGHTING_INCLUDED
#define SHEDIAO_PORTRAIT_LIGHTING_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_Irradiance); SAMPLER(sampler_Irradiance);

struct Attributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float2 embroideryUV : TEXCOORD1;
    float3 lightingUV : TEXCOORD2;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float4 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    float3 normalWS : TEXCOORD2;
    float4 tangentWS : TEXCOORD3;
    float3 lightingUV : TEXCOORD4;
    float3 referenceViewWS : TEXCOORD5;
};

Varyings Vert(Attributes v)
{
    Varyings o;
    o.positionWS = TransformObjectToWorld(v.positionOS);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
    o.uv = float4(v.uv, v.embroideryUV);
    o.lightingUV = v.lightingUV;
    o.referenceViewWS = TransformObjectToWorldDir(float3(0, 1.3819921875, -8.06231506) - v.positionOS);
    return o;
}

float3 DecodeRG(float2 rg)
{
    float2 xy = 2.0 * rg - 1.0;
    return normalize(float3(xy, sqrt(saturate(1 - dot(xy,xy)))));
}

float3 WorldNormal(Varyings i, float3 n, float side)
{
    float3 b = cross(i.normalWS, i.tangentWS.xyz) * i.tangentWS.w;
    return side * normalize(n.x * i.tangentWS.xyz + n.y * b + n.z * i.normalWS);
}

// Projective light coordinates are on the mesh. They never use the current screen position.
// The lighting map stores a bounded logarithmic ratio, with reference depth in alpha.
// Fade it out on hidden folds, the reverse view and when the camera moves around the subject.
float3 ApplyStudioLighting(float3 live, Varyings i, float3 V, float4 scaleBias, float4 depth,
                           float strength)
{
    float2 uv = i.lightingUV.xy / i.lightingUV.z;
    float4 coeff = SAMPLE_TEXTURE2D(_Irradiance, sampler_Irradiance, uv * scaleBias.xy + scaleBias.zw);
    float diff = abs(i.lightingUV.z - (coeff.a * depth.y + depth.x));
    float weight = (1 - smoothstep(depth.z, depth.w, diff)) * smoothstep(0.78,0.97,dot(V,i.referenceViewWS));
    float3 gain = exp2((coeff.rgb * 255.0 - 128.0) / 26.0);
    return max(0, (live + 0.012) * lerp(1, gain, strength * weight) - 0.012);
}

float3 DirectLobe(float3 f0, float r, float nh, float nv, float nl, float lh)
{
    float a = max(0.024, r*r);
    float d = (a*a-1) * nh * nh + 1;
    float distribution = (a*a) / max(PI * d * d, 0.00001);
    float visibility = 0.5 / max(0.12, lerp(2*nl*nv, nl+nv, a));
    float f = 1 - lh;
    float3 fresnel = f0 + (saturate(f0.g * 50) - f0) * (f*f*f*f*f);
    return min(8, distribution * visibility * fresnel) * nl;
}
#endif
