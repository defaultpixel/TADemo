Shader "Study/Animation/Contact"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Var {float4 p:SV_POSITION;half2 uv:TEXCOORD0;};
            Var V(float3 p:POSITION,float2 uv:TEXCOORD0){
                Var o;o.p=TransformObjectToHClip(p);o.uv=uv*2-1;return o;
            }
            half4 F(Var i):SV_Target{
                half s=saturate(1-dot(i.uv,i.uv));return half4(.007,.010,.021,s*s*.61);
            }
            ENDHLSL
        }
    }
}
