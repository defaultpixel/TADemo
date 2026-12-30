#ifndef SHEDIAO_PORTRAIT_LIGHTING_INCLUDED
#define SHEDIAO_PORTRAIT_LIGHTING_INCLUDED

// Brocade 与 Portrait 共用。OS 为模型空间，TS 为切线空间，WS 为世界空间，CS 为裁剪空间。
// 先读 Vert 和 ToWorldNormal，再看直接高光。最后一个函数只处理截帧机位的校准。
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_Irradiance);
SAMPLER(sampler_Irradiance);

struct Attributes
{
    float3 positionOS   : POSITION;
    float3 normalOS     : NORMAL;
    float4 tangentOS    : TANGENT;
    float2 uv           : TEXCOORD0; // 底布或人物贴图
    float2 embroideryUV : TEXCOORD1; // 刺绣可以独立展开
    float3 lightingUV   : TEXCOORD2; // 原机位的 (u*w, v*w, w)，随网格一起插值
};

struct Varyings
{
    float4 positionCS      : SV_POSITION;
    float4 uv              : TEXCOORD0; // xy 是 UV0，zw 是 UV1
    float3 positionWS      : TEXCOORD1;
    float3 normalWS        : TEXCOORD2;
    float4 tangentWS       : TEXCOORD3; // w 保存构建副切线所需的符号
    float3 lightingUV      : TEXCOORD4;
    float3 referenceViewWS : TEXCOORD5;
};

Varyings Vert(Attributes input)
{
    Varyings output;
    output.positionWS = TransformObjectToWorld(input.positionOS);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.tangentWS = float4(
        TransformObjectToWorldDir(input.tangentOS.xyz),
        input.tangentOS.w * GetOddNegativeScale());
    output.uv = float4(input.uv, input.embroideryUV);
    output.lightingUV = input.lightingUV;

    // 特写只改变取景。参考视线则跟随人物旋转，转到背面时与当前视线分离。
    const float3 referenceEyeOS = float3(0, 1.3819921875, -8.06231506);
    output.referenceViewWS = TransformObjectToWorldDir(referenceEyeOS - input.positionOS);
    return output;
}

// 贴图直接保存切线法线的 XY。取单位球的正 Z 半球，saturate 防止压缩误差令根号内为负。
float3 DecodeNormalRG(float2 encodedRG)
{
    float2 xy = 2.0 * encodedRG - 1.0;
    return normalize(float3(xy, sqrt(saturate(1 - dot(xy, xy)))));
}

// 用网格的 T、B、N 作为基向量。这里背面翻转整个结果，内外两层薄纱共用几何。
float3 ToWorldNormal(Varyings input, float3 normalTS, float faceSign)
{
    float3 bitangentWS = cross(input.normalWS, input.tangentWS.xyz) * input.tangentWS.w;
    return faceSign * normalize(normalTS.x * input.tangentWS.xyz
                              + normalTS.y * bitangentWS
                              + normalTS.z * input.normalWS);
}

// D 控制高光形状，V 表示可见性，F 表示角度相关的反射率。返回值已乘 NdotL。
// 本场景对可见性分母和高光峰值做了限制，避免绣线上的几个亮点压过整片布料。
float3 EvaluateDirectSpecular(float3 f0, float roughness, float NdotH, float NdotV,
                              float NdotL, float LdotH)
{
    float alpha = max(0.024, roughness * roughness);
    float denominator = (alpha * alpha - 1) * NdotH * NdotH + 1;
    float distribution = (alpha * alpha) / max(PI * denominator * denominator, 0.00001);
    float visibility = 0.5 / max(0.12, lerp(2 * NdotL * NdotV, NdotL + NdotV, alpha));

    // Schlick 五次方近似。用 F0 的绿色分量抑制极暗材质上的掠射反光。
    float grazing = 1 - LdotH;
    float3 fresnel = f0 + (saturate(f0.g * 50) - f0)
                   * (grazing * grazing * grazing * grazing * grazing);
    return min(8, distribution * visibility * fresnel) * NdotL;
}

// Unity 还原时附加的光照校准。只修正实时着色的亮度和色偏，strength = 0 时关闭。
// _Irradiance.rgb 是对数增益，A 是参考深度。_Depth.xy 保存深度起点与跨度，zw 为容差。
float3 ApplyStudioLighting(float3 liveColor, Varyings input, float3 viewWS,
                           float4 scaleBias, float4 depth, float strength)
{
    float2 referenceUV = input.lightingUV.xy / input.lightingUV.z;
    float2 atlasUV = referenceUV * scaleBias.xy + scaleBias.zw;
    float4 sampleData = SAMPLE_TEXTURE2D(_Irradiance, sampler_Irradiance, atlasUV);

    // 参考深度不匹配通常说明这里原本被遮挡。两道权重可以避免把正面的阴影投到背面。
    float depthError = abs(input.lightingUV.z - (sampleData.a * depth.y + depth.x));
    float depthWeight = 1 - smoothstep(depth.z, depth.w, depthError);
    float viewWeight = smoothstep(0.78, 0.97, dot(viewWS, input.referenceViewWS));
    float weight = depthWeight * viewWeight;

    // 编码值 128 对应增益 1，每增加 26 级增益翻倍。暗部偏置与生成校准贴图时一致。
    float3 gain = exp2((sampleData.rgb * 255.0 - 128.0) / 26.0);
    return max(0, (liveColor + 0.012) * lerp(1, gain, strength * weight) - 0.012);
}

#endif
