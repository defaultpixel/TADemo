Shader "Shoal/CoastalForest"
{
    Properties
    {
        _Clip("Opacity Clip", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        LOD 200
        Cull Off

        Pass
        {
            Name "CoastalForestForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShoalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Clip;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                float4 color      : COLOR;
            };

            float ForestMask(float2 v, float4 c)
            {
                float x = abs(v.x - 0.5) * 2.0;
                float y = v.y;
                float u = ShoalValueNoise(v * float2(28.0, 73.0));
                float k = ShoalValueNoise(v * float2(74.0, 163.0));
                float t = y + 0.034 * x + 0.012 * u;
                float r = pow(saturate(1.0 - y), 0.79) * (0.42 + 0.52 * ShoalValueNoise(float2(floor(t * 39.0), c.x * 16.0))) + 0.047;
                float f = 0.73 - abs(frac(t * 39.0) - 0.42) * 1.66;
                float tree = (r - x) * 2.25 + f * 0.73 + u * 1.03 + k * 0.77 - 1.17;
                if (c.a > 0.5)
                {
                    float d = length(v - 0.5) * 2.0;
                    return (1.0 - d) * 1.21 + u * 0.91 + k * 0.7 + ShoalValueNoise(v * 9.0) - 1.34;
                }
                return max((0.02 * (1.38 - y) - x) * 80.0 + 0.37, tree * smoothstep(0.08, 0.29, y));
            }

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.color = i.color;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                clip(ForestMask(i.uv, i.color) - _Clip);

                float3 p = UnityToUEMeters(i.positionWS);
                float2 st = float2(p.x + p.y, p.z);
                float f = 0.47 + ShoalFbm(st * 1.44) * 0.58 + 0.7 * ShoalValueNoise(st * 16.0);
                float3 rgb = pow(max(0.0, i.color.rgb), 2.2) * f * f * (0.122 + 0.246 * i.uv.y * i.uv.y);
                rgb += float3(0.0071, 0.0091, 0.0121);
                float lamp = pow(saturate(1.0 - distance(p, float3(33.2, -34.6, 10.1)) / 1.95), 2.0);
                rgb += float3(0.318, 0.041, 0.004) * lamp * (0.18 + ShoalValueNoise(st * 19.0)) * f * f;
                rgb = MixFog(rgb, i.fogFactor);
                return float4(rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShoalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Clip;
            CBUFFER_END

            struct Attr { float4 posOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Vary { float4 posCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            float ForestMask(float2 v, float4 c)
            {
                float x = abs(v.x - 0.5) * 2.0;
                float y = v.y;
                float u = ShoalValueNoise(v * float2(28.0, 73.0));
                float k = ShoalValueNoise(v * float2(74.0, 163.0));
                float t = y + 0.034 * x + 0.012 * u;
                float r = pow(saturate(1.0 - y), 0.79) * (0.42 + 0.52 * ShoalValueNoise(float2(floor(t * 39.0), c.x * 16.0))) + 0.047;
                float f = 0.73 - abs(frac(t * 39.0) - 0.42) * 1.66;
                float tree = (r - x) * 2.25 + f * 0.73 + u * 1.03 + k * 0.77 - 1.17;
                if (c.a > 0.5)
                {
                    float d = length(v - 0.5) * 2.0;
                    return (1.0 - d) * 1.21 + u * 0.91 + k * 0.7 + ShoalValueNoise(v * 9.0) - 1.34;
                }
                return max((0.02 * (1.38 - y) - x) * 80.0 + 0.37, tree * smoothstep(0.08, 0.29, y));
            }

            Vary Vert(Attr i)
            {
                Vary o;
                o.posCS = TransformObjectToHClip(i.posOS.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }
            half4 Frag(Vary i) : SV_Target
            {
                clip(ForestMask(i.uv, i.color) - _Clip);
                return 0;
            }
            ENDHLSL
        }
    }
}
