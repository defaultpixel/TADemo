Shader "Red Vigil/Quiet Studio"
{
    Properties
    {
        [ToggleUI] _Ground ("Receive ground shadows",Float)=0
        _Tint ("Warm plaster",Color)=(.265,.226,.178,1)
        [NoScaleOffset] _Dust ("Surface grain",2D)="gray"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+30" }
        Pass
        {
            Name "Studio"
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Ground;
            CBUFFER_END
            TEXTURE2D(_Dust); SAMPLER(sampler_Dust);
            struct VertexOut { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 local:TEXCOORD1; };
            VertexOut Vert(float4 p:POSITION)
            {
                VertexOut o;
                o.world=TransformObjectToWorld(p.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.local=p.xyz;
                return o;
            }
            float BootOcclusion(float2 p,float2 shift,float angle)
            {
                p-=shift;
                float2 q=float2(cos(angle)*p.x+sin(angle)*p.y,-sin(angle)*p.x+cos(angle)*p.y);
                q*=float2(11.0,5.95);
                return exp(-dot(q,q)*.86);
            }
            half4 Frag(VertexOut i):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(i.clip);

                float2 p=uv-.5;
                p.x*=_ScaledScreenParams.x/_ScaledScreenParams.y;
                float4 dust=SAMPLE_TEXTURE2D(_Dust,sampler_Dust,p*1.61+float2(.1,.2));
                float4 fine=SAMPLE_TEXTURE2D(_Dust,sampler_Dust,p*4.43);
                float2 r=(p-float2(.01,.215))*float2(2.42,2.17);
                float glow=exp2(-dot(r,r)*1.81);
                float m=dot(dust-.5,float4(.28,.09,.034,.09))+(fine.g-.5)*.077;
                float3 studio=float3(.002,.00185,.0014)+_Tint.rgb*(.078+glow*.94)*(.97+1.3*m);
                if(_Ground>.5)
                {
                    Light light=GetMainLight(TransformWorldToShadowCoord(i.world,false));
                    float2 g=i.local.xz;
                    float dark=BootOcclusion(g,float2(-.262,-.041),-.52)+BootOcclusion(g,float2(.264,.016),.41);
                    float shade=lerp(.39,1,light.shadowAttenuation)*(1.0-.88*saturate(dark));
                    float detail=SAMPLE_TEXTURE2D(_Dust,sampler_Dust,g*1.7).b-.5;
                    float radius=dot(g,g);
                    float3 floorColour=float3(.022,.013,.0082)*(1+detail*.2+m);
                    floorColour*=shade*(.71+.29*exp2(-radius*1.8))*(1-.47*exp2(-radius*6.1));
                    studio=lerp(studio,floorColour,1-smoothstep(.48,5.12,radius));
                }
                return half4(studio,1.0);
            }
            ENDHLSL
        }
    }
}
