Shader "Shoal/Ocean"
{
    Properties
    {
        _Clarity("Water Clarity", Float) = 1.0
        _Distortion("Refraction Distortion", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        LOD 300
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ShoalOceanForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ShoalCommon.hlsl"

            TEXTURE2D(_ReefReflectionTex);
            SAMPLER(sampler_ReefReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                float _Clarity;
                float _Distortion;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 restWS     : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 screenPos  : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 restWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 restUE = UnityToUEMeters(restWS);
                float waveTime = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                float amp = clamp(_ShoalWaveHeight, 0.0, 1.85);
                float2 grad;
                float curl;
                float3 dispUE = ShoalSampleSea(restUE.xy, waveTime, amp, grad, curl);
                float3 posWS = restWS + UEToUnityMeters(dispUE);

                o.restWS = restWS;
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // sea.ush + shoal.ush 原样移植
            float4 Frag(Varyings i) : SV_Target
            {
                float3 restUE = UnityToUEMeters(i.restWS);
                float2 restXY = restUE.xy;
                float waveTime = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                float amplitude = clamp(_ShoalWaveHeight, 0.0, 1.85);
                float2 slope;
                float compression;
                float3 displacement = ShoalSampleSea(restXY, waveTime, amplitude, slope, compression);
                float3 p = float3(restXY, 0.0) + displacement;
                float t = waveTime;

                float2 wind = float2(0.38, 0.925);
                float2 flow = restXY + wind * t * 0.84;
                float2 flow2 = restXY + float2(-0.36, 0.57) * t;
                float2 viewAxis = float2(0.82473, -0.56553);
                float2 rightAxis = float2(0.56553, 0.82473);
                float2 sw = float2(dot(wind, flow), dot(float2(-wind.y, wind.x), flow));
                float d = length(p - float3(0.0, 0.0, 8.6));

                float micro = ShoalFbm(sw * float2(3.2, 1.52) + 3.13) - 0.5;
                float ripple = ShoalFbm(flow2 * float2(2.1, 5.3) + micro * 0.75) - 0.5;
                float energy = ShoalFbm(flow * 0.49 + 0.63 * ripple);
                float2 fine = float2(micro, ripple) * lerp(0.265, 0.113, smoothstep(38.0, 125.0, d));
                float2 waveSlope = slope / (1.0 - clamp(compression, -0.5, 0.58));
                float2 normalSlope = waveSlope * 0.61 + fine * amplitude * clamp(_ShoalRippleStrength, 0.0, 2.5);

                float3 N = normalize(float3(-normalSlope, 1.0));
                float3 V = normalize(UnityDirToUE(GetWorldSpaceViewDir(i.positionWS)));
                float3 R = reflect(-V, N);
                float grazing = 1.0 - saturate(dot(N, V));
                float fresnel = 0.19 + 0.488 * pow(grazing, 3.7);

                float3 base = float3(0.012, 0.031, 0.036) * (0.49 + 0.87 * energy + 0.4 * micro);
                base += float3(0.004, 0.018, 0.017) * smoothstep(-0.10, 0.32, displacement.z);

                // 镜像反射 UV（使用 ShoalOceanController 渲染的 _ReefReflectionTex）
                float2 waveOffset = float2(dot(normalSlope, viewAxis), dot(normalSlope, rightAxis));
                float3 ray = normalize(float3(dot(p.xy, viewAxis), dot(p.xy, rightAxis), 8.6 + p.z));
                ray.y -= 0.36 * waveOffset.y;
                ray.z -= 0.644 * waveOffset.x;
                float2 uvRefl = 0.5 + float2(ray.y, -1.77778 * dot(ray.xz, float2(-0.15643, 0.98769)))
                                    / (1.349 * max(0.18, dot(ray.xz, float2(0.98769, 0.15643))));
                // Unity RenderTexture V 轴方向与 UE 相反，翻转 y 对齐
                float3 scene = SAMPLE_TEXTURE2D(_ReefReflectionTex, sampler_ReefReflectionTex, clamp(float2(uvRefl.x, 1.0 - uvRefl.y), 0.001, 0.999)).rgb;

                float3 env = lerp(float3(0.36, 0.30, 0.265), float3(0.31, 0.38, 0.47), saturate(R.z * 2.1));
                float edge = min(min(uvRefl.x, 1.0 - uvRefl.x), min(uvRefl.y, 1.0 - uvRefl.y));
                float matchingView = smoothstep(0.88, 0.997, dot(-V, normalize(p - float3(0.0, 0.0, 8.6))));
                float3 reflected = lerp(env, min(scene, 3.0), matchingView * smoothstep(0.0, 0.035, edge));
                float3 radiance = base + reflected * fresnel * float3(0.88, 0.95, 0.995);

                float shine = saturate(dot(R, normalize(float3(0.892, -0.398, 0.207))));
                radiance += float3(1.0, 0.59, 0.26) * (0.032 * pow(shine, 155.0) + 0.82 * pow(shine, 1830.0));

                // 海堤、桥墩、木桩、船体与浮标的解析 SDF 泡沫
                float2 wall = max(abs(p.xy - float2(60.6, -38.4)) - float2(23.6, 7.0), 0.0);
                float coast = length(wall);
                float2 pier = float2(abs(frac((p.x - 84.22) / 12.0 + 0.5) - 0.5) * 12.0, abs(p.y + 34.32));
                if (p.x > 82.0 && p.x < 120.0)
                    coast = min(coast, length(max(pier - float2(0.86, 3.05), 0.0)));
                if (p.x > 15.0 && p.x < 27.0 && p.y < -33.0)
                {
                    float2 piles = float2(2.44 * (frac((p.x - 16.2) / 2.44 + 0.5) - 0.5), p.y + 34.99);
                    coast = min(coast, length(piles) - 0.18);
                }
                float2 boat = p.x < 75.0 ? p.xy - float2(32.2, -33.48) : (p.xy - float2(115.2, -12.8)) / 1.25;
                if (p.x > 75.0)
                    boat = float2(boat.x + 0.07 * boat.y, boat.y - 0.07 * boat.x);
                float halfWidth = 1.16 * (1.0 - 0.895 * pow(saturate(abs(boat.x) / 4.72), 4.0));
                float hull = length(max(abs(boat) - float2(4.72, halfWidth), 0.0));
                coast = min(coast, hull);
                coast = min(coast, min(length(p.xy - float2(61.57, -17.73)), length(p.xy - float2(109.6, -13.6))) - 0.33);

                float turbulent = ShoalFbm(flow2 * 2.43 + micro * 0.61);
                float wash = sin(3.1 * coast - 3.24 * t + energy * 4.0);
                float reach = max(0.12, 0.48 + 0.36 * wash + displacement.z * 1.47 + 0.27 * energy);
                float surf = (1.0 - smoothstep(0.0, reach, max(0.0, coast))) * (0.34 + 0.87 * turbulent + 0.51 * ripple);
                float lace = (1.0 - smoothstep(0.0, 2.3, coast)) * smoothstep(0.55, 0.94, turbulent + 0.35 * wash + 0.47 * ripple);
                float breaker = smoothstep(0.148, 0.295, compression) * smoothstep(0.49, 0.78, turbulent + 0.46 * energy + 0.24 * micro);
                float foam = saturate((surf + 0.46 * lace + 0.8 * breaker) * clamp(_ShoalFoamAmount, 0.0, 2.5));
                float3 froth = float3(0.435, 0.524, 0.563) * (0.55 + 0.73 * turbulent);

                // shoal.ush 水深吸收与透射
                float2 screenUV = i.screenPos.xy / max(i.screenPos.w, 1e-5);
                float rawBedDepth = SampleSceneDepth(screenUV);
                float bedZ = LinearEyeDepth(rawBedDepth, _ZBufferParams);
                float surfaceZ = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float pathMetres = max(0.0, bedZ - surfaceZ);
                float depth = pathMetres * max(0.066, abs(V.z));
                float optical = (0.71 * depth + 0.065 * pathMetres) / max(0.25, _Clarity);
                float seeThrough = 0.91 * exp(-0.39 * optical - 0.095 * optical * optical);
                float shallow = 1.0 - smoothstep(1.05, 4.9, optical);
                float reflectionWeight = 0.09 + 0.76 * pow(grazing, 4.45);
                float coverage = saturate(1.0 - seeThrough * (1.0 - reflectionWeight) * (1.0 - foam * foam));
                float3 shelf = lerp(float3(0.006, 0.064, 0.088), float3(0.017, 0.159, 0.152), saturate(energy + 0.42 * micro));
                float3 tintWash = lerp(radiance, radiance * 0.71 + shelf, shallow);
                float3 waterColor = lerp(tintWash, froth, foam * foam);
                waterColor = MixFog(waterColor, i.fogFactor);
                return float4(waterColor, coverage);
            }
            ENDHLSL
        }
    }
}
