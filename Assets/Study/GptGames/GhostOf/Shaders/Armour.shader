Shader "GhostOf/Armour and Brocade"
{
    // 从 Fragment 看完整流程，再进入 BuildArmourSurface 和 StudioLight。阵羽织和金属甲片共用本文件。
    // 这是适用于 URP 的一次前向绘制。材质通道沿用截帧数据，灯光模型和校准步骤用于重建展示效果。
    Properties
    {
        [MainTexture] _BaseMap ("Base colour and opacity", 2D) = "white" {}
        [MainColor] [HDR] _Dye ("Dye", Color) = (1, 1, 1, 1)
        _Bump ("Encoded relief", 2D) = "gray" {}
        _Lustre ("Surface finish", 2D) = "gray" {}
        _Reflectance ("Specular level", 2D) = "gray" {}
        _Cavity ("Local occlusion", 2D) = "white" {}
        _Metal ("Metal and silk mask", 2D) = "black" {}
        _UVMain ("UV matrix", Vector) = (1, 0, 0, 1)
        [Header(Material response)]
        _NormalScale ("Relief", Range(0, 2)) = 1
        _Roughness ("Roughness", Range(.12, .95)) = .48
        _MetalStrength ("Metal response", Range(0, 1.5)) = 1
        _Sheen ("Grazing sheen", Range(0, 1)) = .07
        _Glint ("Specular", Range(0, 2.5)) = 1
        _Softness ("Diffuse wrap", Range(0, 1)) = 0
        _Cut ("Cutout threshold", Range(0, 1)) = 0
        _WeaveStrength ("Thread relief", Range(0, 2)) = 1
        _Pattern ("Thread contrast", Range(0, 2)) = 1
        [HDR] _MotifDye ("Pattern dye on weave A", Color) = (1, 1, 1, 1)
        [Header(Thread A)]
        _RegionA ("Mask A", 2D) = "black" {}
        _WeaveA ("Weave A", 2D) = "gray" {}
        _NormalA ("Thread relief A", 2D) = "gray" {}
        _FinishA ("Thread finish A", 2D) = "gray" {}
        _UVA ("Tile matrix A", Vector) = (1, 0, 0, 1)
        [Header(Thread B)]
        _RegionB ("Mask B", 2D) = "black" {}
        _WeaveB ("Weave B", 2D) = "gray" {}
        _NormalB ("Thread relief B", 2D) = "gray" {}
        _FinishB ("Thread finish B", 2D) = "gray" {}
        _UVB ("Tile matrix B", Vector) = (1, 0, 0, 1)
        [Header(Thread C)]
        _RegionC ("Mask C", 2D) = "black" {}
        _WeaveC ("Weave C", 2D) = "gray" {}
        _NormalC ("Thread relief C", 2D) = "gray" {}
        _FinishC ("Thread finish C", 2D) = "gray" {}
        _UVC ("Tile matrix C", Vector) = (1, 0, 0, 1)
        [Header(Studio)]
        [NoScaleOffset] _Studio ("Directional response by surface", 2D) = "black" {}
        _Environment ("Studio reflections", Range(0, 1.5)) = 1
        _Response ("Reference exposure and depth", 2D) = "black" {}
        _Transfer ("Reference influence", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HideInInspector] _Layers ("Detail count", Float) = 0
        [HideInInspector] _Packed ("Packed channels", Float) = 0
        [HideInInspector] _Part ("Section", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Armour"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "GosakuStudio.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Dye, _MotifDye, _UVMain, _UVA, _UVB, _UVC;
                float _NormalScale, _Roughness, _MetalStrength, _Sheen;
                float _Glint, _Softness, _Cut, _WeaveStrength;
                float _Pattern, _Transfer, _Layers, _Packed;
                float _Part, _Environment;
            CBUFFER_END

            // _BaseMap、_Response 和 READ 宏见 GosakuStudio.hlsl。
            TEXTURE2D(_Studio);
            SAMPLER(sampler_Studio);
            TEXTURE2D(_Bump);
            TEXTURE2D(_Lustre);
            TEXTURE2D(_Reflectance);
            TEXTURE2D(_Cavity);
            TEXTURE2D(_Metal);

            // 每层织纹使用一张区域遮罩和三张平铺图。遮罩用主 UV，其他三张用各层变换后的 UV。
            TEXTURE2D(_RegionA);
            TEXTURE2D(_WeaveA);
            TEXTURE2D(_NormalA);
            TEXTURE2D(_FinishA);
            TEXTURE2D(_RegionB);
            TEXTURE2D(_WeaveB);
            TEXTURE2D(_NormalB);
            TEXTURE2D(_FinishB);
            TEXTURE2D(_RegionC);
            TEXTURE2D(_WeaveC);
            TEXTURE2D(_NormalC);
            TEXTURE2D(_FinishC);

            struct Yarn
            {
                float brightness; // 织线灰度，0.5 保持原色
                float2 slope;     // 底布切线空间中的 XY / Z，0 表示平坦
                float finish;     // 对粗糙度的调制，0.5 不改变粗糙度
            };

            struct ArmourSurface
            {
                float3 albedoSRGB;
                float3 normalWS;
                float3 viewWS;
                float metallic;
                float specularLevel;
                float roughness;
                float cavity;
            };

            // 四个分量是 2×2 矩阵的两行，可以同时表达缩放和旋转。例如 (6,0,0,6) 平铺六次。
            float2 Tile(float2 uv, float4 rows)
            {
                return float2(dot(uv, rows.xy), dot(uv, rows.zw));
            }

            // 绣线灰度围绕 0.5 调制染色前的底图。亮底遇到暗纹时保留一部分底色，避免亮部发脏。
            float3 OverlayWeave(float3 baseColor, float3 detail)
            {
                float3 darken = 2 * baseColor * detail;
                float3 brighten = 1 - 2 * (1 - baseColor) * (1 - detail);
                float3 highlight = baseColor * 2 - 1;
                float3 protectedColor = lerp(darken, baseColor, highlight * highlight);
                return lerp(darken, lerp(protectedColor, brighten, step(0.5, detail)), step(0.5, baseColor));
            }

            void BlendYarn(inout Yarn yarn, float mask, float3 threadColor,
                           float2 encodedRG, float finish, float4 tile)
            {
                // 法线图跟随 UV 旋转后，还要将斜率转回底布坐标系。否则转了图案，高光却没有跟着转。
                float3 threadTS = UnpackRelief(encodedRG, 1);
                float2 slope = threadTS.xy / threadTS.z;
                float2 rotation = normalize(float2(tile.w, tile.y) + 1e-7);
                float2 rotatedSlope = float2(
                    dot(slope, float2(rotation.x, -rotation.y)),
                    dot(slope, rotation.yx));

                // 颜色只取三通道平均，花纹的染色在后面单独处理。新区域按遮罩覆盖前一层。
                yarn.brightness = lerp(yarn.brightness, dot(threadColor, 1.0 / 3.0), mask);
                yarn.slope = lerp(yarn.slope, rotatedSlope, mask);
                yarn.finish = lerp(yarn.finish, finish, mask);
            }

            // 有织纹的材质至少使用两层。独立返回 A 区遮罩供纹样染色。
            void SampleYarn(float2 uv, out float regionA, inout Yarn yarn)
            {
                float2 uvA = Tile(uv, _UVA);
                float2 uvB = Tile(uv, _UVB);
                regionA = READ(_RegionA, uv).r;
                BlendYarn(yarn, regionA,
                          READ(_WeaveA, uvA).rgb, READ(_NormalA, uvA).rg, READ(_FinishA, uvA).r, _UVA);
                BlendYarn(yarn, READ(_RegionB, uv).r,
                          READ(_WeaveB, uvB).rgb, READ(_NormalB, uvB).rg, READ(_FinishB, uvB).r, _UVB);

                if (_Layers > 2)
                {
                    float2 uvC = Tile(uv, _UVC);
                    BlendYarn(yarn, READ(_RegionC, uv).r,
                              READ(_WeaveC, uvC).rgb, READ(_NormalC, uvC).rg, READ(_FinishC, uvC).r, _UVC);
                }
            }

            // 重定向法线混合（RNM）。将细节方向旋转到主法线所在的局部平面，保留衣褶的朝向。
            // 当 slope 为零时，结果与归一化后的主法线一致。
            float3 LayerNormal(float3 baseTS, float2 slope)
            {
                float3 tiltedAxis = normalize(baseTS) + float3(0, 0, 1);
                float3 reflectedDetail = float3(-slope, 1);
                return normalize(tiltedAxis * dot(tiltedAxis, reflectedDetail) - reflectedDetail * tiltedAxis.z);
            }

            ArmourSurface BuildArmourSurface(PixelIn input, float2 uv, float3 baseColor, FRONT_FACE_TYPE front)
            {
                float4 relief = READ(_Bump, uv);
                float finish = READ(_Lustre, uv).r;
                float reflectance = READ(_Reflectance, uv).r;
                float cavity = READ(_Cavity, uv).r;
                float metal = READ(_Metal, uv).r;

                // 部分绳结、流苏和刀具将镜面强度打包在 B，粗糙度调制量打包在 A，RG 仍为法线。
                if (_Packed > 0.5)
                {
                    reflectance = relief.b;
                    finish = relief.a;
                }

                // 无织纹的部件保留中性值。开启后依次混合 A、B，再按材质决定是否使用 C。
                float regionA = 0;
                Yarn yarn;
                yarn.brightness = 0.5;
                yarn.slope = 0;
                yarn.finish = 0.5;
                if (_Layers > 0)
                    SampleYarn(uv, regionA, yarn);

                // 染色先匹配底图的编码空间。只有 A 区中红通道足够亮的部分才接受纹样染色。
                float3 dye = LinearToSRGB(max(_Dye.rgb, 0));
                float motifWeight = regionA * smoothstep(0.105, 0.315, baseColor.r);
                dye *= lerp(1.0, LinearToSRGB(max(_MotifDye.rgb, 0)), motifWeight);
                float threadTone = saturate(0.5 + (yarn.brightness - 0.5) * _Pattern);

                ArmourSurface surface;
                surface.albedoSRGB = OverlayWeave(baseColor, threadTone.xxx) * dye;
                float3 normalTS = LayerNormal(UnpackRelief(relief.rg, _NormalScale), yarn.slope * _WeaveStrength);
                surface.normalWS = FrameNormal(input, normalTS, IS_FRONT_VFACE(front, 1.0, -1.0));
                surface.viewWS = SafeNormalize(GetCameraPositionWS() - input.positionWS);

                // 调低 _WeaveStrength 只会压平细纹。粗糙度仍由主图与织线的 finish 各贡献一次。
                surface.roughness = clamp(_Roughness + (finish - 0.5) * 0.43 + (yarn.finish - 0.5) * 0.16, 0.13, 0.93);
                surface.metallic = saturate(metal * _MetalStrength);
                surface.specularLevel = reflectance;
                surface.cavity = cavity;
                return surface;
            }

            // 主光的镜面项。法线分布用 GGX 形式，可见性用 Schlick 近似，最后乘入包裹后的 NdotL。
            // 粗糙度越低，半程方向与法线接近时高光越集中。分母下限限制数值峰值。
            float3 DirectSpecular(float3 f0, float roughness, float NdotH, float NdotV, float NdotL, float VdotH,
                                  float3 keyColor, float keyVisibility)
            {
                float3 fresnel = f0 + (1 - f0) * Pow4(1 - VdotH) * (1 - VdotH);
                float alpha = roughness * roughness;
                float alphaSquared = alpha * alpha;
                float denominator = NdotH * NdotH * (alphaSquared - 1) + 1;
                float distribution = alphaSquared / max(0.0003, PI * denominator * denominator);
                float k = (roughness + 1) * (roughness + 1) * 0.125;
                float visibility = 0.25 / max(0.01, lerp(NdotV, 1, k) * lerp(NdotL, 1, k));
                return distribution * visibility * fresnel * NdotL * keyColor * keyVisibility;
            }

            // 两条模拟柔光箱的亮带让黄铜边沿和漆甲能读出形状。粗糙度升高时指数变小，亮带变宽。
            float3 StudioStrips(float3 reflectionWS, float3 f0, float NdotV, float roughness, float localVisibility)
            {
                float warm = pow(saturate(dot(reflectionWS, normalize(float3(-0.86, 0.46, -0.20)))),
                                 lerp(58, 3, roughness));
                float cool = pow(saturate(dot(reflectionWS, normalize(float3(0.74, 0.59, -0.45)))),
                                 lerp(76, 4, roughness));
                float3 studio = lerp(float3(0.035, 0.031, 0.026), float3(0.56, 0.6, 0.67),
                                     saturate(reflectionWS.y * 0.85 + 0.28));
                studio += warm * float3(2.3, 2.1, 1.8) + cool * float3(1.55, 1.65, 1.83);
                return studio * (f0 + (0.65 - f0) * Pow4(1 - NdotV) * (1 - roughness))
                     * (1 - 0.73 * roughness) * localVisibility;
            }

            // 在这里把编码过的颜色转到线性空间做光照。返回前压缩亮部，再编码供后续合成使用。
            float3 StudioLight(ArmourSurface surface, float3 tangentWS, float4 visibility)
            {
                float3 normalWS = surface.normalWS;
                float3 viewWS = surface.viewWS;
                float3 lightWS = LightDirection();
                float3 keyColor = LampColour();
                float3 halfWS = SafeNormalize(lightWS + viewWS);
                // 偏置让明暗交界向背光侧延伸，_Softness 控制包裹范围。
                float NdotL = saturate((dot(normalWS, lightWS) + 0.17 + _Softness * 0.32) / (1.17 + _Softness * 0.32));
                float NdotV = saturate(dot(normalWS, viewWS));
                float NdotH = saturate(dot(normalWS, halfWS));
                float VdotH = saturate(dot(halfWS, viewWS));
                float3 baseLinear = SRGBToLinear(saturate(surface.albedoSRGB));
                float exposure = _GosakuStudio > 0.5 ? _GosakuControl.x : 1;

                // 顶点色记录原姿势的几何可见度，越亮越通透。cavity 描述贴图上的小凹陷。
                // R、G 混合控制环境光与反射，B 影响天空光，A 是烘焙时朝向参考主光的可见度。
                float ambientVisibility = saturate(0.57 * visibility.r + 0.43 * visibility.g);
                float localVisibility = lerp(0.23, 1, surface.cavity) * lerp(0.19, 1, ambientVisibility);
                float skyWeight = saturate(normalWS.y * 0.5 + 0.5);
                float3 ambient = lerp(float3(0.25, 0.215, 0.2), float3(0.61, 0.66, 0.73), skyWeight);
                ambient = ambient * localVisibility * (0.78 + 0.22 * visibility.b);
                float keyVisibility = lerp(0.14, 1, visibility.a) * lerp(0.35, 1, surface.cavity);
                float3 irradiance = ambient + keyColor * (1.25 * NdotL * keyVisibility);

                // 非金属用标量反射率，金属让底色参与镜面反射。此处保留少量金属漫反射以匹配原帧。
                float3 reflectionWS = reflect(-viewWS, normalWS);
                float3 f0 = lerp(0.018 + 0.105 * surface.specularLevel * surface.specularLevel,
                                 baseLinear, surface.metallic);
                float3 direct = DirectSpecular(f0, surface.roughness, NdotH, NdotV, NdotL, VdotH, keyColor, keyVisibility);
                float3 environment = StudioStrips(reflectionWS, f0, NdotV, surface.roughness, localVisibility);

                // 绒光包含顺着纤维方向变化的亮度与视角越斜越亮的轮廓。它独立于镜面倍率 _Glint。
                float fiber = pow(saturate(1 - abs(dot(tangentWS, halfWS))), 3);
                float grazing = Pow4(1 - NdotV);
                float3 fuzz = (0.22 + sqrt(baseLinear)) * _Sheen * (0.058 * fiber + 0.31 * grazing) * localVisibility;
                float3 result = baseLinear * (1 - 0.78 * surface.metallic) * irradiance
                              + (direct + environment) * _Glint + fuzz;
                result *= exposure;
                return LinearToSRGB(saturate(result / (1 + max(result - 0.64, 0) * 0.7)));
            }

            // 128×2048 的方向响应图。每个部件占一行 64×64 的双格，左边为非金属，右边为金属。
            // 它按世界法线查表，转身后仍生效。固定视角的曝光校准则在 FinishSurface 中单独处理。
            float3 StudioGainStops(float3 normalWS, float metallic)
            {
                float2 projected = clamp(normalWS.xy * rsqrt(max(1, 1 - normalWS.z)), -1, 1);
                float2 texel = (projected * 0.5 + 0.5) * 59 + 2.5;
                float2 uv = float2(texel.x / 128, (texel.y + (_Part - 1) * 64) / 2048);
                float3 dielectric = SAMPLE_TEXTURE2D_LOD(_Studio, sampler_Studio, uv, 0).rgb;
                float3 conductor = SAMPLE_TEXTURE2D_LOD(_Studio, sampler_Studio, uv + float2(0.5, 0), 0).rgb;
                return lerp(dielectric, conductor, metallic) * _Environment;
            }

            float4 Fragment(PixelIn input, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // 1. 主 UV 决定大图案的位置和轮廓。调试视图也遵守同一套裁剪。
                float2 uv = Tile(input.uv, _UVMain);
                float4 baseSample = READ(_BaseMap, uv);
                clip(baseSample.a - _Cut);

                // 2. 织物分区直接显示原始遮罩。紫色表示 A、C 同时存在，实际着色仍按顺序混合。
                if (_GosakuStudio > 0.5 && _GosakuMode > 7.5)
                {
                    if (_Layers < 1)
                        return float4(0.10, 0.12, 0.15, 1);
                    return float4(READ(_RegionA, uv).r, READ(_RegionB, uv).r,
                                  _Layers > 2 ? READ(_RegionC, uv).r : 0, 1);
                }

                // 3. 织纹、染色、切线法线与镜面参数都在 BuildArmourSurface 中合并。
                ArmourSurface surface = BuildArmourSurface(input, uv, baseSample.rgb, front);
                float3 lit = StudioLight(surface, normalize(input.tangentWS.xyz), input.occlusion);

                // 4. 方向响应以档数存储。先转换成乘数，再由公共函数选择实时、校准或分通道输出。
                // 先给暗部加偏置，乘完增益后再扣回。生成方向响应图时使用相同的偏置。
                float3 lifted = lit + 0.025;
                float3 gainStops = StudioGainStops(surface.normalWS, surface.metallic);
                lit = clamp(lifted * exp2(gainStops) - 0.025, 0, 1);
                float3 channels = float3(surface.metallic, surface.roughness, surface.cavity);
                return FinishSurface(input, lit, surface.albedoSRGB, surface.normalWS, channels, _Transfer, _Part);
            }
            ENDHLSL
        }
    }
}
