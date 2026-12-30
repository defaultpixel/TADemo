Shader "Shediao/Portrait and Feathers"
{
    // 脸部、头发、眼睛、配饰和鹤羽共享的简化着色。对照 Brocade 可看出共用的法线与高光计算。
    // 同一网格可由不同材质分次绘制，透明度、深度写入和剔除由材质决定。
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Colour and opacity", 2D) = "white" {}
        [MainColor] _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Coverage cutout", Range(0, 1)) = 0.3333
        _Alpha ("Blend coverage", Range(0, 1)) = 0
        _Roughness ("Roughness", Range(.06, 1)) = .48
        _Spec ("Specular", Range(0, 1)) = .05
        _Hair ("Strand mask", Range(0, 1)) = 0
        _Skin ("Skin scattering", Range(0, 1)) = 0
        _Eye ("Iris", Range(0, 1)) = 0
        [NoScaleOffset] _Catchlight ("Eye reflection", 2D) = "black" {}
        _LashCurve ("Lash coverage (power, opacity)", Vector) = (0, 1, 0, 0)
        [NoScaleOffset] _NormalMap ("Feather normal RG", 2D) = "bump" {}
        _Relief ("Normal strength", Range(0, 1)) = 0
        [NoScaleOffset] _Irradiance ("Baked light gain and depth", 2D) = "gray" {}
        _CaptureLight ("Pose lighting", Range(0, 1)) = 0
        [HideInInspector] _LightUV ("Lightmap UV", Vector) = (1, 1, 0, 0)
        [HideInInspector] _Depth ("Depth decode", Vector) = (7, 2, 0.02, 0.06)
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _Write ("ZWrite", Float) = 1
        [HideInInspector] _Src ("SrcBlend", Float) = 1
        [HideInInspector] _Dst ("DstBlend", Float) = 0
        [HideInInspector] _Probe ("Probe", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Pass
        {
            Name "Portrait"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite [_Write]
            ZTest LEqual
            Cull [_Cull]
            Blend [_Src] [_Dst], One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "PortraitLighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Catchlight);
            SAMPLER(sampler_Catchlight);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _LightUV, _Depth, _LashCurve;
                float _Eye, _Cutoff, _Alpha, _Roughness, _Spec, _Hair, _Skin, _Relief, _CaptureLight, _Probe;
            CBUFFER_END

            // 头发使用底图 R 调制明暗。皮肤用逐通道幂曲线提亮暗部，随后配合包裹光照。
            float3 PortraitAlbedo(float3 baseColor)
            {
                float3 albedo = lerp(baseColor, lerp(0.52, 1.18, baseColor.r), _Hair) * _Tint.rgb;
                return lerp(albedo, pow(max(albedo, 0.0001), float3(0.84, 0.74, 0.72)), _Skin);
            }

            float3 ShadePortrait(float3 albedo, float3 normalWS, float3 viewWS)
            {
                Light key = GetMainLight();
                float3 lightWS = key.direction;
                float3 halfWS = SafeNormalize(lightWS + viewWS);
                float NdotL = saturate(dot(normalWS, lightWS));
                float3 glint = EvaluateDirectSpecular(
                    _Spec.xxx, _Roughness, saturate(dot(normalWS, halfWS)),
                    saturate(dot(normalWS, viewWS)), NdotL, saturate(dot(lightWS, halfWS)));

                float3 lit = albedo * (0.77 + normalWS.y * 0.14 + key.color * (NdotL / PI)) + glint * key.color;

                // N·L 略小于零时仍有少量光照，柔化面部明暗交界。这里只近似皮肤散射。
                float wrap = saturate((dot(normalWS, lightWS) + 0.38) * 0.72464);
                float3 softSkin = albedo * (0.65 + key.color * (0.8 * wrap / PI)) + 0.25 * glint * key.color;
                return lerp(lit, softSkin, _Skin);
            }

            // 虹膜的底色和环境倒影参与机位校准，细小的角膜亮点单独叠在校准之后。
            float3 ShadeIris(float2 uv, float3 normalWS, float3 viewWS)
            {
                float2 irisUV = (frac(uv) - 0.5) * 3.703704;
                float3 iris = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(irisUV + 0.5)).rgb;
                float2 reflectionUV = TransformWorldToViewDir(reflect(-viewWS, normalWS)).xy * float2(0.46, -0.46) + 0.5;
                float3 environment = SAMPLE_TEXTURE2D(_Catchlight, sampler_Catchlight, reflectionUV).rgb;
                float3 pigment = float3(0.035, 0.025, 0.02) + float3(0.573, 1, 0.665) * iris;
                float3 color = lerp(pigment, float3(0.57, 0.40, 0.35), smoothstep(0.425, 0.49, length(irisUV)));
                return color + environment * 0.27;
            }

            float CornealGlint(float2 uv, float3 viewWS, float3 referenceViewWS)
            {
                // UV.x 的符号区分两眼。观察方向相对参考机位的偏移产生亮点视差。
                float2 centered = frac(uv) - 0.5;
                centered -= TransformWorldToViewDir(viewWS - referenceViewWS, false).xy * float2(0.12, -0.12);
                bool negativeU = uv.x < 0;
                float2 primary = (centered - (negativeU ? float2(0.043, -0.023) : float2(0.030, -0.016))) / 0.018;
                float2 rim = (centered - float2(-0.017, -0.022)) / 0.013;
                float highlight = (negativeU ? 0.34 : 0.39) * exp2(-dot(primary, primary));
                return highlight + (negativeU ? 0 : 0.078) * exp2(-dot(rim, rim));
            }

            float4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float2 uv = input.uv.xy;
                float4 baseSample = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, uv, -0.95);

                // 睫毛用曲线保留细丝半透明边缘，跳过后续的硬裁剪。
                if (_LashCurve.x > 0)
                    return float4(baseSample.rgb * _Tint.rgb, pow(saturate(baseSample.a), _LashCurve.x) * _LashCurve.y);
                clip(baseSample.a - _Cutoff);

                float3 normalTS = float3(0, 0, 1);
                if (_Relief > 0)
                {
                    float2 packedRG = SAMPLE_TEXTURE2D_BIAS(_NormalMap, sampler_NormalMap, uv, -1).xy;
                    normalTS = lerp(normalTS, DecodeNormalRG(packedRG), _Relief);
                }

                float3 normalWS = ToWorldNormal(input, normalTS, IS_FRONT_VFACE(facing, 1, -1));
                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 albedo = PortraitAlbedo(baseSample.rgb);
                float3 color = ShadePortrait(albedo, normalWS, viewWS);
                if (_Eye > 0)
                    color = ShadeIris(uv, normalWS, viewWS);

                color = ApplyStudioLighting(color, input, viewWS, _LightUV, _Depth, _CaptureLight);
                if (_Eye > 0)
                    color += _Eye * CornealGlint(uv, viewWS, input.referenceViewWS);

                // 内部校准输出按顺序对应参考深度、覆盖、法线和底色。
                if      (_Probe > 3.5) color = (input.lightingUV.z - 7.0) * 0.5;
                else if (_Probe > 2.5) color = 1;
                else if (_Probe > 1.5) color = normalWS * 0.5 + 0.5;
                else if (_Probe > 0.5) color = albedo;
                return float4(color, lerp(1, baseSample.a, _Alpha) * _Tint.a);
            }
            ENDHLSL
        }
    }
}
