Shader "GhostOf/Inventory Ink"
{
    Properties { _MainTex("Premultiplied ink",2D)="black"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _GosakuStudio;
            float _GosakuMode;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V Vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);o.uv=float2(uv.x,1-uv.y);return o;
            }
            float4 Frag(V i):SV_Target
            {
                if (_GosakuStudio<.5 || _GosakuMode>1.5) discard;
                return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
            }
            ENDHLSL
        }
    }
}
