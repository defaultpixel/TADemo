Shader "Shediao/Portrait and Feathers"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Colour and opacity",2D)="white"{}
        [MainColor] _Tint("Tint", Color)=(1,1,1,1)
        _Cutoff("Coverage cutout",Range(0,1))=0.3333
        _Alpha("Blend coverage",Range(0,1))=0
        _Roughness("Roughness",Range(.06,1))=.48
        _Spec("Specular",Range(0,1))=.05
        _Hair("Strand mask",Range(0,1))=0
        _Skin("Skin scattering",Range(0,1))=0
        _Eye("Iris",Range(0,1))=0
        [NoScaleOffset] _Catchlight("Eye reflection",2D)="black"{}
        _LashCurve("Lash coverage (power, opacity)",Vector)=(0,1,0,0)
        [NoScaleOffset] _NormalMap("Feather normal RG",2D)="bump"{}
        _Relief("Normal strength",Range(0,1))=0
        [NoScaleOffset] _Irradiance("Baked light gain and depth",2D)="gray"{}
        _CaptureLight("Pose lighting",Range(0,1))=0
        [HideInInspector] _LightUV("Lightmap UV",Vector)=(1,1,0,0)
        [HideInInspector] _Depth("Depth decode",Vector)=(7,2,0.02,0.06)
        [HideInInspector] _Cull("Cull",Float)=0
        [HideInInspector] _Write("ZWrite",Float)=1
        [HideInInspector] _Src("SrcBlend",Float)=1
        [HideInInspector] _Dst("DstBlend",Float)=0
        [HideInInspector] _Probe("Probe",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Pass
        {
            Name "Portrait"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite [_Write] ZTest LEqual Cull [_Cull]
            Blend [_Src] [_Dst], One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "PortraitLighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Catchlight); SAMPLER(sampler_Catchlight);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _LightUV, _Depth, _LashCurve;
                float _Eye, _Cutoff, _Alpha, _Roughness, _Spec, _Hair, _Skin, _Relief, _CaptureLight, _Probe;
            CBUFFER_END
            float4 Frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float4 base = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv.xy, -0.95);
                if (_LashCurve.x > 0)
                    return float4(base.rgb * _Tint.rgb, pow(saturate(base.a), _LashCurve.x) * _LashCurve.y);
                clip(base.a - _Cutoff);
                float3 n = float3(0,0,1);
                if (_Relief > 0)
                    n = lerp(n,DecodeRG(SAMPLE_TEXTURE2D_BIAS(_NormalMap, sampler_NormalMap, i.uv.xy, -1).xy),_Relief);
                float3 N = WorldNormal(i,n,IS_FRONT_VFACE(facing,1,-1));
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light key = GetMainLight();
                float3 L = key.direction;
                float3 H = SafeNormalize(L + V);
                float nl = saturate(dot(N,L));
                float3 albedo = lerp(base.rgb,lerp(.52,1.18,base.r),_Hair) * _Tint.rgb;
                albedo = lerp(albedo,pow(max(albedo,0.0001),float3(.84,.74,.72)),_Skin);
                float3 glint = DirectLobe(_Spec.xxx,_Roughness,saturate(dot(N,H)),saturate(dot(N,V)),nl,saturate(dot(L,H)));
                float3 color = albedo * (0.77 + N.y * .14 + key.color * (nl / PI)) + glint * key.color;
                float wrap = saturate((dot(N,L) + .38) * .72464);
                float3 softSkin = albedo * (0.65 + key.color * (.8 * wrap / PI)) + .25 * glint * key.color;
                color = lerp(color,softSkin,_Skin);
                if (_Eye > 0)
                {
                    float2 q = (frac(i.uv.xy) - 0.5) * 3.703704;
                    float3 iris = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,saturate(q + .5)).rgb;
                    float2 reflected = TransformWorldToViewDir(reflect(-V, N)).xy * float2(.46,-.46) + .5;
                    float3 environment = SAMPLE_TEXTURE2D(_Catchlight,sampler_Catchlight,reflected).rgb;
                    float3 pigment = float3(.035,.025,.02) + float3(.573,1,.665) * iris;
                    color = lerp(pigment,float3(.57,.40,.35), smoothstep(.425,.49,length(q)));
                    color += environment * .27;
                }
                color = ApplyStudioLighting(color,i,V,_LightUV,_Depth,_CaptureLight);
                if (_Eye > 0)
                {
                    // Two corneal glints projected into iris UV, with parallax as the viewer moves.
                    float2 uv = frac(i.uv.xy) - .5;
                    uv -= TransformWorldToViewDir(V - i.referenceViewWS, false).xy * float2(.12,-.12);
                    float2 main = (uv - (i.uv.x < 0 ? float2(.043,-.023) : float2(.030,-.016))) / .018;
                    float2 rim = (uv - float2(-.017,-.022)) / .013;
                    float glint = (i.uv.x < 0 ? .34 : .39) * exp2(-dot(main,main));
                    color += _Eye * (glint + (i.uv.x < 0 ? 0 : .078) * exp2(-dot(rim,rim)));
                }
                if (_Probe > 3.5) color = (i.lightingUV.z - 7.0) * .5;
                else if (_Probe > 2.5) color = 1;
                else if (_Probe > 1.5) color = N * .5 + .5;
                else if (_Probe > .5) color = albedo;
                return float4(color,lerp(1,base.a,_Alpha) * _Tint.a);
            }
            ENDHLSL
        }
    }
}
