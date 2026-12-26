Shader "Shoal/DynamicAtmosphere"
{
    Properties
    {
        [Header(Sun and Atmosphere)]
        _SunPitch("Sun Elevation (deg)", Range(-2, 65)) = 10.0
        _SunYaw("Sun Azimuth (deg)", Range(0, 360)) = 236.0
        _SunSize("Sun Disc Radius (rad)", Range(0.005, 0.06)) = 0.020
        _SunIntensity("Sun Disc HDR Intensity", Range(0, 30)) = 16.0
        _MieStrength("Mie Glow Strength", Range(0, 3)) = 1.15

        [Header(Sky Gradient)]
        _HorizonColor("Horizon Color", Color) = (0.86, 0.64, 0.50, 1)
        _MidSkyColor("Mid Sky Color", Color) = (0.52, 0.50, 0.64, 1)
        _ZenithColor("Zenith Color", Color) = (0.16, 0.24, 0.40, 1)
        _GroundColor("Lower Hemisphere Color", Color) = (0.28, 0.30, 0.34, 1)

        [Header(Volumetric Clouds)]
        _CloudCoverage("Cloud Coverage", Range(0.1, 0.9)) = 0.50
        _CloudDensity("Cloud Density", Range(0.1, 3.0)) = 1.05
        _CloudScale("Cloud Scale", Range(0.00005, 0.0008)) = 0.00024
        _CloudBottom("Cloud Layer Bottom (m)", Range(400, 3000)) = 1350.0
        _CloudThickness("Cloud Layer Thickness (m)", Range(600, 4500)) = 2400.0
        _CloudSpeed("Cloud Wind Speed", Range(0, 120)) = 22.0
        _CloudDarkColor("Cloud Shadow Color", Color) = (0.22, 0.24, 0.34, 1)
        _CloudLitColor("Cloud Sunlit Color", Color) = (1.0, 0.78, 0.58, 1)
        _CloudLitBoost("Cloud Sunlit Boost", Range(0.5, 4.0)) = 2.2

        [Header(Horizon Fog)]
        _FogBlendHeight("Horizon Fog Height", Range(0.01, 0.35)) = 0.14
        _FogBlendStrength("Horizon Fog Strength", Range(0, 1)) = 0.95
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "VolumetricDynamicAtmosphere"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _ShoalTime;

            CBUFFER_START(UnityPerMaterial)
                float _SunPitch;
                float _SunYaw;
                float _SunSize;
                float _SunIntensity;
                float _MieStrength;
                float4 _HorizonColor;
                float4 _MidSkyColor;
                float4 _ZenithColor;
                float4 _GroundColor;
                float _CloudCoverage;
                float _CloudDensity;
                float _CloudScale;
                float _CloudBottom;
                float _CloudThickness;
                float _CloudSpeed;
                float4 _CloudDarkColor;
                float4 _CloudLitColor;
                float _CloudLitBoost;
                float _FogBlendHeight;
                float _FogBlendStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
            };

            // -----------------------------------------------------------------
            // 3D 光滑噪声（消除 2D 碎片感与折线棱角，适合体渲染蓬松积云）
            // -----------------------------------------------------------------
            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);
                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);
                return lerp(nxy0, nxy1, u.z);
            }

            float Fbm3D_Base(float3 p)
            {
                float sum = 0.0;
                float amp = 0.54;
                // 柔和 3D 旋转减少轴向规律感
                const float3x3 m = float3x3(
                     0.00,  0.80,  0.60,
                    -0.80,  0.36, -0.48,
                    -0.60, -0.48,  0.64
                );
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    sum += amp * Noise3D(p);
                    p = mul(m, p) * 2.02 + float3(1.7, 9.2, 4.1);
                    amp *= 0.48;
                }
                return sum;
            }

            float Fbm3D_Detail(float3 p)
            {
                float sum = 0.0;
                float amp = 0.60;
                [unroll]
                for (int i = 0; i < 2; i++)
                {
                    sum += amp * Noise3D(p);
                    p = p * 2.13 + float3(3.1, 5.7, 2.3);
                    amp *= 0.45;
                }
                return sum;
            }

            // 射线与同心球壳相交（返回距原点沿 dir 的交点距离）
            float RaySphereIntersect(float rOrigin, float dy, float radius)
            {
                float b = rOrigin * dy;
                float c = rOrigin * rOrigin - radius * radius;
                float disc = max(b * b - c, 0.0);
                return -b + sqrt(disc);
            }

            // Henyey-Greenstein 双瓣相位函数（云朵前向银边 + 背向柔和散射）
            float HGPhase(float cosTheta, float g)
            {
                float g2 = g * g;
                return (1.0 - g2) / (4.0 * 3.14159265 * pow(max(1.0 + g2 - 2.0 * g * cosTheta, 1e-4), 1.5));
            }

            float SampleCloudDensity(float3 pos, float windTime, float innerR, float thickness)
            {
                float h = saturate((length(pos) - innerR) / thickness);
                // 经典积云高度轮廓：平缓云底 + 浑圆膨大云顶 + 顶部柔和消散
                float heightProfile = smoothstep(0.0, 0.16, h) * (1.0 - smoothstep(0.48, 1.0, h));
                if (heightProfile <= 0.001) return 0.0;

                float3 samplePos = pos * _CloudScale + float3(windTime, 0.0, windTime * 0.35) * _CloudScale;
                float baseShape = Fbm3D_Base(samplePos);

                // Coverage 控制平滑映射：柔软蓬松的积云团块
                float cov = lerp(0.68, 0.34, _CloudCoverage);
                float cloud = smoothstep(cov - 0.18, cov + 0.28, baseShape) * heightProfile;
                if (cloud <= 0.002) return 0.0;

                float detail = Fbm3D_Detail(samplePos * 2.1 - float3(0.0, windTime * _CloudScale * 0.35, 0.0));
                float erode = (detail - 0.5) * 0.24 * (1.0 - cloud * 0.6);
                return saturate(cloud - erode * 0.45) * _CloudDensity;
            }

            float IGN(float2 pixelPos)
            {
                return frac(52.9829189 * frac(dot(pixelPos, float2(0.06711056, 0.00583715))));
            }

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.dirWS = i.positionOS.xyz;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 dir = normalize(i.dirWS);
                float y = dir.y;
                float elev = max(y, 0.0);

                float sp = radians(_SunPitch);
                float sy = radians(_SunYaw);
                float3 sunDir = normalize(float3(cos(sp) * sin(sy), sin(sp), cos(sp) * cos(sy)));
                float sunDot = dot(dir, sunDir);
                float sunCos = saturate(sunDot);

                // 1) 大气背景渐变 + 饱满的晚霞 Mie 光晕 + HDR 太阳盘（供 Bloom 与 ACES 发挥）
                float3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0, 0.24, elev));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.18, 0.80, elev));

                float azMatch = saturate(dot(normalize(dir.xz + 1e-5), normalize(sunDir.xz + 1e-5)));
                sky += _CloudLitColor.rgb * (exp(-elev * 5.8) * pow(azMatch, 2.2) * 0.65 * _MieStrength);
                sky += float3(1.0, 0.56, 0.28) * (pow(sunCos, 10.0) * 0.55 * _MieStrength);
                sky += float3(1.0, 0.72, 0.44) * (pow(sunCos, 64.0) * 1.15 * _MieStrength);
                sky += float3(1.0, 0.86, 0.64) * (pow(sunCos, 420.0) * 2.20 * _MieStrength);

                float sunDisc = smoothstep(cos(_SunSize * 1.35), cos(_SunSize * 0.45), sunDot);
                sky += float3(1.0, 0.88, 0.68) * (sunDisc * _SunIntensity * smoothstep(-0.01, 0.03, y));

                // 2) 体渲染云层（球壳 Raymarching）
                float3 col = sky;
                if (y > 0.005)
                {
                    const float earthR = 6371000.0;
                    float innerR = earthR + _CloudBottom;
                    float outerR = innerR + _CloudThickness;
                    float3 origin = float3(0.0, earthR, 0.0);

                    float t0 = RaySphereIntersect(earthR, y, innerR);
                    float t1 = RaySphereIntersect(earthR, y, outerR);
                    float maxDist = min(t1 - t0, 22000.0);

                    const int STEPS = 44;
                    const int LIGHT_STEPS = 6;
                    float stepLen = maxDist / STEPS;
                    float windTime = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * _CloudSpeed;
                    float jitter = IGN(i.positionCS.xy);

                    // 双瓣相位函数（银边 + 柔和回散）
                    float phase = lerp(HGPhase(sunDot, 0.56), HGPhase(sunDot, -0.22), 0.38);
                    float phaseNorm = saturate(phase * 2.8 + 0.42);

                    float transmittance = 1.0;
                    float3 scattered = 0.0;
                    float3 sunColor = _CloudLitColor.rgb * _CloudLitBoost;
                    float3 ambientTop = lerp(_MidSkyColor.rgb, _CloudLitColor.rgb, 0.28) * 0.95;
                    float3 ambientBot = _CloudDarkColor.rgb * 1.12;

                    [loop]
                    for (int s = 0; s < STEPS; s++)
                    {
                        float dist = t0 + (s + jitter) * stepLen;
                        float3 pos = origin + dir * dist;
                        float dens = SampleCloudDensity(pos, windTime, innerR, _CloudThickness);
                        if (dens > 0.002)
                        {
                            float lightTau = 0.0;
                            float lStep = _CloudThickness * 0.14;
                            [unroll]
                            for (int ls = 0; ls < LIGHT_STEPS; ls++)
                            {
                                float3 lPos = pos + sunDir * ((ls + 0.5) * lStep);
                                lightTau += SampleCloudDensity(lPos, windTime, innerR, _CloudThickness) * lStep * 0.00095;
                            }

                            // Beer-Powder 多重散射近似：迎光面澎湃金边，背光面深邃暮蓝
                            float beer = exp(-lightTau * 1.15);
                            float powder = 1.0 - exp(-lightTau * 2.2);
                            float sunEnergy = lerp(beer, beer * (0.48 + 0.85 * powder), 0.42) * phaseNorm;

                            float hNorm = saturate((length(pos) - innerR) / _CloudThickness);
                            float3 ambient = lerp(ambientBot, ambientTop, hNorm);
                            float3 sampleLight = sunColor * sunEnergy + ambient * 0.72;

                            float sigma = dens * stepLen * 0.00125;
                            float stepTrans = exp(-sigma);
                            float alpha = 1.0 - stepTrans;

                            scattered += transmittance * sampleLight * alpha;
                            transmittance *= stepTrans;
                            if (transmittance < 0.02) break;
                        }
                    }

                    float cloudAlpha = (1.0 - transmittance) * smoothstep(0.005, 0.14, y);
                    // 将散射光柔和融入天空（同时随地平线距离淡出）
                    float3 cloudFinal = scattered / max(1.0 - transmittance, 1e-4);
                    // 远处云层向大气雾色轻微空气透视
                    float aerialFade = smoothstep(8000.0, 42000.0, t0) * 0.55;
                    cloudFinal = lerp(cloudFinal, lerp(_HorizonColor.rgb, unity_FogColor.rgb, 0.5), aerialFade);
                    col = lerp(sky, cloudFinal, cloudAlpha);
                }
                else
                {
                    col = _GroundColor.rgb;
                }

                // 3) 地平线无缝衔接全局 unity_FogColor
                float fogMask = (1.0 - smoothstep(-0.02, _FogBlendHeight, y)) * _FogBlendStrength;
                col = lerp(col, unity_FogColor.rgb, fogMask);

                return float4(max(col, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
