Shader "GhostOf/Armour and Brocade"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base colour and opacity", 2D)="white"{}
        [MainColor] [HDR] _Dye ("Dye", Color)=(1,1,1,1)
        _Bump ("Encoded relief", 2D)="gray"{}
        _Lustre ("Surface finish",2D)="gray"{}
        _Reflectance ("Specular level",2D)="gray"{}
        _Cavity ("Local occlusion",2D)="white"{}
        _Metal ("Metal and silk mask",2D)="black"{}
        _UVMain ("UV matrix",Vector)=(1,0,0,1)
        [Header(Material response)]
        _NormalScale ("Relief",Range(0,2))=1
        _Roughness ("Roughness",Range(.12,.95))=.48
        _MetalStrength ("Metal response",Range(0,1.5))=1
        _Sheen ("Grazing sheen",Range(0,1))=.07
        _Glint ("Specular",Range(0,2.5))=1
        _Softness ("Diffuse wrap",Range(0,1))=0
        _Cut ("Cutout threshold", Range(0,1))=0
        _WeaveStrength ("Thread relief", Range(0,2))=1
        _Pattern ("Thread contrast", Range(0,2))=1
        [HDR] _MotifDye ("Pattern dye on weave A", Color)=(1,1,1,1)
        [Header(Thread A)]
        _RegionA ("Mask A",2D)="black"{}
        _WeaveA ("Weave A",2D)="gray"{}
        _NormalA ("Thread relief A",2D)="gray"{}
        _FinishA ("Thread finish A",2D)="gray"{}
        _UVA ("Tile matrix A",Vector)=(1,0,0,1)
        [Header(Thread B)]
        _RegionB ("Mask B",2D)="black"{}
        _WeaveB ("Weave B",2D)="gray"{}
        _NormalB ("Thread relief B",2D)="gray"{}
        _FinishB ("Thread finish B",2D)="gray"{}
        _UVB ("Tile matrix B",Vector)=(1,0,0,1)
        [Header(Thread C)]
        _RegionC ("Mask C",2D)="black"{}
        _WeaveC ("Weave C",2D)="gray"{}
        _NormalC ("Thread relief C",2D)="gray"{}
        _FinishC ("Thread finish C",2D)="gray"{}
        _UVC ("Tile matrix C",Vector)=(1,0,0,1)
        [Header(Studio)]
        [NoScaleOffset] _Studio ("Directional response by surface",2D)="black"{}
        _Environment ("Studio reflections", Range(0,1.5))=1
        _Response ("Reference exposure and depth",2D)="black"{}
        _Transfer ("Reference influence",Range(0,1))=1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float)=2
        [HideInInspector] _Layers ("Detail count",Float)=0
        [HideInInspector] _Packed ("Packed channels",Float)=0
        [HideInInspector] _Part ("Section",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Armour"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "GosakuStudio.hlsl"
            CBUFFER_START(UnityPerMaterial)
              float4 _Dye,_MotifDye,_UVMain,_UVA,_UVB,_UVC;
              float _NormalScale,_Roughness,_MetalStrength,_Sheen;
              float _Glint,_Softness,_Cut,_WeaveStrength;
              float _Pattern,_Transfer,_Layers,_Packed;
              float _Part,_Environment;
            CBUFFER_END
            TEXTURE2D(_Studio); SAMPLER(sampler_Studio);
            TEXTURE2D(_Bump);TEXTURE2D(_Lustre);TEXTURE2D(_Reflectance);
            TEXTURE2D(_Cavity);TEXTURE2D(_Metal);
            TEXTURE2D(_RegionA);TEXTURE2D(_WeaveA);TEXTURE2D(_NormalA);TEXTURE2D(_FinishA);
            TEXTURE2D(_RegionB);TEXTURE2D(_WeaveB);TEXTURE2D(_NormalB);TEXTURE2D(_FinishB);
            TEXTURE2D(_RegionC);TEXTURE2D(_WeaveC);TEXTURE2D(_NormalC);TEXTURE2D(_FinishC);
            float2 Tile(float2 uv,float4 m) { return float2(dot(uv,m.xy),dot(uv,m.zw)); }
            // Preserve highlights when the neutral-grey weave modulates the dyed base.
            float3 Overlay(float3 base,float3 detail)
            {
                float3 low=2*base*detail;
                float3 high=1-2*(1-base)*(1-detail);
                float3 f=base*2-1;
                float3 mid=lerp(low,base,f*f);
                return lerp(low,lerp(mid,high,step(.5,detail)),step(.5,base));
            }
            struct Yarn {float value;float2 slope;float finish;};
            void BlendYarn(inout Yarn state, float area, float3 fiber, float2 relief, float finish, float4 tile)
            {
                float3 n=UnpackRelief(relief,1);
                float2 s=n.xy/n.z;
                float2 rotation=normalize(float2(tile.w,tile.y)+1e-7);
                float2 d=float2(dot(s,float2(rotation.x,-rotation.y)),dot(s,rotation.yx));
                state.value=lerp(state.value,dot(fiber,1.0/3.0),area);
                state.slope=lerp(state.slope,d,area);
                state.finish=lerp(state.finish,finish,area);
            }
            float3 LayerNormal(float3 main,float2 slope)
            {
                float3 t=normalize(main)+float3(0,0,1);
                float3 u=float3(-slope,1);
                return normalize(t*dot(t,u)-u*t.z);
            }
            // Integrated light response over a hemisphere of world normals. Each row
            // of the atlas holds separate dielectric and conductor lobes for one material.
            float3 ReflectedLight(float3 n, float metallic)
            {
                float2 xy=clamp(n.xy*rsqrt(max(1,1-n.z)),-1,1);
                float2 texel=(xy*.5+.5)*59+2.5;
                float2 p=float2(texel.x/128, (texel.y+(_Part-1)*64)/2048);
                float3 a=SAMPLE_TEXTURE2D_LOD(_Studio,sampler_Studio,p,0).rgb;
                float3 b=SAMPLE_TEXTURE2D_LOD(_Studio,sampler_Studio,p+float2(.5,0),0).rgb;
                return lerp(a,b,metallic) * _Environment;
            }
            float3 StudioLight(float3 albedo, float3 n, float3 v, float3 tangent,
                               float metal, float level, float rough,float cavity,float4 occ)
            {
                float3 l=LightDirection();
                float3 key=LampColour();
                float3 h=SafeNormalize(l+v);
                float nl=saturate((dot(n,l)+.17+_Softness*.32)/(1.17+_Softness*.32));
                float nv=saturate(dot(n,v));
                float nh=saturate(dot(n,h));
                float vh=saturate(dot(h,v));
                float3 base=SRGBToLinear(saturate(albedo));
                float exposure=_GosakuStudio>.5?_GosakuControl.x:1;
                float visible=saturate(.57*occ.x+.43*occ.y);
                float local=lerp(.23,1,cavity)*lerp(.19,1,visible);
                float sky=saturate(n.y*.5+.5);
                float3 ambient=lerp(float3(.25,.215,.2),float3(.61,.66,.73),sky);
                ambient=ambient*local*(.78+.22*occ.z);
                float envelope=lerp(.14,1,occ.w)*lerp(.35,1,cavity);
                float3 irradiance=ambient+key*(1.25*nl*envelope);
                float3 reflection=reflect(-v,n);
                float3 f0=lerp(.018+.105*level*level,base,metal);
                float3 fresnel=f0+(1-f0)*Pow4(1-vh)*(1-vh);
                float a=rough*rough, a2=a*a;
                float d=nh*nh*(a2-1)+1;
                float distribution=a2/max(.0003,PI*d*d);
                float k=(rough+1)*(rough+1)*.125;
                float vis=.25/max(.01,lerp(nv,1,k)*lerp(nl,1,k));
                float3 direct=distribution*vis*fresnel*nl*key*envelope;
                // Two broad studio strips reflected by lacquer, brass rims and woven silk.
                float strip0=pow(saturate(dot(reflection,normalize(float3(-.86,.46,-.20)))),lerp(58,3,rough));
                float strip1=pow(saturate(dot(reflection,normalize(float3(.74,.59,-.45)))),lerp(76,4,rough));
                float3 studio=lerp(float3(.035,.031,.026),float3(.56,.6,.67),saturate(reflection.y*.85+.28));
                studio+=strip0*float3(2.3,2.1,1.8)+strip1*float3(1.55,1.65,1.83);
                float3 env=studio*(f0+(.65-f0)*Pow4(1-nv)*(1-rough))*(1-.73*rough)*local;
                float fiber=pow(saturate(1-abs(dot(tangent,h))),3);
                float grazing=Pow4(1-nv);
                float3 fuzz=(.22+sqrt(base))*_Sheen*(.058*fiber+.31*grazing)*local;
                float3 result=base*(1-.78*metal)*irradiance+(direct+env)*_Glint+fuzz;
                result*=exposure;
                return LinearToSRGB(saturate(result/(1+max(result-.64,0)*.7)));
            }
            float4 Fragment(PixelIn i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float2 uv=Tile(i.uv,_UVMain);
                float4 a=READ(_BaseMap,uv);
                clip(a.a-_Cut);
                float4 relief=READ(_Bump,uv);
                float finish=READ(_Lustre,uv).r;
                float reflectance=READ(_Reflectance,uv).r;
                float cavity=READ(_Cavity,uv).r;
                float metal=READ(_Metal,uv).r;
                if (_Packed>.5) {reflectance=relief.b;finish=relief.a;}
                if (_GosakuStudio>.5 && _GosakuMode>7.5) {
                    if (_Layers<1) return float4(.10,.12,.15,1);
                    return float4(READ(_RegionA,uv).r,READ(_RegionB,uv).r,_Layers>2?READ(_RegionC,uv).r:0,1);
                }
                float region=0;
                Yarn detail;
                detail.value=.5; detail.slope=0; detail.finish=.5;
                if (_Layers>0)
                {
                    float2 ta=Tile(uv,_UVA),tb=Tile(uv,_UVB);
                    region=READ(_RegionA,uv).r;
                    BlendYarn(detail,region,READ(_WeaveA,ta).rgb,READ(_NormalA,ta).rg,READ(_FinishA,ta).r,_UVA);
                    BlendYarn(detail,READ(_RegionB,uv).r,READ(_WeaveB,tb).rgb,READ(_NormalB,tb).rg,READ(_FinishB,tb).r,_UVB);
                    if (_Layers>2) {
                        float2 tc=Tile(uv,_UVC);
                        BlendYarn(detail,READ(_RegionC,uv).r,READ(_WeaveC,tc).rgb,READ(_NormalC,tc).rg,READ(_FinishC,tc).r,_UVC);
                    }
                }
                float3 dye=LinearToSRGB(max(_Dye.rgb,0));
                float motif=region*smoothstep(.105,.315,a.r);
                dye*=lerp(1.0,LinearToSRGB(max(_MotifDye.rgb,0)),motif);
                float3 albedo=Overlay(a.rgb,saturate(.5+(detail.value-.5)*_Pattern).xxx)*dye;
                float3 ts=LayerNormal(UnpackRelief(relief.rg,_NormalScale),detail.slope*_WeaveStrength);
                float3 normal=FrameNormal(i,ts,IS_FRONT_VFACE(front,1.0,-1.0));
                float3 v=SafeNormalize(GetCameraPositionWS()-i.world);
                float rough=clamp(_Roughness+(finish-.5)*.43+(detail.finish-.5)*.16,.13,.93);
                metal=saturate(metal*_MetalStrength);
                float3 lit=StudioLight(albedo,normal,v,normalize(i.tangent.xyz),metal,reflectance,rough,cavity,i.occlusion);
                lit=clamp((lit+.025)*exp2(ReflectedLight(normal,metal))-.025,0,1);
                return FinishSurface(i,lit,albedo,normal,float3(metal,rough,cavity),_Transfer,_Part);
            }
            ENDHLSL
        }
    }
}
