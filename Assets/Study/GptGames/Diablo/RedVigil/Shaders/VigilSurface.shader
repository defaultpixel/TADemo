Shader "Red Vigil/Armour and Cloth"
{
    Properties
    {
        [MainColor] _Pigment ("Base colour", Color) = (0.45,0.42,0.4,1)
        [NoScaleOffset] _Structure ("Surface   RG normal   B albedo   A roughness", 2D) = "gray" {}
        [NoScaleOffset] _Wear ("Wear   R large   G small   B tarnish   A scratches", 2D) = "gray" {}
        _Metallic ("Metallic",Range(0,1)) = 0.8
        _Roughness ("Perceptual roughness",Range(.12,1)) = .44
        _Relief ("Relief",Range(0,2)) = 1
        _Weave ("Fibre sheen",Range(0,1)) = 0
        _Pitch ("Surface repeat",Range(.15,4)) = 1
        _Weathering ("Age",Range(0,2)) = 1
        _Contact ("Baked occlusion",Range(0,1)) = 1
        [ToggleUI] _Links ("Mail",Float) = 0
        [Header(Heraldry)]
        [NoScaleOffset] _Stitch ("Applique   RG normal   B yarn   A coverage",2D)="black"{}
        _Embroidery ("Embroidery amount",Range(0,1)) = 0
        _Thread ("Thread colour",Color)=(.8,.65,.42,1)
        _Gilding ("Metal thread",Range(0,1))=.12
        [Header(Studio)]
        _StudioPower ("Window reflections",Range(0,2))=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Pigment, _Thread;
            float _Metallic, _Roughness, _Relief, _Weave;
            float _Pitch, _Weathering, _Contact, _Links;
            float _Embroidery, _Gilding, _StudioPower;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Atelier"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Structure); SAMPLER(sampler_Structure);
            TEXTURE2D(_Stitch); SAMPLER(sampler_Stitch);
            TEXTURE2D(_Wear); SAMPLER(sampler_Wear);
            struct Attributes
            {
                float4 pos : POSITION;
                float3 n : NORMAL;
                float4 t : TANGENT;
                float2 uv : TEXCOORD0;
                float2 crest : TEXCOORD1;
                float4 visibility : COLOR;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 n : TEXCOORD1;
                float4 t : TEXCOORD2;
                float4 uv : TEXCOORD3;
                float3 localPos : TEXCOORD4;
                float2 visibility : TEXCOORD5;
            };
            Varyings Vertex(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.positionWS);
                o.n = TransformObjectToWorldNormal(v.n);
                o.t = float4(TransformObjectToWorldDir(v.t.xyz),v.t.w*GetOddNegativeScale());
                o.uv = float4(v.uv*_Pitch,v.crest);
                o.localPos = v.pos.xyz;
                o.visibility = v.visibility.rg;
                return o;
            }
            #include "VigilSurface.hlsl"
            half4 Fragment(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 N = normalize(i.n);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 T = SafeNormalize(i.t.xyz-N*dot(i.t.xyz,N));
                float3 B = cross(N,T)*i.t.w;
                float signN = IS_FRONT_VFACE(facing,1.0,-1.0);
                Surface s = ReadSurface(i,N*signN,T,B);
                float4 sc = TransformWorldToShadowCoord(i.positionWS,false);
                Light key = GetMainLight(sc);
                float3 colour = Atelier(s,V,key,i.positionWS);
                return half4(colour,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 ShadowVert(float4 p:POSITION, float3 n:NORMAL):SV_POSITION
            {
                float3 w=TransformObjectToWorld(p.xyz);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir=normalize(_LightPosition-w);
                #else
                    float3 lightDir=_LightDirection;
                #endif
                float3 N=TransformObjectToWorldNormal(n);
                N*=dot(N,lightDir)<0?-1:1;
                float4 q=TransformWorldToHClip(ApplyShadowBias(w,N,lightDir));
                return ApplyShadowClamping(q);
            }
            half4 ShadowFrag():SV_Target{return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            float4 DepthVert(float4 p:POSITION):SV_POSITION{return TransformObjectToHClip(p.xyz);}
            half4 DepthFrag():SV_Target{return 0;}
            ENDHLSL
        }
    }
}
