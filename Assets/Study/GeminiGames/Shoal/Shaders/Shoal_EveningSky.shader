Shader "Shoal/EveningSky"
{
    Properties
    {
        _SunDirection("Sun Direction (UE Space)", Vector) = (0.84, -0.45, 0.20, 0)
        _HorizonColor("Horizon Color", Color) = (0.76, 0.62, 0.55, 1)
        _ZenithColor("Zenith Color", Color) = (0.73, 0.74, 0.78, 1)
        _SunGlowColor("Sun Glow Color", Color) = (0.84, 0.80, 0.76, 1)
        _CloudDarkColor("Cloud Shadow Color", Color) = (0.47, 0.46, 0.51, 1)
        _CloudLitColor("Cloud Lit Color", Color) = (1.0, 0.90, 0.82, 1)
        _CloudLitIntensity("Cloud Lit Intensity", Range(0.5, 3.0)) = 1.8
        _CloudSpeed("Cloud Drift Speed", Range(0.0, 0.25)) = 0.032
        _CloudCoverage("Cloud Coverage", Range(0.0, 1.0)) = 0.55
        _FogBlend("Horizon Fog Blend", Range(0.0, 1.0)) = 0.85
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "EveningDynamicSkybox"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShoalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SunDirection;
                float4 _HorizonColor;
                float4 _ZenithColor;
                float4 _SunGlowColor;
                float4 _CloudDarkColor;
                float4 _CloudLitColor;
                float _CloudLitIntensity;
                float _CloudSpeed;
                float _CloudCoverage;
                float _FogBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.dirWS = i.positionOS.xyz;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                return o;
            }

            // 动态程序化晚霞天空球：随 _ShoalTime（与海浪同步）实时漂移的双层云、太阳晕光与地平线雾衔接
            float4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(UnityDirToUE(i.dirWS));
                float h = max(dir.z, 0.0);
                float3 sunDir = normalize(_SunDirection.xyz);
                float west = saturate(dot(normalize(float2(dir.x, dir.y) + 1e-5), normalize(sunDir.xy)));

                float t = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * _CloudSpeed;

                // 大气渐变 + 西侧晚霞散射
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, smoothstep(0.0, 0.24, h));
                float sunDot = saturate(dot(dir, sunDir));
                sky += pow(west, 4.5) * _SunGlowColor.rgb * 0.78;
                sky += pow(sunDot, 22.0) * float3(0.55, 0.34, 0.18);
                sky += pow(sunDot, 640.0) * float3(2.4, 1.55, 0.95);

                // 穹顶平面投影（避免极点/接缝拉伸）并加入双速漂移
                float projScale = 1.0 / (h + 0.18);
                float2 baseUV = float2(atan2(dir.y, dir.x) * 5.2, h * 13.0);
                baseUV.y -= baseUV.x * 0.31;
                baseUV += float2(-1.33, 1.68);

                float2 drift1 = float2(t * 1.15, t * 0.18);
                float2 drift2 = float2(t * 0.62, -t * 0.09);

                float2 u = baseUV + drift1;
                u += 0.69 * float2(ShoalFbm(u * 1.53), ShoalFbm(u * 1.44 + 5.7));
                float f = ShoalFbm(u + 3.24);
                float sunSample = ShoalFbm(u + 3.24 + float2(0.035, 0.055));

                float2 uWisp = (baseUV + drift2 * (0.7 + 0.15 * projScale * 0.1)) * float2(1.2, 1.53) + 1.0;
                float wisps = ShoalFbm(uWisp);

                float3 cloudLit = _CloudLitColor.rgb * _CloudLitIntensity;
                float3 cloud = lerp(_CloudDarkColor.rgb, cloudLit,
                                    saturate((f - sunSample) * 3.35 + 0.10 + west * 0.18));

                float edgeLow = lerp(0.58, 0.24, _CloudCoverage);
                float edgeHigh = edgeLow + 0.34;
                float cloudMask = smoothstep(edgeLow, edgeHigh, f) * smoothstep(0.0, 0.09, h + 0.03);

                float under = ShoalFbm(u * 0.81 + 8.14);
                float3 c = lerp(sky, cloud, cloudMask * 0.88);
                c += float3(0.9, 0.71, 0.54)
                     * pow(saturate(1.0 - length(dir.xy - float2(0.84, -0.45)) * 3.0), 3.0)
                     * smoothstep(0.44, 0.68, under)
                     * smoothstep(0.0, 0.12, h + 0.04);
                c = lerp(c, float3(0.38, 0.33, 0.372), smoothstep(0.42, 0.68, wisps) * 0.30 * smoothstep(0.0, 0.10, h + 0.03));

                // 与全局 unity_FogColor 平滑衔接，消除地平线硬边
                float horizonFog = (1.0 - smoothstep(-0.02, 0.11, dir.z)) * _FogBlend;
                c = lerp(c, unity_FogColor.rgb, horizonFog);
                return float4(max(c, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
