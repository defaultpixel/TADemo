Shader "GhostOf/Helmet Plume"
{
    Properties
    {
        [MainTexture] _BaseMap ("Hair colour",2D)="white"{}
        _Coverage ("Strand coverage",2D)="white"{}
        _Flow ("Strand lines",2D)="gray"{}
        _Cut ("Coverage threshold",Range(0,1))=.38
        _Pearl ("Pearl white",Range(0,1))=0
        [MainColor] _Dye ("Tint",Color)=(1,1,1,1)
        _Glint ("Anisotropic glint",Range(0,2))=1
        _Response ("Reference exposure and depth",2D)="black"{}
        _Transfer ("Reference influence",Range(0,1))=1
        [HideInInspector] _Part ("Section",Float)=0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass
        {
            Name "Horsehair"
            Cull [_Cull] ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "GosakuStudio.hlsl"
            TEXTURE2D(_Coverage); TEXTURE2D(_Flow);
            CBUFFER_START(UnityPerMaterial)
               float4 _Dye;
               float _Cut,_Pearl,_Glint,_Transfer,_Part;
            CBUFFER_END
            float4 Fragment(PixelIn i, FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC) : SV_Target
            {
                float2 uv=i.uv;
                float coverage=READ(_Coverage,uv).r;
                float flow=READ(_Flow,uv).r;
                float4 a=READ(_BaseMap,uv);
                clip(coverage-_Cut);
                float3 albedo=a.rgb*LinearToSRGB(max(0,_Dye.rgb));
                float3 n=normalize(i.normal)*IS_FRONT_VFACE(front,1,-1);
                float3 dir=normalize(cross(n,i.tangent.xyz)+n*(flow-.5)*.27);
                float3 v=SafeNormalize(GetCameraPositionWS()-i.world);
                float3 h=SafeNormalize(v+LightDirection());
                float d=dot(h,dir);
                float spec=pow(saturate(1-d*d),18)*.20+pow(saturate(1-d*d),90)*.13;
                float diffuse=.19+.45*abs(dot(n,LightDirection()))+.22*i.occlusion.y;
                float bright=lerp(diffuse,.8+.1*saturate(dot(n,LightDirection())),_Pearl);
                float3 lit=SRGBToLinear(saturate(albedo))*bright+spec*lerp(.11,.34,_Pearl)*_Glint;
                lit*=lerp(.91,1.05,flow)*lerp(.84,1,coverage)*LampColour()*(_GosakuStudio>.5?_GosakuControl.x:1);
                return FinishSurface(i,LinearToSRGB(saturate(lit)),albedo,n,float3(coverage,flow,i.occlusion.x),_Transfer,_Part);
            }
            ENDHLSL
        }
    }
}
