#ifndef RED_VIGIL_SURFACE_INCLUDED
#define RED_VIGIL_SURFACE_INCLUDED

// UV0 按实物尺寸重复，负责锻痕、皮纹、锁环和布纹。
// UV1 独立展开到衣片，负责狮纹、胸前符号、兜帽织带和披风枝纹。
struct Surface
{
    float3 albedo;
    float3 n;
    float metal;
    float rough;
    float ao;
    float fuzz;
};

Surface ReadSurface(Varyings i, float3 N, float3 T, float3 B)
{
    float4 grain = SAMPLE_TEXTURE2D(_Structure,sampler_Structure,i.uv.xy);
    float4 crest = SAMPLE_TEXTURE2D(_Stitch,sampler_Stitch,i.uv.zw);
    float coverage = crest.a*_Embroidery*step(0.0,dot(N,i.n));

    // 在零件局部坐标取低频斑驳。转动整个人物时，锈斑不会游离到相邻甲片上。
    float3 p=i.localPos;
    float2 wearUV = p.xy*1.68 + p.z*float2(.727,-1.116);
    float4 wear = SAMPLE_TEXTURE2D(_Wear,sampler_Wear,wearUV);
    float pit = smoothstep(.58,.96,wear.b)*_Weathering;
    float buff = smoothstep(.68,.98,wear.a)*_Weathering;
    float broad = (wear.r-.5)*_Weathering;
    float2 visibility=lerp(1.0.xx,saturate(i.visibility),_Contact);
    float edge = smoothstep(.8,1.0,visibility.x) * smoothstep(.54,.87,grain.b);

    // R 是长程可见度，G 只记录约 8 mm 内的缝隙。二者在整套盔甲装配完后烘焙。
    float contact = (.087+.913*pow(max(visibility.r,0.0001),1.38))*(.43+.57*visibility.g);
    float response = max(.08,1.0+(grain.b-.5)*1.46);
    response = lerp(response,max(.025,grain.b*grain.b*3.87),_Links);
    response *= 1.0+.427*broad + _Metallic*(.55*buff-.26*pit+.42*edge);
    float3 dye=_Pigment.rgb*response;
    dye*=lerp(float3(1.0,1.0,1.0),float3(1.05,.845,.666),saturate(pit)*_Metallic);
    float3 thread=_Thread.rgb * (.052+1.72*crest.b) * (.56+.91*grain.b);

    Surface o;
    o.albedo=lerp(dye,thread,coverage);
    o.metal=lerp(_Metallic*(1.0-.22*saturate(pit)),_Gilding,coverage);
    o.rough=clamp(lerp(_Roughness-.062*_Metallic,.64-.16*_Gilding,coverage)
        + (grain.a-.5)*.47+.09*pit-.058*buff-.04*edge+.12*broad,.19,.955);
    o.ao=contact;
    o.fuzz=_Weave*(1.0-coverage*.53);

    // 两组斜率分别来自经纬结构和绣线。镜像衣片仍使用各自的切线方向。
    float2 slope=(grain.rg*2-1)*_Relief;
    slope*=lerp(.85-.21*_Metallic,1.66,_Links);
    slope=slope*(1-.28*coverage)+(crest.rg*2-1)*coverage*1.24;
    float3 n=normalize(N+T*slope.x+B*slope.y);
    float variance=dot(ddx(n),ddx(n))+dot(ddy(n),ddy(n));
    o.rough=sqrt(min(.94,o.rough*o.rough+min(.067,variance*.050)));
    o.n=n;
    return o;
}

// 直接光采用 GGX 法线分布和 Smith 可见度。光源夹角为零时加下限防止数值闪烁。
float FresnelWeight(float cosineComplement)
{
    float square = cosineComplement*cosineComplement;
    return square*square*cosineComplement;
}
float3 Highlight(float3 N,float3 V,float3 L,float3 f0,float rough)
{
    float3 H=SafeNormalize(L+V);
    float nl=saturate(dot(N,L));
    float nv=max(.035,saturate(dot(N,V)));
    float nh=saturate(dot(N,H));
    float vh=saturate(dot(V,H));
    float a=rough*rough;
    float a2=a*a;
    float denom=nh*nh*(a2-1.0)+1.0;
    float D=a2/(PI*max(denom*denom,.00001));
    float Vis=.5/max(.001,nl*lerp(nv,1.0,a)+nv*lerp(nl,1.0,a));
    float3 F=f0+(1-f0)*FresnelWeight(1-vh);
    return D*Vis*F*nl;
}

