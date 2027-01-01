Shader "Study/Animation/Cloudsea"
{
    Properties { [MainTexture] _BaseMap("Horizon",2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Var{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            Var V(float3 p:POSITION,float2 uv:TEXCOORD0) {
                Var o;o.pos=TransformObjectToHClip(p);o.uv=uv;return o;
            }
            half4 F(Var i):SV_Target {
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                return half4(c*lerp(1.0h,.66h,smoothstep(.76h,1.0h,i.uv.y)),1);
            }
            ENDHLSL
        }
    }
}
