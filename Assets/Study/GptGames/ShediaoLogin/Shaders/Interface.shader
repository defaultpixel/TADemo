Shader "Shediao/Interface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite or glyph atlas", 2D) = "white" {}
        [NoScaleOffset] _Studio("Scene beneath artwork",2D)="black"{}
        [NoScaleOffset] _GradeLut("Display grade",2D)="white"{}
        [Toggle] _UseStudio("Account for underlying scene",Float)=0
        _Text("Use alpha only", Float) = 0
        _BlendCorrection("Display blend compensation", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "StudioGrade.hlsl"
            TEXTURE2D(_Studio); SAMPLER(sampler_Studio);
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Text, _BlendCorrection, _UseStudio;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 tint : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                o.color = half4(SRGBToLinear(tint.rgb),tint.a);
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                half4 sample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float3 color = lerp(sample.rgb, 1, _Text) * i.color.rgb;
                float alpha = sample.a * i.color.a;
                // Match the capture's display-space ink coverage on the warm paper ground.
                float ink = Luminance(LinearToSRGB(color));
                float ground = .82;
                if (_UseStudio > 0)
                {
                    // CanvasScaler uses Expand. Remove its letterbox before sampling the live HDR image.
                    float2 uv = i.positionCS.xy / _ScreenParams.xy;
                    #if UNITY_UV_STARTS_AT_TOP
                        uv.y = 1 - uv.y;
                    #endif
                    float aspect = (_ScreenParams.x * 2035) / (_ScreenParams.y * 3840);
                    uv = (uv - .5) * max(1, float2(aspect, rcp(aspect))) + .5;
                    float3 layer = SAMPLE_TEXTURE2D_LOD(_Studio, sampler_Studio, uv, 0).rgb;
                    float3 bloom = SAMPLE_TEXTURE2D_LOD(_Studio, sampler_Studio, uv, 5).rgb;
                    ground = Luminance(StudioDisplay(layer + bloom * .08, uv));
                }
                float delta = ground - ink;
                float corrected = alpha * (2 * ground - alpha * delta) / max(.001, ground + ink);
                return float4(color, saturate(lerp(alpha, corrected, _BlendCorrection)));
            }
            ENDHLSL
        }
    }
}
