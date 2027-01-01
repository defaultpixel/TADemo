#include "LabPass.hlsl"
float3 _LightDirection;
float3 _LightPosition;

float4 LabDepth(LabAttributes v) : SV_POSITION
{
    return TransformObjectToHClip(v.positionOS);
}

float4 LabShadow(LabAttributes v) : SV_POSITION
{
    float3 pos = TransformObjectToWorld(v.positionOS);
    float3 n = TransformObjectToWorldNormal(v.normalOS);
    #ifdef _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 l = SafeNormalize(_LightPosition - pos);
    #else
        float3 l = _LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos,n,l)));
}

half4 LabWriteDepth() : SV_Target { return 0; }