// 三块虚拟灯箱提供稳定的金属倒影。用反射方向计算，所以镜头和盔甲转动都会改变亮带。
float BoxLobe(float3 R,float3 axis,float2 size,float rough)
{
    float3 X=normalize(cross(float3(0,1,0),axis));
    float3 Y=cross(axis,X);
    float2 p=abs(float2(dot(R,X),dot(R,Y)));
    float2 d=max(0,p-size);
    float spread=.024+rough*rough*.59;
    float falloff=exp2(-dot(d,d)/(spread*spread));
    return falloff*smoothstep(.18,.74,dot(R,axis))/(1+2.9*rough*rough);
}
float3 WindowLight(float3 R,float rough)
{
    float3 reflection=float3(.038,.032,.028)+float3(.145,.152,.16)*smoothstep(-.1,.76,R.y);
    reflection+=float3(7.12,5.64,3.83)*BoxLobe(R,normalize(float3(.96,.36,.18)),float2(.092,.29),rough);
    reflection+=float3(1.45,2.32,2.72)*BoxLobe(R,normalize(float3(-.82,.24,.75)),float2(.064,.42),rough);
    reflection+=float3(1.47,1.42,1.3)*BoxLobe(R,normalize(float3(-.11,.76,-.55)),float2(.42,.044),rough);
    return reflection;
}
float3 Atelier(Surface s,float3 V,Light key,float3 positionWS)
{
    float h=positionWS.y;
    float3 N=s.n;
    float nv=saturate(dot(N,V));
    float3 L=key.direction;
    float ndl=saturate(dot(N,L));
    float sh=lerp(.087,1,key.shadowAttenuation);
    float3 keyLight=key.color*sh;
    float3 fillL=normalize(float3(-.94,.16,-.29));
    float3 rimL=normalize(float3(.93,.32,.64));
    float3 fillLight=float3(.152,.295,.38)*_StudioPower;
    float3 rimLight=float3(1.93,1.22,.51)*_StudioPower;
    float3 f0=lerp(.036.xxx,s.albedo,s.metal);
    float3 ambient=lerp(float3(.11,.088,.067),float3(.375,.386,.391),saturate(N.y*.49+.5));
    float3 indirect=ambient+fillLight*saturate(dot(N,fillL))+rimLight*saturate(dot(N,rimL));
    float3 color=s.albedo*(1.0-.922*s.metal)*(indirect+keyLight*ndl)*s.ao;
    color+=s.albedo*float3(.176,.17,.164)*s.ao*saturate(dot(N,V));

    float3 spec=Highlight(N,V,L,f0,s.rough)*keyLight*1.25;
    spec+=Highlight(N,V,fillL,f0,s.rough)*fillLight;
    spec+=Highlight(N,V,rimL,f0,s.rough)*rimLight;
    float3 reflection=WindowLight(reflect(-V,N),s.rough);
    // 近处的金色轮廓灯在肩甲、头盔和胫甲上画出狭窄且不连续的光路。
    float3 toLamp=float3(.62,1.684,-.107)-positionWS;
    float3 warmSpot=normalize(toLamp);
    float3 toRim=float3(-.84,1.61,.16)-positionWS;
    float hot=1.0/(1+dot(toLamp,toLamp)*3.25);
    float edge=1.0/(1+dot(toRim,toRim)*3.5);
    spec+=_StudioPower*float3(5.8,3.78,1.59)*Highlight(N,V,warmSpot,f0,max(.245,s.rough*.922))*hot;
    spec+=_StudioPower*float3(1.41,2.12,2.83)*Highlight(N,V,normalize(toRim),f0,max(.245,s.rough*.922))*edge;
    float3 fresnel=f0+(max((1-s.rough).xxx,f0)-f0)*FresnelWeight(1-nv);
    spec+=_StudioPower*reflection*fresnel*lerp(.21,1.0,s.metal)*(.37+.63*sh);
    float3 softYarn=sqrt(s.albedo)*s.fuzz*.56*pow(max(.0001,1-nv),2.5)*(indirect+keyLight*ndl);
    color+=(spec+softYarn)*s.ao*lerp(.72,1,s.ao);

    // 展台底部的光线衰减模拟挡光板。亮部保留颜色，避免银甲直接被截成纯白。
    color*=.199+.801*smoothstep(-.05,.681,h);
    color*=lerp(.91,1.12,s.metal);
    color=max(0,color);
    float3 bright=max(0,color-.52);
    return min(color,.52)+.48*bright/(.48+bright);
}
#endif
