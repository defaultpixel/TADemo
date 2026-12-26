Shader "Meridian/Cinder"{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent"}
  ZWrite Off Cull Off Blend One OneMinusSrcAlpha
  Pass{
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V{float4 p:POSITION;float4 uv:TEXCOORD0;float4 c:COLOR;};
   struct F{float4 p:SV_POSITION;float4 uv:TEXCOORD0;float4 c:COLOR;};
   F vert(V v){F o;o.p=TransformObjectToHClip(v.p.xyz);o.uv=v.uv;o.c=v.c;return o;}
   float hash(float2 p){
      float3 q=frac(p.xyx*float3(.1031,.1030,.0973));q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p){
     float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
     return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   half4 frag(F f):SV_Target{
     float2 p=f.uv.xy;float t=f.uv.z;float k=f.uv.w;
     float radius=length(p);
     if(k>2.5)return half4(f.c.rgb*f.c.a,f.c.a);
     float2 uv=p*3.7+float2(.4,-1.4)*t;
     float n=noise(uv)*.56+noise(uv*2.05+t*1.62)*.29+noise(uv*5.2-t)*.15;
     if(k>1.5){
        float band=abs(radius-.86-.07*(n-.5));
        float wave=(.16*saturate(1-band*7)+1.4*saturate(1-band*59))*(1-t)*(1-t);
        return half4(f.c.rgb*wave*(.37+n),0);
     }
     if(k>.5){
        float a=atan2(p.y,p.x);
        float spoke=pow(saturate(.5+.5*cos(a*6+2*n)),6);
        float mask=saturate(.51-radius+spoke*.38+.24*(n-.5));
        return half4(f.c.rgb*(mask+mask*mask*7)*(1-t),0);
     }
     float smoke=saturate((.69-radius+.83*(n-.46))*4)*saturate(1.1-t)*f.c.a;
     float heat=pow(saturate(1-2.1*t),2)*saturate((n+.27-radius)*2.3);
     float3 soot=lerp(float3(.025,.032,.044),float3(.205,.245,.284),n*n);
     return half4(smoke*(soot+heat*f.c.rgb*3.1),smoke);
   }
   ENDHLSL
  }
 }
}