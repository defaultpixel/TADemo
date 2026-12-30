Shader "Shediao/Studio Grade"
{
    Properties
    {
        [PerRendererData] _MainTex("Live HDR scene",2D)="black"{}
        [NoScaleOffset] _GradeLut("Studio grade",2D)="white"{}
        [Toggle] _UnlitData("Unlit fabric inspection",Float)=0
        _Exposure("Exposure (EV)",Range(-3,3))=0
        _Bloom("Soft glow",Range(0,2))=1
        _Sharpness("Detail",Range(0,1))=0.14
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StudioGrade.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Exposure, _Bloom, _Sharpness, _UnlitData;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }
            float3 SampleScene(float2 uv, float lod)
            {
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, lod).rgb;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float4 surface = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                // The fabric inspector composites over a neutral camera clear colour.
                if (_UnlitData > .5) return float4(surface.rgb, 1);
                float3 scene = surface.rgb;
                float3 fine = SampleScene(uv,1.2);
                // Trilinear pairs approximate the captured multi-scale glow pyramid.
                float3 soft = 0.0453 * SampleScene(uv, 2.78) + 0.0411 * SampleScene(uv, 4.48)
                            + 0.0170 * SampleScene(uv, 6.18) + 0.0208 * SampleScene(uv, 9.0);
                float3 detail = clamp(scene - fine, -0.45 * scene, 0.45 * scene);
                float3 color = scene + detail * _Sharpness + _Bloom * 0.675 * soft;
                float3 display = StudioDisplay(color * exp2(_Exposure), uv);
                return float4(SRGBToLinear(display), 1);
            }
            ENDHLSL
        }
    }
}
