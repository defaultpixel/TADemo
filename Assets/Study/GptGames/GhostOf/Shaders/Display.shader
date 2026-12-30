Shader "GhostOf/Rec709 Display"
{
    Properties { [PerRendererData] _MainTex("Studio buffer",2D)="black"{}
        [Toggle] _Data ("Display channel values directly",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Data;
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);o.uv=uv;return o;
            }
            float4 Frag(V i):SV_Target
            {
                float3 c=saturate(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb);
                float3 x=SRGBToLinear(c);
                if (_Data>.5) return float4(x,1);
                float3 signal=lerp(x*4.5,1.099*pow(max(0,x),.45)-.099,step(.018,x));
                return float4(SRGBToLinear(saturate(signal)),1);
            }
            ENDHLSL
        }
    }
}
