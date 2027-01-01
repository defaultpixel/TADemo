Shader "Study/Characters/Sunlit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Color", 2D) = "white" {}
        [Normal] _DetailNormal("Normal", 2D) = "bump" {}
        _Mask("Occlusion Roughness Metal", 2D) = "white" {}
        _Tint("Tint", Color) = (1,1,1,1)
        _Dye("Fabric dye", Color) = (1,1,1,1)
        _Power("Exposure", Range(0.1,6)) = 1
        _Bump("Weave", Range(0,1)) = .65
        [Enum(Skin,0,Hair,1,Leather,2,Dyed,3,Eye,4)] _Finish("Surface",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Tint, _Dye;
        half _Power, _Finish, _Bump;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Wardrobe"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            struct Attributes { float3 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; float3 ws:TEXCOORD0; half3 n:TEXCOORD1; half4 t:TEXCOORD2; float2 uv:TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.ws=TransformObjectToWorld(v.positionOS);
                o.pos=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(v.normalOS);
                o.t=half4(TransformObjectToWorldDir(v.tangentOS.xyz),v.tangentOS.w*GetOddNegativeScale());
                o.uv=v.uv;
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 V=GetWorldSpaceNormalizeViewDir(i.ws);
                half3 normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,i.uv),_Bump);
                half3 n=normalize(i.n);
                half3 T=normalize(i.t.xyz);
                half3 N=normalize(n*normalTS.z+T*normalTS.x+cross(n,T)*i.t.w*normalTS.y);
                N*=IS_FRONT_VFACE(front,1.0h,-1.0h);
                half3 mask=SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv).rgb;
                half3 albedo=base*_Tint.rgb;
                half occlusion=1, metal=0, roughness=.73h;
                if(_Finish>1.5 && _Finish<3.5)
                {
                    occlusion=lerp(.54h,1.0h,mask.r);
                    metal=mask.b;
                    roughness=clamp(mask.g,.26h,.84h);
                    if(_Finish>2.5)
                    {
                        half hue=smoothstep(0.002h,.024h,base.g-max(base.r*1.12h,base.b*1.06h))*(1-saturate(mask.b*2));
                        albedo=lerp(albedo,_Dye.rgb*max(.008h,base.g)*2.5h,hue);
                        albedo=lerp(albedo,half3(.66,.40,.14)*(base.g+.10h),saturate(mask.b*1.5h));
                    }
                }
                else if(_Finish<.5)
                    roughness=.65h;
                else if(_Finish>3.5) roughness=.3h;
                else roughness=.5h;
                albedo*=_Power;
                Light key=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 L=key.direction;
                half exposure=saturate(key.shadowAttenuation+.08h);
                half ndl=dot(N,L);
                half fill=dot(N,normalize(half3(.6,.4,-.25)));
                half3 env=lerp(half3(.25,.21,.23),half3(.58,.66,.91),saturate(N.y*.55h+.45h));
                half3 diff=env+key.color*lerp(.10h,1.0h,exposure)*saturate((ndl+.22h)/1.22h)+half3(.29,.4,.57)*saturate(fill);
                half3 h=SafeNormalize(V+L);
                half gloss=pow(saturate(dot(N,h)),exp2(10.4h-8.0h*roughness));
                half3 specColor=lerp(half3(.04,.04,.04),albedo,.75h*metal);
                half3 spec=specColor*(gloss*(1-roughness)*4.2h)*key.color*exposure;
                half f=1-saturate(dot(V,N));
                half sunny=saturate(dot(N,half3(-.68,.52,.51)));
                half rim=f*f*(.22h+.78h*f);
                half3 edge=lerp(half3(.13,.25,.43),half3(1.68,.90,.39),sunny*sunny);
                half3 c=(albedo*diff+spec)*occlusion+rim*edge;
                return half4(c,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 VertShadow(float3 positionOS:POSITION,float3 normalOS:NORMAL):SV_POSITION
            {
                float3 pos=TransformObjectToWorld(positionOS);
                float3 n=TransformObjectToWorldNormal(normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(pos,n,_LightDirection)));
            }
            half4 FragShadow():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            ZWrite On
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            float4 V(float3 p:POSITION):SV_POSITION{return TransformObjectToHClip(p);}
            half F(float4 p:SV_POSITION):SV_TARGET{return p.z;}
            ENDHLSL
        }
    }
}

