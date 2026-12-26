#ifndef CUSTOM_FABRIC_DEPTH_INCLUDED
#define CUSTOM_FABRIC_DEPTH_INCLUDED
#ifdef FABRIC_SHADOW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float3 _LightPosition;
#endif

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
#ifdef FABRIC_NORMALS
    float3 normalWS : TEXCOORD1;
    float4 tangentWS : TEXCOORD2;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

DepthVaryings DepthVertex(FabricAttributes v)
{
    DepthVaryings o = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.uv = v.uv;
#ifdef FABRIC_SHADOW
    float3 pos = TransformObjectToWorld(v.positionOS);
    float3 n = TransformObjectToWorldNormal(v.normalOS);
    #ifdef _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 L = SafeNormalize(_LightPosition - pos);
    #else
        float3 L = _LightDirection;
    #endif
    // For a two-sided sheet project L onto the normal axis. This bias
    // direction is identical for +/-n and goes to zero at grazing angles.
    // A hard flip here pulls adjacent vertices apart across a fold.
    // Leave the vector unnormalized so the offset stays continuous.
    if (_CullMode == 0) n *= dot(n, L);
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos, n, L)));
#else
    o.positionCS = TransformObjectToHClip(v.positionOS);
#endif
#ifdef FABRIC_NORMALS
    VertexNormalInputs frame = GetVertexNormalInputs(v.normalOS, v.tangentOS);
    o.normalWS = frame.normalWS;
    o.tangentWS = float4(frame.tangentWS, v.tangentOS.w * GetOddNegativeScale());
#endif
    return o;
}

float4 DepthFragment(DepthVaryings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
#if defined(_ALPHATEST_ON) || defined(FABRIC_NORMALS)
    FabricSurface s = SampleFabric(i.uv);
#endif
#ifdef FABRIC_NORMALS
    float3 n = FabricNormalWS(s.normalTS, i.normalWS, i.tangentWS, IS_FRONT_VFACE(face, 1.0, -1.0));
    #ifdef _GBUFFER_NORMALS_OCT
        n = PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5));
    #endif
    return float4(n, 0);
#else
    return i.positionCS.zzzz;
#endif
}
#endif
