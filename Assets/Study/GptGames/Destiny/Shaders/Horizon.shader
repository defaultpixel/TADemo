Shader "Meridian/Glacial horizon"{
 Properties { [NoScaleOffset]_Cube("Lighting",Cube)="grey"{} }
 SubShader{
  Tags{"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline"}
  Cull Off ZWrite Off
  Pass{
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURECUBE(_Cube);SAMPLER(sampler_Cube);
  struct Out{float4 p:SV_POSITION;float3 d:TEXCOORD0;};
  Out vert(float4 p:POSITION){Out o;o.p=TransformObjectToHClip(p.xyz);o.d=p.xyz;return o;}
  float hash(float2 p){float3 k=frac(p.xyx*.1031);k+=dot(k,k.yzx+33.33);return frac((k.x+k.y)*k.z);}
  float n(float2 p){
   float2 a=floor(p),b=frac(p);b=b*b*(3-2*b);
   return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
  }
  float f(float2 p){return n(p)*.49+n(2.05*p+11)*.26+n(4.08*p)*.15+n(8.24*p)*.07+n(16*p)*.03;}
  half4 frag(Out i):SV_Target{
   float3 d=normalize(i.d);
   float3 hdr=SAMPLE_TEXTURECUBE(_Cube,sampler_Cube,float3(-d.z,d.y,d.x)).xyz;
   float h=saturate(d.y);
   float3 sky=lerp(float3(.55,.8,.97),float3(.025,.133,.265),smoothstep(0,.59,h));
   sky=lerp(sky,float3(.004,.012,.055),smoothstep(.46,.96,h));
   float3 l=normalize(float3(.81,.37,.9));
   float solar=saturate(dot(d,l));
   float2 u=d.xy/max(.001,d.z);
   float3 c=normalize(float3(-.405,.42,1));
   float3 x=normalize(cross(float3(0,1,0),c)),y=cross(c,x);
   float2 p=float2(dot(d,x),dot(d,y))/.295;
   p=mul(float2x2(.931,.365,-.365,.931),p);
   float r=length(p);
   float al=saturate(1-smoothstep(.993,1.003,r))*saturate(dot(d,c)*8);
   float haze=smoothstep(.005,.6,h);
   float3 planet=0;
   if(al>0){
    float3 normal=float3(p,sqrt(saturate(1-r*r)));
    float wave=f(p*float2(4,16))-.5;
    float2 v=float2(p.x*2.9,p.y*39+wave*2.1);
    float fil=f(v)*.46+.34*n(v*float2(1,2.9))+.2*n(v*6);
    float3 cloud=lerp(float3(.27,.122,.11),float3(1.28,.99,.76),smoothstep(.13,.92,fil));
    float lit=saturate(dot(normal,normalize(float3(.85,.12,.26)))+.054);
    planet=cloud*lit+float3(.024,.066,.14)+pow(1-normal.z,3)*float3(.28,.49,.61);
    sky=lerp(sky,planet,al*(.2+.75*haze));
   }
   float rad=length(float2(p.x,p.y*6.4));
   if(rad>1.3&&rad<2.35&&dot(d,c)>0){
     float bands=(smoothstep(1.3,1.55,rad)*(1-smoothstep(1.91,2.11,rad))+.21*smoothstep(2.11,2.17,rad)*(1-smoothstep(2.22,2.34,rad)));
     float a=(.33+.32*n(float2(rad*91,1))+.26*sin(rad*125))*.72;
     sky=lerp(sky,float3(1.52,1.12,.79),bands*a*(p.y>0?1-al:1)*haze);
   }
   float m=distance(d,normalize(float3(.25,.32,1)));
   sky+=float3(.55,.79,1)*(.61*(1-smoothstep(.038,.04,m))+.12*exp(-m*19));
   float cloud=dot(hdr,float3(.24,.55,.21));
   sky+=min(hdr,1.3)*lerp(.19,.044,haze);
   sky+=.09*smoothstep(.4,1.62,cloud)*haze;
   sky+=float3(1,.61,.33)*(pow(solar,7)*.46+pow(solar,84)*1.2+pow(solar,1050)*2+smoothstep(.99968,.99975,solar)*14);
   return half4(lerp(float3(.58,.75,.88),sky,smoothstep(-.05,.105,d.y)),1);
  }
  ENDHLSL
  }
 }
}