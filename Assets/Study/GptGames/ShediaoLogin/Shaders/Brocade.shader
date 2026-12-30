Shader "Shediao/Embroidered Silk"
{
    // 主衣、飘带扣、薄纱和飘带共用此 Pass。建议从 Frag 读起，先看两套 UV 如何参与混合。
    // 本文件是在 URP 中重写的前向版本。原帧的多目标输出已归并为一次着色。
    Properties
    {
        [Header(Silk  UV0)]
        [MainTexture][NoScaleOffset] _Silk ("Base colour and coverage", 2D) = "white" {}
        [MainColor] _Tint ("Silk tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _SilkNormal ("Tangent normal RG", 2D) = "bump" {}
        [NoScaleOffset] _Surface ("Roughness and reflection mask", 2D) = "white" {}
        [NoScaleOffset] _Specular ("Specular colour", 2D) = "black" {}
        [NoScaleOffset] _Regions ("Weave regions RGB and inverse A", 2D) = "black" {}
        [Header(Embroidery  UV1)]
        [NoScaleOffset] _Embroidery ("Colour and thread coverage", 2D) = "black" {}
        [NoScaleOffset] _ThreadNormal ("Thread normal RG", 2D) = "bump" {}
        [NoScaleOffset] _ThreadSpec ("Specular and roughness A", 2D) = "black" {}
        _ThreadTint ("Thread tint", Color) = (1, 1, 1, 1)
        _EmbroideryWeight ("Embroidery", Range(0, 1)) = 1
        [Header(Weave and studio reflection)]
        [NoScaleOffset] _Fabrics ("Weave normals and RGBM reflection", 2DArray) = "" {}
        _Weave ("Weave normals", Range(0, 2)) = 1
        _NormalScale ("Relief", Range(0, 2)) = 1
        _Roughness ("Roughness offset", Range(-0.5, 0.5)) = 0
        _Lustre ("Silk lustre", Range(0, 2)) = 1
        _Reflection ("Studio reflection", Range(0, 2)) = 1
        [Header(Drapery)]
        [Toggle] _Sheer ("Translucent silk", Float) = 0
        _Opacity ("Gauze opacity", Range(0, 1)) = 1
        _Grazing ("Grazing coverage", Range(0, 1)) = 1
        [Header(Lighting)]
        [NoScaleOffset] _Irradiance ("Baked light gain and depth", 2D) = "gray" {}
        _CaptureLight ("Pose lighting", Range(0, 1)) = 0
        [HideInInspector] _LightUV ("Lightmap UV", Vector) = (1, 1, 0, 0)
        [HideInInspector] _Depth ("Depth decode", Vector) = (7, 2, 0.02, 0.06)
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _Src ("SrcBlend", Float) = 1
        [HideInInspector] _Dst ("DstBlend", Float) = 0
        [HideInInspector] _Probe ("Probe", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Pass
        {
            Name "Silk"
            Tags { "LightMode"="UniversalForwardOnly" }
            // 主衣直接写入。薄纱和飘带先画内面再画外面，保留深度写入并采用非预乘 Alpha。
            ZWrite On
            ZTest LEqual
            Cull [_Cull]
            Blend [_Src] [_Dst], One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "PortraitLighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            // 采样按用途分组。共用 sampler_Silk 只统一过滤和寻址，各贴图的颜色空间由导入器决定。
            TEXTURE2D(_Silk);
            SAMPLER(sampler_Silk);
            TEXTURE2D(_SilkNormal);
            TEXTURE2D(_Surface);
            TEXTURE2D(_Specular);
            TEXTURE2D(_Regions);

            TEXTURE2D(_Embroidery);
            TEXTURE2D(_ThreadNormal);
            TEXTURE2D(_ThreadSpec);

            TEXTURE2D_ARRAY(_Fabrics);
            SAMPLER(sampler_Fabrics);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _ThreadTint, _LightUV, _Depth;
                float _EmbroideryWeight, _Weave, _NormalScale, _Roughness;
                float _Lustre, _Reflection, _Sheer, _Opacity, _Grazing, _CaptureLight, _Probe;
            CBUFFER_END

            // 两张平坦法线合成后仍指向 +Z。叠加 XY 起伏，Z 用乘积，再归一化。
            float3 BlendSilkNormalsTS(float3 baseTS, float3 detailTS)
            {
                return normalize(float3(baseTS.xy + detailTS.xy, baseTS.z * detailTS.z));
            }

            // 四个区域可重叠，优先级从低到高为 R、G、B、反相 A。
            // 这里只在计算权重时扣去更高优先级的贡献，结果不保证相加为 1。
            float4 SeparateRegions(float4 masks)
            {
                return saturate(float4(
                    masks.r - masks.g - masks.b - masks.a,
                    masks.g - masks.b - masks.a,
                    masks.b - masks.a,
                    masks.a));
            }

            float4 SampleFabric(float2 uv, float slice)
            {
                return SAMPLE_TEXTURE2D_ARRAY(_Fabrics, sampler_Fabrics, uv, slice);
            }

            // 底布与绣线的大尺度法线先合成，然后叠加由四个区域控制的微小织纹。
            // 同一个图案可以改变法线，也可以改变粗糙度，两条路径使用不同的数组切片。
            float3 BuildSilkNormalTS(float2 uv, float2 stitchUV, float stitch, bool sheer, out float4 masks)
            {
                float3 silkTS = DecodeNormalRG(SAMPLE_TEXTURE2D_BIAS(_SilkNormal, sampler_Silk, uv, -1).rg);
                float3 threadTS = DecodeNormalRG(SAMPLE_TEXTURE2D(_ThreadNormal, sampler_Silk, stitchUV).rg);
                float3 normalTS = normalize(lerp(silkTS, BlendSilkNormalsTS(silkTS, threadTS), stitch));

                // 区域图的最后一个通道存的是反向遮罩，这里还原成和 RGB 一样的权重。
                masks = SAMPLE_TEXTURE2D(_Regions, sampler_Silk, uv);
                masks.a = 1 - masks.a;

                // 切片 0 至 3 对应原数组 144、138、145、166。UV 倍率控制单位面积的重复次数。
                float4 weaveR = SampleFabric(uv * (sheer ? 30 : 50), sheer ? 2 : 0);
                float4 weaveG = SampleFabric(uv * (sheer ?  3 : 30), 1);
                float4 weaveB = SampleFabric(uv * (sheer ? 50 : 20), sheer ? 2 : 0);
                float4 weaveA = SampleFabric(uv * (sheer ? 12 : 20), sheer ? 3 : 0);

                // 顺序覆盖决定纹路方向，数组的 A 通道另行决定强度。交换顺序会改变交叠区。
                float3 detailTS = lerp(float3(0, 0, 1), DecodeNormalRG(weaveR.rg), masks.r);
                detailTS = lerp(detailTS, DecodeNormalRG(weaveG.rg), masks.g);
                detailTS = lerp(detailTS, DecodeNormalRG(weaveB.rg), masks.b);
                detailTS = normalize(lerp(detailTS, DecodeNormalRG(weaveA.rg), masks.a));

                float4 amplitudes = float4(weaveR.a, weaveG.a, weaveB.a, weaveA.a);
                float4 weights = SeparateRegions(masks * amplitudes);
                float4 strengths = sheer ? float4(0.6, 2, 0.8, 0.8) : float4(0.65, 5, 0.3, 0.25);

                // 绣线完全盖住底布时，织纹应当退掉。先限制强度再扣刺绣，顺序有意义。
                float weaveWeight = saturate(saturate(dot(weights, strengths)) - stitch);
                normalTS = normalize(lerp(normalTS, BlendSilkNormalsTS(normalTS, detailTS), weaveWeight * _Weave));
                normalTS.xy *= _NormalScale;
                return normalTS;
            }

            // 粗糙度越低，高光越集中。_Weave 只控制上面的细节法线，下面仍会采样纹样。
            float EvaluateSilkRoughness(float2 uv, float4 masks, bool sheer, float stitch,
                                        float baseRoughness, float threadRoughness)
            {
                float roughness = lerp(baseRoughness, threadRoughness, stitch);

                // 主衣读取 4 至 7，薄纱读取 8 至 10。薄纱的 G、B 共用切片 9 但频率不同。
                float4 patternAlpha;
                patternAlpha.r = SampleFabric(uv * (sheer ? 12 : 20), sheer ? 8 : 4).a;
                patternAlpha.g = SampleFabric(uv * (sheer ?  5 : 30), sheer ? 9 : 5).a;
                patternAlpha.b = SampleFabric(uv * (sheer ?  8 : 12), sheer ? 9 : 6).a;
                patternAlpha.a = SampleFabric(uv * (sheer ? 40 : 60) + (sheer ? 0 : 0.1905), sheer ? 10 : 7).a;

                float4 weights = SeparateRegions(masks * patternAlpha);
                float4 response = sheer ? float4(0.65, 0.37, 0.35, 0.05) : float4(0.15, 0.65, 0.4, 0.35);
                float4 pattern = sheer ? float4(masks.r * (1 - weights.r), weights.gba)
                                       : float4(weights.r, masks.gba * (1 - weights.gba));
                float patternRoughness = dot(pattern, float4(1, 1, 1, 1));
                float influence = dot(masks, response) * (1 - stitch);
                roughness = lerp(roughness, patternRoughness, influence);
                return clamp(roughness + _Roughness, 0.04, 1);
            }

            // 第 11 层来自原数组 178。RGBM 的 A 是亮度乘数。粗糙度越高，选用的 mip 越模糊。
            // 这里用观察空间法线查摄影棚反射图。scaleBias 是环境 BRDF 的拟合结果。
            float3 SampleStudioReflection(float2 matcapUV, float NdotV, float roughness, float3 f0)
            {
                float4 rgbm = SAMPLE_TEXTURE2D_ARRAY_LOD(_Fabrics, sampler_LinearClamp, matcapUV, 11, roughness * 8);
                float4 fit = roughness * float4(-1, -0.0275, -0.572, 0.022) + float4(1, 0.0425, 1.04, -0.04);
                float term = min(fit.x * fit.x, exp2(-9.28 * NdotV)) * fit.x + fit.y;
                float2 scaleBias = float2(-1.04, 1.04) * term + fit.zw;
                float3 envBRDF = f0 * scaleBias.x + saturate(f0.g * 50.0) * scaleBias.y;
                return rgbm.rgb * (16 * rgbm.a * 0.682292) * envBRDF;
            }

            float3 ShadeSilk(float3 albedo, float3 normalWS, float3 viewWS, float NdotV,
                             float roughness, float3 f0, float3 silkSpecular, float4 surface)
            {
                // 底布反射有独立的强度遮罩。第二项使用混合后的 F0 和粗糙度，两者相加。
                float2 matcapUV = TransformWorldToViewDir(normalWS).xy * float2(0.5, -0.5) + 0.5;
                float3 reflected = SampleStudioReflection(matcapUV, NdotV, saturate(surface.r + _Roughness), silkSpecular)
                                 * surface.b;
                reflected += SampleStudioReflection(matcapUV, NdotV, roughness, f0);

                Light key = GetMainLight();
                float3 lightWS = key.direction;
                float3 halfWS = SafeNormalize(lightWS + viewWS);
                float NdotL = saturate(dot(normalWS, lightWS));
                float3 direct = EvaluateDirectSpecular(f0, roughness, saturate(dot(normalWS, halfWS)),
                                                        NdotV, NdotL, saturate(dot(lightWS, halfWS)));
                float3 diffuse = albedo * (float3(0.413, 0.413, 0.365) + normalWS.y * 0.085
                                         + key.color * (0.88 * NdotL / PI));
                return diffuse + _Lustre * (0.88 * _Reflection * reflected + 0.8 * direct * key.color);
            }

            // 数值通道先抵消最终显示的 sRGB 编码。底色已经在线性空间，直接输出。
            // _Probe 的 3 和 4 供校准使用。面板上的通道编号见 ShediaoStudy.ConfigureOverrides。
            float3 InspectSilk(float3 lit, float3 albedo, float3 normalWS, float stitch,
                               float roughness, float4 masks, float referenceDepth)
            {
                float3 color = lit;
                if (_Probe > 6.5)
                {
                    float4 regions = SeparateRegions(masks);
                    float3 palette = regions.r * float3(0.24, 0.83, 0.74) + regions.g * float3(1, 0.72, 0.27)
                                   + regions.b * float3(0.75, 0.49, 0.96) + regions.a * float3(1, 0.4, 0.43);
                    color = SRGBToLinear(saturate(palette));
                }
                else if (_Probe > 5.5) color = SRGBToLinear(roughness.xxx);
                else if (_Probe > 4.5) color = SRGBToLinear(stitch.xxx);
                else if (_Probe > 3.5) color = (referenceDepth - 7.0) * 0.5;
                else if (_Probe > 2.5) color = 1;
                else if (_Probe > 1.5) color = SRGBToLinear(normalWS * 0.5 + 0.5);
                else if (_Probe > 0.5) color = albedo;
                return color;
            }

            float4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // 1. 底布用 UV0，绣线用 UV1。薄纱的绣花区域更不透明，裁剪阈值也更低。
                bool sheer = _Sheer > 0.5;
                float2 uv = input.uv.xy;
                float2 stitchUV = input.uv.zw;
                float4 silk = SAMPLE_TEXTURE2D_BIAS(_Silk, sampler_Silk, uv, -1);
                float4 embroidery = SAMPLE_TEXTURE2D(_Embroidery, sampler_Silk, stitchUV);
                float stitch = embroidery.a * _EmbroideryWeight;
                float coverage = sheer ? lerp(silk.a, 1, stitch) : silk.a;
                clip(coverage - (sheer ? 0.01 : 0.3333));

                // 2. 同一份刺绣覆盖率同时控制底色、法线、F0 和粗糙度，防止花纹与高光错位。
                float3 albedo = lerp(silk.rgb * _Tint.rgb, max(0.009, embroidery.rgb) * _ThreadTint.rgb, stitch);
                float4 masks;
                float3 normalTS = BuildSilkNormalTS(uv, stitchUV, stitch, sheer, masks);
                float3 normalWS = ToWorldNormal(input, normalTS, IS_FRONT_VFACE(facing, 1, -1));
                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float NdotV = saturate(dot(normalWS, viewWS));

                // 3. F0 是正视表面时的镜面反射率。这里直接使用两套镜面颜色贴图。
                float4 surface = SAMPLE_TEXTURE2D_BIAS(_Surface, sampler_Silk, uv, -1);
                float3 silkSpecular = SAMPLE_TEXTURE2D_BIAS(_Specular, sampler_Silk, uv, -1).rgb;
                float4 threadSpecular = SAMPLE_TEXTURE2D(_ThreadSpec, sampler_Silk, stitchUV);
                float3 f0 = lerp(silkSpecular, threadSpecular.rgb, stitch);
                float roughness = EvaluateSilkRoughness(uv, masks, sheer, stitch, surface.r, threadSpecular.a);

                // 4. 先算实时光照，再叠加原机位校准。将 _CaptureLight 设为 0 可单看实时部分。
                float3 color = ShadeSilk(albedo, normalWS, viewWS, NdotV, roughness, f0, silkSpecular, surface);
                color = ApplyStudioLighting(color, input, viewWS, _LightUV, _Depth, _CaptureLight);

                // 5. 掠射角时增大薄纱覆盖率。调试通道也沿用相同的透明混合。
                if (sheer)
                    coverage = _Opacity * saturate(coverage + _Grazing * (1 - NdotV) * (1 - NdotV));
                else
                    coverage = 1;

                color = InspectSilk(color, albedo, normalWS, stitch, roughness, masks, input.lightingUV.z);
                return float4(color, coverage);
            }
            ENDHLSL
        }
    }
}
