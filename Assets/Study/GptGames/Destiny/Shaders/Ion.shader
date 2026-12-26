Shader "Meridian/Ion"{
 Properties{[HDR]_Tint("Tint",Color)=(1,1,1,1) _Style("Style",Float)=0}
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "RenderType"="Transparent"}
 ZWrite Off Cull Off Blend SrcAlpha One
 Pass{
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;
 float _Style;
 CBUFFER_END
 struct In{float4 p:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float3 normal:NORMAL;};
 struct Out{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float3 normal:TEXCOORD1;float3 at:TEXCOORD2;};
 Out vert(In i){Out o;o.p=TransformObjectToHClip(i.p.xyz);o.uv=i.uv;o.color=i.color*_Tint;o.normal=TransformObjectToWorldNormal(i.normal);o.at=TransformObjectToWorld(i.p.xyz);return o;}
 half4 frag(Out i):SV_Target{
  float2 p=i.uv*2-1;
  float4 c=i.color;
  if(_Style<.5){
   float x=1-abs(p.y);c.a*=x*x;c.rgb+=pow(saturate(x),14)*1.55;
  }else if(_Style<1.5){
   float f=saturate(1-dot(p,p));c.a*=f*f*f;c.rgb*=.3+f*f;
  }else{
   float edge=pow(1-saturate(abs(dot(normalize(i.normal),normalize(_WorldSpaceCameraPos-i.at)))),2);
   float ripple=.5+.5*sin((i.at.y-_Time.y*2)*51);
   c.a*=edge+.035+edge*ripple*.15;
  }
  return c;
 }
 ENDHLSL
 }
 }
}