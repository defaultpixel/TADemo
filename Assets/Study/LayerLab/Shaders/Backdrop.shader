Shader "LayerLab/Viewing Room"
{
    Properties
    {
        _Layout ("Center Y / radius / interval / aspect",Vector) = (0.56,0.224,0.318,1.77778)
        _Count ("Visible subjects",Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Layout;
                float _Count;
            CBUFFER_END
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos);
                o.uv = pos.xy + 0.5;
                return o;
            }
            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 p = uv - float2(.5,_Layout.x);
                if (_Count > 1.5) p.x -= _Layout.z * clamp(round(p.x/_Layout.z), -1.0, 1.0);
                p *= float2(_Layout.w,1.0) / _Layout.y;
                // 摄影棚渐变和接触阴影只出现在背景上，不参与材质误差计算。
                float ground = 1.0-smoothstep(-1.34,-.57,p.y);
                float3 base = float3(.0058,.0081,.0125);
                float falloff = exp(-2.1*(uv.y-.56)*(uv.y-.56)-.88*(uv.x-.5)*(uv.x-.5));
                float3 wall = float3(.011,.017,.024)*falloff + float3(.018,.023,.030)*exp(-.9*dot(p,p));
                float3 floor = float3(.031,.043,.057)*exp(-2.6*abs(p.y+.84))*falloff;
                float3 room = base + lerp(wall,floor,ground);
                float2 s=(p+float2(-.11,1.016))*float2(1.16,7.1);
                float shadow=exp(-dot(s,s))*.73;
                float2 contact=(p+float2(.0,.998))*float2(3.0,26.0);
                shadow += .52*exp(-dot(contact,contact));
                room *= 1.0-min(.945,shadow);
                float fade = smoothstep(.025,.24,uv.y)*(1.0-.67*smoothstep(.76,.99,uv.y));
                room = lerp(float3(.0048,.0069,.0101),room,fade);
                float grain = frac(52.982*frac(dot(input.pos.xy,float2(.06711,.005837))))-.5;
                return float4(room + grain*.00098,1);
            }
            ENDHLSL
        }
    }
}
