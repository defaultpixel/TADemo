Shader "GhostOf/Maple Carpet"
{
    Properties
    {
        [MainTexture] _BaseMap ("Maple colour and cutout",2D)="white"{}
        _Bump ("Normal, specular, roughness",2D)="gray"{}
        _Surface ("Translucency",2D)="gray"{}
        _Ground ("Contact and depth of field",2D)="gray"{}
        _Detail ("Leaf detail",2D)="gray"{}
        _Cut ("Cutout",Range(0,1))=.42
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+8" }
        Pass
        {
            Cull [_Cull] ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Frag
            #include "GosakuStudio.hlsl"
            TEXTURE2D(_Bump); TEXTURE2D(_Surface);
            TEXTURE2D(_Ground); SAMPLER(sampler_Ground); TEXTURE2D(_Detail);
            CBUFFER_START(UnityPerMaterial)
              float _Cut;
            CBUFFER_END
            float4 Frag(PixelIn i, FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
            {
                if (_GosakuMode>=1.5) discard;
                float4 a=READ(_BaseMap,i.uv);
                clip(a.w-_Cut);
                float4 data=READ(_Bump,i.uv);
                float3 n=FrameNormal(i,UnpackRelief(data.xy,1),IS_FRONT_VFACE(front,1,-1));
                float3 view=SafeNormalize(GetCameraPositionWS()-i.world);
                float ndl=saturate(dot(n,LightDirection()));
                float3 vivid=SRGBToLinear(a.rgb)*(.33+ndl*1.1);
                vivid+=READ(_Surface,i.uv).rgb * .015*saturate(-dot(n,LightDirection()));
                vivid+=pow(saturate(dot(n,SafeNormalize(view+LightDirection()))),24)*.25*data.b;
                float3 natural=LinearToSRGB(saturate(vivid));
                if (_GosakuStudio<.5 || _GosakuRawMaples>.5) return float4(Display(natural),1);
                // Match the captured bokeh. Use the actual cutout and depth at boot level.
                float2 uv=OriginalPixel(i.capture)/float2(3840,2160);
                float3 base=SAMPLE_TEXTURE2D(_Ground,sampler_Ground,uv).rgb;
                float t=(uv.y*2160-1468)/692;
                float3 high=SAMPLE_TEXTURE2D(_Detail,sampler_Ground,float2(uv.x,t)).rgb;
                return float4(lerp(base,high,saturate(t*70)),1);
            }
            ENDHLSL
        }
    }
}
