Shader "Shediao/Embroidered Silk"
{
    Properties
    {
        [Header(Silk  UV0)]
        [MainTexture][NoScaleOffset] _Silk("Base colour and coverage",2D)="white"{}
        [MainColor] _Tint("Silk tint",Color)=(1,1,1,1)
        [NoScaleOffset] _SilkNormal("Tangent normal RG",2D)="bump"{}
        [NoScaleOffset] _Surface("Roughness and reflection mask",2D)="white"{}
        [NoScaleOffset] _Specular("Specular colour",2D)="black"{}
        [NoScaleOffset] _Regions("Weave regions RGB and inverse A",2D)="black"{}
        [Header(Embroidery  UV1)]
        [NoScaleOffset] _Embroidery("Colour and thread coverage",2D)="black"{}
        [NoScaleOffset] _ThreadNormal("Thread normal RG",2D)="bump"{}
        [NoScaleOffset] _ThreadSpec("Specular and roughness A",2D)="black"{}
        _ThreadTint("Thread tint",Color)=(1,1,1,1)
        _EmbroideryWeight("Embroidery",Range(0,1))=1
        [Header(Weave and studio reflection)]
        [NoScaleOffset] _Fabrics("Weave normals and RGBM reflection",2DArray)=""{}
        _Weave("Weave normals",Range(0,2))=1
        _NormalScale("Relief",Range(0,2))=1
        _Roughness("Roughness offset",Range(-0.5,0.5))=0
        _Lustre("Silk lustre",Range(0,2))=1
        _Reflection("Studio reflection",Range(0,2))=1
        [Header(Drapery)]
        [Toggle] _Sheer("Translucent silk",Float)=0
        _Opacity("Gauze opacity",Range(0,1))=1
        _Grazing("Grazing coverage",Range(0,1))=1
        [Header(Lighting)]
        [NoScaleOffset] _Irradiance("Baked light gain and depth",2D)="gray"{}
        _CaptureLight("Pose lighting",Range(0,1))=0
        [HideInInspector] _LightUV("Lightmap UV",Vector)=(1,1,0,0)
        [HideInInspector] _Depth("Depth decode",Vector)=(7,2,0.02,0.06)
        [HideInInspector] _Cull("Cull",Float)=0
        [HideInInspector] _Src("SrcBlend",Float)=1
        [HideInInspector] _Dst("DstBlend",Float)=0
        [HideInInspector] _Probe("Probe",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Pass
        {
            Name "Silk"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On ZTest LEqual Cull [_Cull]
            Blend [_Src] [_Dst], One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "PortraitLighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Silk);         SAMPLER(sampler_Silk);
            TEXTURE2D(_SilkNormal);   TEXTURE2D(_Surface);
            TEXTURE2D(_Specular);     TEXTURE2D(_Regions);
            TEXTURE2D(_Embroidery);   TEXTURE2D(_ThreadNormal);
            TEXTURE2D(_ThreadSpec);
            TEXTURE2D_ARRAY(_Fabrics); SAMPLER(sampler_Fabrics);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _ThreadTint, _LightUV, _Depth;
                float _EmbroideryWeight, _Weave, _NormalScale, _Roughness;
                float _Lustre, _Reflection, _Sheer, _Opacity, _Grazing, _CaptureLight, _Probe;
            CBUFFER_END

            float3 CombineNormals(float3 a, float3 b)
            {
                return normalize(float3(a.xy + b.xy, a.z * b.z));
            }

            // The masks overlap. Later regions take precedence over all earlier regions.
            float4 Separate(float4 a)
            {
                return saturate(float4(a.x-a.y-a.z-a.w, a.y-a.z-a.w, a.z-a.w, a.w));
            }

            float4 Fabric(float2 uv, float index)
            {
                return SAMPLE_TEXTURE2D_ARRAY(_Fabrics, sampler_Fabrics, uv, index);
            }

            float3 Reflection(float2 matUV, float nv, float roughness, float3 specular)
            {
                // Original array layer 178. The alpha channel is the RGBM multiplier.
                float4 rgbm = SAMPLE_TEXTURE2D_ARRAY_LOD(_Fabrics,sampler_LinearClamp,matUV,11,roughness*8);
                float4 r = roughness * float4(-1,-0.0275,-0.572,0.022) + float4(1,0.0425,1.04,-0.04);
                float a004 = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y;
                float2 ab = float2(-1.04,1.04) * a004 + r.zw;
                float3 envBRDF = specular * ab.x + saturate(specular.g * 50.0) * ab.y;
                return rgbm.rgb * (16 * rgbm.a * 0.682292) * envBRDF;
            }

            float4 Frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                bool thin = _Sheer > 0.5;
                float2 uv = i.uv.xy, stitchUV = i.uv.zw;
                float4 base = SAMPLE_TEXTURE2D_BIAS(_Silk,sampler_Silk,uv,-1);
                float4 embroidery = SAMPLE_TEXTURE2D(_Embroidery,sampler_Silk,stitchUV);
                float stitch = embroidery.a * _EmbroideryWeight;
                float coverage = thin ? lerp(base.a,1,stitch) : base.a;
                clip(coverage - (thin ? 0.01 : 0.3333));
                float3 albedo = lerp(base.rgb * _Tint.rgb, max(0.009,embroidery.rgb) * _ThreadTint.rgb,stitch);
                float3 silkN = DecodeRG(SAMPLE_TEXTURE2D_BIAS(_SilkNormal,sampler_Silk,uv,-1).rg);
                float3 threadN = DecodeRG(SAMPLE_TEXTURE2D(_ThreadNormal,sampler_Silk,stitchUV).rg);
                float3 n = normalize(lerp(silkN,CombineNormals(silkN,threadN),stitch));
                float4 masks = SAMPLE_TEXTURE2D(_Regions,sampler_Silk,uv);
                masks.w = 1 - masks.w;

                // Compact indices 0..3 correspond to the original 144, 138, 145 and 166.
                float4 d0 = Fabric(uv * (thin ? 30 : 50),thin ? 2 : 0);
                float4 d1 = Fabric(uv * (thin ? 3 : 30),1);
                float4 d2 = Fabric(uv * (thin ? 50 : 20),thin ? 2 : 0);
                float4 d3 = Fabric(uv * (thin ? 12 : 20),thin ? 3 : 0);
                float3 detail = lerp(float3(0,0,1),DecodeRG(d0.rg),masks.x);
                detail = lerp(detail, DecodeRG(d1.rg),masks.y);
                detail = lerp(detail, DecodeRG(d2.rg),masks.z);
                detail = normalize(lerp(detail,DecodeRG(d3.rg),masks.w));
                float4 nw = Separate(masks * float4(d0.a,d1.a,d2.a,d3.a));
                float4 normalStrength = thin ? float4(.6,2,.8,.8) : float4(.65,5,.3,.25);
                float weight = saturate(saturate(dot(nw,normalStrength)) - stitch);
                n = normalize(lerp(n, CombineNormals(n,detail), weight * _Weave));
                n.xy *= _NormalScale;
                float3 N = WorldNormal(i, n, IS_FRONT_VFACE(facing,1,-1));
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float nv = saturate(dot(N,V));

                float4 surface = SAMPLE_TEXTURE2D_BIAS(_Surface,sampler_Silk,uv,-1);
                float3 spec = SAMPLE_TEXTURE2D_BIAS(_Specular,sampler_Silk,uv,-1).rgb;
                float4 threadSpec = SAMPLE_TEXTURE2D(_ThreadSpec,sampler_Silk,stitchUV);
                float3 f0 = lerp(spec,threadSpec.rgb,stitch);
                float roughness = lerp(surface.r,threadSpec.a,stitch);
                float4 ra;
                ra.x = Fabric(uv * (thin ? 12 : 20),thin ? 8 : 4).a;
                ra.y = Fabric(uv * (thin ? 5 : 30),thin ? 9 : 5).a;
                ra.z = Fabric(uv * (thin ? 8 : 12),thin ? 9 : 6).a;
                ra.w = Fabric(uv * (thin ? 40 : 60) + (thin ? 0 : 0.1905),thin ? 10 : 7).a;
                float4 rw = Separate(masks * ra);
                float4 regionR = thin ? float4(.65,.37,.35,.05) : float4(.15,.65,.4,.35);
                float4 pattern = thin ? float4(masks.x*(1-rw.x),rw.yzw) : float4(rw.x,masks.yzw*(1-rw.yzw));
                roughness = lerp(roughness,dot(pattern,float4(1,1,1,1)),dot(masks,regionR)*(1-stitch));
                roughness = clamp(roughness + _Roughness, .04, 1);
                float2 matUV = TransformWorldToViewDir(N).xy * float2(0.5,-0.5) + 0.5;
                float3 bounce = Reflection(matUV,nv,saturate(surface.r + _Roughness),spec) * surface.b;
                bounce += Reflection(matUV,nv,roughness,f0);

                Light key = GetMainLight();
                float3 L = key.direction;
                float3 H = SafeNormalize(L + V);
                float nl = saturate(dot(N,L));
                float3 direct = DirectLobe(f0,roughness,saturate(dot(N,H)),nv,nl,saturate(dot(L,H)));
                float3 diffuse = albedo * (float3(.413,.413,.365) + N.y * .085 + key.color * (.88 * nl / PI));
                float3 color = diffuse + _Lustre * (0.88 * _Reflection * bounce + 0.8 * direct * key.color);
                color = ApplyStudioLighting(color, i, V, _LightUV, _Depth, _CaptureLight);
                if (thin) coverage = _Opacity * saturate(coverage + _Grazing * (1-nv)*(1-nv));
                else coverage = 1;

                // Numeric channels are encoded for direct display. Base colour is already linear.
                if (_Probe > 6.5)
                {
                    float4 regions = Separate(masks);
                    float3 palette = regions.x * float3(.24,.83,.74) + regions.y * float3(1,.72,.27)
                                   + regions.z * float3(.75,.49,.96) + regions.w * float3(1,.4,.43);
                    color = SRGBToLinear(saturate(palette));
                }
                else if (_Probe > 5.5) color = SRGBToLinear(roughness.xxx);
                else if (_Probe > 4.5) color = SRGBToLinear(stitch.xxx);
                else if (_Probe > 3.5) color = (i.lightingUV.z - 7.0) * .5;
                else if (_Probe > 2.5) color = 1;
                else if (_Probe > 1.5) color = SRGBToLinear(N * .5 + .5);
                else if (_Probe > 0.5) color = albedo;
                return float4(color,coverage);
            }
            ENDHLSL
        }
    }
}
