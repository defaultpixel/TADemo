Shader "Shoal/Seabed"
{
    Properties
    {
        _Caustics("Caustics Strength", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 250
        Cull Off

        Pass
        {
            Name "SeabedForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShoalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Caustics;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                float4 color      : COLOR;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 posUE = UnityToUEMeters(posWS);
                float bend = saturate((i.color.a - 0.69) * 3.25);
                float t = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                float3 swayUE = float3(
                    sin(2.2 * t + posUE.y * 1.4 + posUE.x) * 0.05,
                    cos(1.84 * t + posUE.x * 0.69) * 0.032,
                    0.0) * (bend * bend);
                posWS += UEToUnityMeters(swayUE);

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.color = i.color;
                return o;
            }

            // bed.ush 原样移植
            float4 Frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float3 p = UnityToUEMeters(i.positionWS);
                float2 q = p.xy + float2(0.26, -0.12) * p.z;
                float t = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                float grain = ShoalValueNoise(q * 46.0);
                float mottling = ShoalFbm(q * 0.81);
                float streaks = ShoalFbm(q * float2(4.9, 2.45) + mottling);
                float ripple = sin(dot(q, float2(9.0, 16.0)) + 4.6 * mottling + 0.57 * streaks);
                float3 bottom = pow(max(i.color.rgb, 0.0), 2.2);
                float3 nWS = normalize(i.normalWS);
                if (!isFrontFace) nWS = -nWS;
                float3 N = normalize(UnityDirToUE(nWS));
                float lit = 0.38 + 0.62 * saturate(dot(N, normalize(float3(0.33, 0.43, 0.87))));
                float kind = i.color.a;
                if (kind < 0.2)
                {
                    bottom *= 0.78 + 0.23 * ripple + 0.27 * grain + 0.52 * (streaks - 0.5);
                    bottom *= lerp(float3(0.33, 0.59, 0.54), float3(1.0, 0.98, 0.88), smoothstep(0.23, 0.63, mottling));
                }
                else if (kind < 0.7)
                {
                    bottom *= 0.52 + streaks * 0.69 + grain * 0.22;
                }
                else
                {
                    bottom *= 0.76 + grain * 0.39;
                    lit = 0.82;
                }
                float2 uv = q * 1.6 + float2(0.38 * t, -0.25 * t);
                float f = ShoalValueNoise(uv * 0.77 + 1.8 * ShoalValueNoise(0.75 * uv + float2(0.21 * t, 0.38 * t)));
                float g = ShoalValueNoise(q * 1.87 + float2(0.42 * t, 0.21 * t) + f * 1.3);
                float light = pow(saturate(1.0 - abs(0.5 - f) * 6.7), 3.0) + 0.62 * pow(saturate(1.0 - abs(0.45 - g) * 7.1), 3.0);
                float3 through = exp(min(p.z, 0.0) * float3(0.59, 0.21, 0.164));
                float underPier = 1.0 - 0.61 * smoothstep(31.0, 35.0, -p.y) * (1.0 - smoothstep(28.0, 36.0, p.x));
                float3 col = bottom * through * lit * underPier * (0.45 + (0.35 + 0.19 * g) * light * _Caustics) + float3(0.002, 0.01, 0.013);
                col = MixFog(col, i.fogFactor);
                return float4(col, 1.0);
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
                float _Caustics;
            CBUFFER_END

            struct Attr { float4 posOS : POSITION; float4 color : COLOR; };
            struct Vary { float4 posCS : SV_POSITION; };

            Vary Vert(Attr i)
            {
                Vary o;
                float3 posWS = TransformObjectToWorld(i.posOS.xyz);
                float3 posUE = UnityToUEMeters(posWS);
                float bend = saturate((i.color.a - 0.69) * 3.25);
                float t = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                float3 swayUE = float3(
                    sin(2.2 * t + posUE.y * 1.4 + posUE.x) * 0.05,
                    cos(1.84 * t + posUE.x * 0.69) * 0.032,
                    0.0) * (bend * bend);
                posWS += UEToUnityMeters(swayUE);
                o.posCS = TransformWorldToHClip(posWS);
                return o;
            }
            half4 Frag(Vary i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
