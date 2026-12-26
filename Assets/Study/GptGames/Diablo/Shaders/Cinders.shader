Shader "Ashen Vault/Cinders" {
Properties {
 [HDR] _Tint("Light",Color)=(1,1,1,1)
 _Mode("0 ribbon 1 fire 2 dust 3 shadow 4 coals 5 echo",Float)=0
}
SubShader{
 Tags{"RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;
 float _Mode;
 CBUFFER_END
 struct Attribute{float4 positionOS:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float4 color:COLOR;};
 struct Varying{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float seed:TEXCOORD1;float3 world:TEXCOORD2;float3 normal:TEXCOORD3;float height:TEXCOORD4;};
 Varying vert(Attribute i){
  Varying o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;
  o.world=TransformObjectToWorld(i.positionOS.xyz);o.normal=TransformObjectToWorldNormal(i.normal);o.height=i.positionOS.y;
  o.color=i.color*_Tint;o.seed=dot(GetObjectToWorldMatrix()._m03_m23,float2(10.43,5.72));return o;
 }
 float hash21(float2 p){float3 q=frac(p.xyx*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
 float n(float2 p){
  float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
  return lerp(lerp(hash21(a),hash21(a+float2(1,0)),b.x),lerp(hash21(a+float2(0,1)),hash21(a+1),b.x),b.y);
 }
 half4 frag(Varying i):SV_Target{
  float2 u=i.uv;float4 c=i.color;
  if(_Mode<.5) return c;
  float2 p=2*u-1;
  if(_Mode>4.5){
    float3 v=normalize(_WorldSpaceCameraPos-i.world);
    float rim=pow(1-saturate(abs(dot(v,normalize(i.normal)))),1.83);
    float grain=n(u*13+float2(.1,-_Time.y*4));
    float power=smoothstep(.51,1.23,i.height)*_Tint.a;
    float shine=saturate(.21+rim*.89+.36*grain);
    return half4(lerp(float3(1.5,.23,.021),float3(8.5,3.25,.56),shine),power*shine);
  }
  if(_Mode>3.5){
    float2 q=i.world.xz*16;
    float h=n(q)*.64+n(q*2.36)*.36;
    float embers=smoothstep(.3,.72,h+.062*sin(_Time.y*4+q.x));
    return half4(lerp(float3(.049,.011,.004),float3(3.2,.37,.026),embers*embers),1);
  }
  if(_Mode>2.5){c.a*=pow(saturate(1-dot(p,p)),2);return c;}
  float2 a=u*float2(4.3,3.6)+float2(i.seed,-_Time.y*(_Mode<1.5?3:1.05));
  float w=n(a)*.55+n(a*2.2+3.1)*.28+n(a*4.8)*.17;
  if(_Mode>1.5){c.a*=saturate(1-dot(p,p))*saturate(2*w-.35);return c;}
  float h=saturate(u.y);
  float x=p.x+.44*(w-.5)+.11*sin(9*h+_Time.y*3+i.seed)*h;
  float d=.89-pow(abs(x)*1.72,1.38)-1.31*h+(w-.49)*(1.43+h);
  float f=saturate(d*1.5);
  float glow=.12*saturate(1-dot(p*float2(1,.88),p*float2(1,.88)));
  float3 warm=lerp(float3(1.45,.087,.004),float3(4.62,.94,.036),f);
  warm=lerp(warm,float3(8.8,3.25,.48),smoothstep(.63,1,d));
  return half4(warm*c.rgb,saturate(glow+smoothstep(-.08,.26,d))*smoothstep(0,.09,h)*smoothstep(0,.21,1-h)*c.a);
 }
 ENDHLSL
 }
}
}