#ifndef CUSTOM_FABRIC_FORWARD_INCLUDED
#define CUSTOM_FABRIC_FORWARD_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct FabricVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    float4 tangentWS  : TEXCOORD2;
    float2 uv         : TEXCOORD3;
    DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 4);
    half fogFactor    : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

FabricVaryings FabricVertex(FabricAttributes v)
{
    FabricVaryings o = (FabricVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS);
    VertexNormalInputs frame = GetVertexNormalInputs(v.normalOS, v.tangentOS);
    o.positionCS = pos.positionCS;
    o.positionWS = pos.positionWS;
    o.normalWS = frame.normalWS;
    o.tangentWS = float4(frame.tangentWS, v.tangentOS.w * GetOddNegativeScale());
    o.uv = v.uv;
    OUTPUT_LIGHTMAP_UV(v.lightmapUV, unity_LightmapST, o.lightmapUV);
    OUTPUT_SH(o.normalWS, o.vertexSH);
    o.fogFactor = ComputeFogFactor(pos.positionCS.z);
    return o;
}

struct FabricBRDF
{
    float3 N, V;
    float NoV, perceptualRoughness, roughness;
#ifdef FABRIC_SILK
    float3 T, B;
    float roughT, roughB, lambdaV;
#endif
};

FabricBRDF PrepareFabric(FabricSurface s, FabricVaryings i, float faceSign)
{
    FabricBRDF f;
    f.N = FabricNormalWS(s.normalTS, i.normalWS, i.tangentWS, faceSign);
    f.V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
    f.NoV = ClampNdotV(saturate(dot(f.N, f.V)));
    f.perceptualRoughness = PerceptualSmoothnessToPerceptualRoughness(s.smoothness);
    f.roughness = PerceptualRoughnessToRoughness(f.perceptualRoughness);
#ifdef FABRIC_SILK
    f.T = FabricTangent(f.N, i.tangentWS.xyz);
    f.B = cross(f.N, f.T);
    ConvertAnisotropyToClampRoughness(f.perceptualRoughness, _Anisotropy, f.roughT, f.roughB);
    f.lambdaV = GetSmithJointGGXAnisoPartLambdaV(dot(f.T,f.V), dot(f.B,f.V), f.NoV, f.roughT, f.roughB);
#endif
    return f;
}

// Use Unity Core's Fabric lobes with URP's direct-light normalization.
float3 FabricDirect(FabricSurface s, FabricBRDF f, Light light)
{
    float3 L = light.direction;
    float NoL = saturate(dot(f.N, L));
    if (NoL <= 0.0) return 0.0;
    float3 H = SafeNormalize(L + f.V);
    float NoH = saturate(dot(f.N, H));
#ifdef FABRIC_SILK
    float dv = PI * DV_SmithJointGGXAniso(dot(f.T,H), dot(f.B,H), NoH, f.NoV,
        dot(f.T,L), dot(f.B,L), NoL, f.roughT, f.roughB, f.lambdaV);
    float3 spec = F_Schlick(_SpecularColor.rgb, saturate(dot(L,H))) * dv;
    float diff = DisneyDiffuseNoPI(f.NoV, NoL, dot(L,f.V), f.perceptualRoughness);
#else
    float dv = D_CharlieNoPI(NoH, f.roughness) * V_Ashikhmin(NoL, f.NoV);
    float3 spec = _SpecularColor.rgb * dv;
    float diff = FabricLambertNoPI(f.roughness);
#endif
    float3 radiance = (float3)light.color * (NoL * light.distanceAttenuation * light.shadowAttenuation);
    return (s.albedo * diff + spec) * radiance;
}

#ifdef FABRIC_APPROX_FGD
#include "FabricFGDApprox.hlsl"
#endif

float3 FabricIndirect(FabricSurface s, FabricBRDF f, InputData inputData, float screenAO)
{
    float3 iblN = f.N;
    float mipRoughness = f.perceptualRoughness;
#ifdef FABRIC_SILK
    float3 grain = _Anisotropy >= 0 ? f.B : f.T;
    // The projected view direction becomes undefined when parallel to the grain.
    if (abs(dot(grain, f.V)) < 0.999999)
        GetGGXAnisotropicModifiedNormalAndRoughness(f.B, f.T, f.N, f.V, _Anisotropy,
            f.perceptualRoughness, iblN, mipRoughness);
#endif

    float3 spec;
    float diff;
#ifdef FABRIC_APPROX_FGD
    ApproximateFabricFGD(f.NoV, f.perceptualRoughness, _SpecularColor.rgb, spec, diff);
#else
    // The two linear 64x64 tables use different coordinates and normalizations.
    #ifdef FABRIC_SILK
        float2 uv = Remap01ToHalfTexelCoord(float2(sqrt(f.NoV), f.perceptualRoughness), 64);
    #else
        float2 uv = float2(f.NoV, f.perceptualRoughness);
    #endif
    float3 fgd = SAMPLE_TEXTURE2D_LOD(_FabricFGD, sampler_FabricFGD, uv, 0).rgb;
    spec = lerp(fgd.xxx, fgd.yyy, _SpecularColor.rgb);
    #ifdef FABRIC_SILK
        diff = fgd.z + 0.5;
    #else
        diff = fgd.z;
        spec *= TWO_PI;
    #endif
#endif
    float ao = min(s.ao, screenAO);
    float specAO = GetSpecularOcclusionFromAmbientOcclusion(f.NoV, ao, f.roughness);
    float3 env = GlossyEnvironmentReflection(reflect(-f.V, iblN), inputData.positionWS,
        mipRoughness, specAO, inputData.normalizedScreenSpaceUV);
    return s.albedo * inputData.bakedGI * (diff * ao) + spec * env;
}

half4 FabricFragment(FabricVaryings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    FabricSurface s = SampleFabric(i.uv);
    FabricBRDF f = PrepareFabric(s, i, IS_FRONT_VFACE(face, 1.0, -1.0));

    InputData inputData = (InputData)0;
    inputData.positionWS = i.positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    inputData.bakedGI = SAMPLE_GI(i.lightmapUV, i.vertexSH, f.N);
    half4 shadowMask = SAMPLE_SHADOWMASK(i.lightmapUV);
    Light main = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, shadowMask);
    MixRealtimeAndBakedGI(main, f.N, inputData.bakedGI);
    AmbientOcclusionFactor ssao = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);

    float3 direct = FabricDirect(s, f, main);
    // Keep the directional response per pixel even on the vertex-light quality preset.
#if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        direct += FabricDirect(s, f, GetAdditionalLight(lightIndex, i.positionWS, shadowMask));
    }
    #endif
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        direct += FabricDirect(s, f, GetAdditionalLight(lightIndex, i.positionWS, shadowMask));
    LIGHT_LOOP_END
#endif

    float3 color = direct * ssao.directAmbientOcclusion
        + FabricIndirect(s, f, inputData, ssao.indirectAmbientOcclusion) + _EmissionColor.rgb;
    half fog = InitializeInputDataFog(float4(i.positionWS, 1), i.fogFactor);
    return half4(MixFog(min(color, HALF_MAX), fog), 1);
}
#endif
