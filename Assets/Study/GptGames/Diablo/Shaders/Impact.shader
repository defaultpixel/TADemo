Shader "Ashen Vault/Impact" {
 Properties { [NoScaleOffset] _Field("Fracture masks and turbulence",2D)="white"{} }
 SubShader {
  Tags { "RenderType"="Transparent" "Queue"="Transparent+4" "RenderPipeline"="UniversalPipeline" }
  Pass {
   ZWrite Off
   Cull Off
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Field);
   SAMPLER(sampler_Field);
   struct Input {float4 p:POSITION; float2 uv:TEXCOORD0; float4 fx:TEXCOORD1; float4 tint:COLOR;};
   struct Data {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 fx:TEXCOORD1; float4 tint:COLOR;};
   Data vert(Input i){
    Data o;o.p=TransformObjectToHClip(i.p.xyz);o.uv=i.uv;o.fx=i.fx;o.tint=i.tint;return o;
   }
   half4 field(float2 uv){return SAMPLE_TEXTURE2D(_Field,sampler_Field,uv);}
   half4 frag(Data i):SV_Target{
    float2 uv=i.uv,p=2*uv-1;
    float r=length(p),kind=i.fx.x,t=i.fx.y,seed=i.fx.z;
    float4 c=i.tint;
    if(kind<.5){
     // The fracture field stays still while the luminous front moves.
     float4 mask=field(uv);
     float edge=saturate((1-r)*5);
     float spread=saturate((sqrt(saturate(t*8.7))-r)*10+.22);
     float glow=exp(-t*2.95);
     float pulse=mask.r*(.6+.92*mask.a)+.62*mask.g;
     float charred=saturate(1.21-r*1.47+.74*(mask.b-.5));
     float fade=1-smoothstep(1.25,2.55,t);
     float3 coal=float3(.024,.013,.009)*(.38+mask.a);
     float3 light=c.rgb*glow*pulse*(.68+1.22*mask.b);
     float3 rock=lerp(coal,.003,mask.r);
     return half4(rock+light,saturate(charred*.75+mask.r+mask.g*1.4)*spread*edge*fade);
    }
    if(kind<1.5){
     // Torus of stone dust with a hot, broken rim.
     float4 n=field(uv*.96+seed);
     float d=abs(r-.72+.17*(n.b-.5)+.074*(n.a-.5));
     float lip=saturate(1-d*20);
     float ash=saturate(1-d*5.3)*saturate(1.7*n.a-.26);
     return half4(lerp(c.rgb*.13,c.rgb,lip*lip),saturate(ash+.5*lip)*c.a);
    }
    if(kind<2.5){
     float2 drift=float2(seed,-t*.143+seed*.65);
     float4 low=field(uv*.62+drift);
     float4 hi=field(uv*1.25+drift+low.ba*.135);
     float density=low.a*.61+hi.b*.39;
     float vol=saturate(1-dot(p,p));
     float shape=smoothstep(.08,.68,vol*density*(2.25-t*1.11));
     float shadow=saturate(.37+.53*uv.y+.7*(low.b-.43)-.26*hi.a);
     float3 base=lerp(float3(.051,.036,.028),float3(.34,.29,.235),shadow);
     float scattering=exp(-4.2*t)*(1.1-uv.y)*(.22+.92*hi.a);
     return half4(base+c.rgb*scattering,c.a*shape*(.49+.51*vol));
    }
    if(kind<3.5){
     float f=saturate(1-dot(p,p));
     return half4(c.rgb*(.15+f*f),c.a*f*f);
    }
    if(kind<4.5){
     float4 g=field(float2(uv.x*.61+seed,uv.y*1.4));
     float band=saturate(1-abs(p.y+.105*(g.b-.5)));
     float edge=saturate(1-abs(p.y-.68)*11);
     float a=saturate((band*.66+edge)*(.63+g.a)*c.a);
     return half4(c.rgb*(.38+edge+band*.67),a);
    }
    if(kind<5.5){
     float4 g=field(uv);
     float vein=g.r*smoothstep(0,.82,t);
     float rim=saturate(1-abs(.93-r+.019*(g.a-.5))*49);
     float wash=saturate(1-r)*(.35+g.a)*t;
     return half4(c.rgb*(.42+rim+.6*vein),c.a*(.86*rim+.64*vein+.47*wash)*saturate((1-r)*17));
    }
    float thin=saturate(1-abs(p.x));
    return half4(c.rgb*(.52+thin),thin*saturate(1-abs(p.y))*c.a);
   }
   ENDHLSL
  }
 }
}