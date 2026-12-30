Shader "GhostOf/Autumn Studio"
{
    Properties
    {
        _Background ("Defocused set",2D)="gray"{}
        _Bare ("Empty set",2D)="gray"{}
        _Detail ("Focused leaf carpet",2D)="gray"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "GosakuStudio.hlsl"
            TEXTURE2D(_Background); SAMPLER(sampler_Background);
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            TEXTURE2D(_Bare);
            struct V { float4 positionCS:SV_POSITION; float3 scene:TEXCOORD0; };
            V Vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.positionCS=TransformObjectToHClip(p);
                o.scene=TransformObjectToWorld(p);
                return o;
            }
            float4 Frag(V p):SV_Target
            {
                if (_GosakuMode>=5.5 && _GosakuMode<6.5) return 0;
                if (_GosakuMode>=1.5) return float4(.19,.205,.235,1);
                // A fixed camera centre allows the plate and depth-writing leaves to stay
                // in registration in each optical close-up, including the full-body view.
                float3 ray=p.scene-_WorldSpaceCameraPos;
                float2 upright=float2(.9998195,.01899885);
                float w=dot(ray.yz,float2(-upright.y,upright.x));
                float2 uv=saturate(.5 + float2(1.36293227*ray.x,-2.42299152*dot(ray.yz,upright))/max(.01,w));
                float3 c=SAMPLE_TEXTURE2D(_Background,sampler_Background,uv).rgb;
                float t=(uv.y*2160-1468)/692;
                float3 fine=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,float2(uv.x,t)).rgb;
                c=lerp(c,fine,saturate(t*70));
                if (_GosakuRawMaples>.5) c=SAMPLE_TEXTURE2D(_Bare,sampler_Background,uv).rgb;
                return float4(Display(c),1);
            }
            ENDHLSL
        }
    }
}
