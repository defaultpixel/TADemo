Shader "Study/Animation/Promontory"
{
    Properties
    {
        [Enum(Stone,0,Equipment,1,Inlay,2,Cloth,3,Embers,4)] _Surface("Surface",Float)=0
        _Light("Luminance",Float)=1
        [HideInInspector] _Edge("Parapet centre, width, clip", Vector)=(0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half _Surface;
        half _Light;
        float4 _Edge;
        CBUFFER_END
        void CutAtWall(float3 p) {
            if (_Edge.w > .5) {
                float2 q=p.xz-_Edge.xy;
                q.x*= _Edge.z;
                clip(2.67-.043*q.x*q.x-q.y);
            }
        }
        float3 AtlasVertex(float3 p,float2 uv){
            if(_Surface>2.5 && _Surface<3.5) {
                float wave=sin(_Time.y*2.75+uv.y*6.1+p.x*3.0);
                p.z+=(wave*.066+sin(p.x*11.3+uv.y*3.5+_Time.y*1.7)*.022)*uv.y;
                p.x+=.065*uv.y*uv.y*sin(_Time.y*1.9+p.x*7.6+uv.y*4.5);
            }
            return TransformObjectToWorld(p);
        }
        ENDHLSL
        Pass
        {
            Name "StoneAndAlloy"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Att {float3 p:POSITION; float3 n:NORMAL; float4 c:COLOR;float2 uv:TEXCOORD0;};
            struct Var {float4 pos:SV_POSITION;float3 p:TEXCOORD0;half3 n:TEXCOORD1;half4 c:COLOR;float2 uv:TEXCOORD2;};
            Var Vert(Att i){
                Var o;
                o.p=AtlasVertex(i.p,i.uv);
                o.pos=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(i.n);
                o.c=i.c;o.uv=i.uv;
                return o;
            }
            float hash21(float2 p){
                float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p){
                float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash21(a),hash21(a+float2(1,0)),f.x),
                            lerp(hash21(a+float2(0,1)),hash21(a+1),f.x),f.y);
            }
            half4 Frag(Var i):SV_Target{
                CutAtWall(i.p);
                half3 n=normalize(i.n),v=GetWorldSpaceNormalizeViewDir(i.p);
                n=faceforward(n,-v,n);
                half3 albedo=i.c.rgb;
                if (_Surface>3.5) return half4(albedo*_Light,1);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.p));
                half3 l=sun.direction;
                half shade=sun.shadowAttenuation;
                half3 diff=lerp(half3(.31,.32,.4),half3(.57,.67,.84),n.y*.5+.5);
                diff+=sun.color*saturate(dot(n,l))*(.12+.88*shade);
                half3 c=albedo*diff;
                if(_Surface<.5) {
                    float2 uv=i.p.xz+i.p.y*float2(.19,.84);
                    float n1=noise(uv*3.1+13.4);
                    float grain=noise(uv*74);
                    float stria=noise(uv*float2(13,33)+n1*.98);
                    c*=.78+.24*n1+.16*grain+.1*stria;
                    c+=half3(.22,.14,.08)*pow(saturate(dot(normalize(float3(-.37,.08,.95)),reflect(-v,n))),14)*(.12+.34*n1)*shade;
                }
                else if(_Surface<1.5){
                    half fresnel=1.0h-saturate(dot(n,v));
                    half spec=pow(saturate(dot(n,SafeNormalize(l+v))),20.0h);
                    c+=fresnel*fresnel*half3(.15,.2,.29)+sun.color*spec*.28;
                }
                else if(_Surface<2.5) {
                    c=albedo*(.8h+.36h*shade)+.085h*half3(1,.65,.28);
                }
                else{
                    c=albedo*(.91h+.20h*sin(i.uv.x*14+i.uv.y*1.35)+.07h*sin(i.uv.x*41-i.uv.y))*(.84+shade*.33);
                }
                return half4(c*_Light,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shadows"
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 V(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0):SV_POSITION {
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(AtlasVertex(p,uv),TransformObjectToWorldNormal(n),_LightDirection)));
            }
            half4 F():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            float4 V(float3 p:POSITION,float2 uv:TEXCOORD0, out float3 ws:TEXCOORD0):SV_POSITION {
                ws=AtlasVertex(p,uv);
                return TransformWorldToHClip(ws);
            }
            half F(float4 p:SV_POSITION,float3 ws:TEXCOORD0):SV_TARGET {
                CutAtWall(ws);
                return p.z;
            }
            ENDHLSL
        }
    }
}
