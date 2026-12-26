Shader "Shoal/Patina"
{
    Properties
    {
        _RoughnessScale("Roughness Scale", Float) = 1.0
        _IsBuoyancy("Buoyancy Mode (0=Static, 1=Boat, 2=Buoy)", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 300
        Cull Off

        Pass
        {
            Name "ShoalPatinaForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShoalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RoughnessScale;
                float _IsBuoyancy;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_IsBuoyancy > 0.5)
                {
                    float3 restUE = UnityToUEMeters(posWS);
                    float t = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                    float amp = clamp(_ShoalWaveHeight, 0.0, 1.85);
                    float isBuoy = _IsBuoyancy > 1.5 ? 1.0 : 0.0;
                    float3 offsetUE = ShoalBuoyancyOffsetUE(restUE, t, amp, isBuoy);
                    posWS += UEToUnityMeters(offsetUE);
                }

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.color = input.color;
                return output;
            }

            float4 Frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 N = normalize(input.normalWS);
                if (!isFrontFace) N = -N;
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 posUE = UnityToUEMeters(input.positionWS);
                float kind = input.color.a;

                float3 pigment = ShoalPatinaPigment(input.color.rgb, kind, posUE);
                float roughness = (abs(kind * 255.0 - 3.0) < 0.5 ? 0.26 : 0.78) * _RoughnessScale;
                roughness = clamp(roughness, 0.06, 1.0);

                // BRDF 评估（主光 + 阴影 + 钠灯点光）
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS, false);
                Light mainLight = GetMainLight(shadowCoord, true, false);
                float NoL = saturate(dot(N, mainLight.direction));
                float3 H = normalize(mainLight.direction + V);
                float NoH = saturate(dot(N, H));
                float a = roughness * roughness;
                float a2 = a * a;
                float denom = NoH * NoH * (a2 - 1.0) + 1.0;
                float D = a2 / max(PI * denom * denom, 1e-5);
                float spec = D * 0.04 * 0.25;
                float3 lit = (pigment / PI + spec) * mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation * NoL);

#if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                LIGHT_LOOP_BEGIN(count)
                    Light addL = GetAdditionalLight(lightIndex, input.positionWS);
                    float aNoL = saturate(dot(N, addL.direction));
                    float3 aH = normalize(addL.direction + V);
                    float aNoH = saturate(dot(N, aH));
                    float aDenom = aNoH * aNoH * (a2 - 1.0) + 1.0;
                    float aD = a2 / max(PI * aDenom * aDenom, 1e-5);
                    lit += (pigment / PI + aD * 0.01) * addL.color * (addL.distanceAttenuation * aNoL);
                LIGHT_LOOP_END
#endif

                float3 emissive = ShoalPatinaEmissive(pigment, kind, posUE);
                float3 col = lit + emissive;
                col = MixFog(col, input.fogFactor);
                return float4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "ShoalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RoughnessScale;
                float _IsBuoyancy;
            CBUFFER_END

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attr { float4 posOS : POSITION; float3 nOS : NORMAL; };
            struct Vary { float4 posCS : SV_POSITION; };

            Vary ShadowVert(Attr i)
            {
                Vary o;
                float3 posWS = TransformObjectToWorld(i.posOS.xyz);
                if (_IsBuoyancy > 0.5)
                {
                    float3 restUE = UnityToUEMeters(posWS);
                    float t = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                    float amp = clamp(_ShoalWaveHeight, 0.0, 1.85);
                    float isBuoy = _IsBuoyancy > 1.5 ? 1.0 : 0.0;
                    posWS += UEToUnityMeters(ShoalBuoyancyOffsetUE(restUE, t, amp, isBuoy));
                }
                float3 nWS = TransformObjectToWorldNormal(i.nOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lDir = normalize(_LightPosition - posWS);
                #else
                    float3 lDir = _LightDirection;
                #endif
                posWS = ApplyShadowBias(posWS, nWS, lDir);
                o.posCS = TransformWorldToHClip(posWS);
                #if UNITY_REVERSED_Z
                    o.posCS.z = min(o.posCS.z, o.posCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    o.posCS.z = max(o.posCS.z, o.posCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 ShadowFrag(Vary i) : SV_Target { return 0; }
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
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShoalCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RoughnessScale;
                float _IsBuoyancy;
            CBUFFER_END

            struct Attr { float4 posOS : POSITION; };
            struct Vary { float4 posCS : SV_POSITION; };

            Vary DepthVert(Attr i)
            {
                Vary o;
                float3 posWS = TransformObjectToWorld(i.posOS.xyz);
                if (_IsBuoyancy > 0.5)
                {
                    float3 restUE = UnityToUEMeters(posWS);
                    float t = (_ShoalTime > 0.0001 ? _ShoalTime : _Time.y) * clamp(_ShoalSeaSpeed, 0.0, 3.0);
                    float amp = clamp(_ShoalWaveHeight, 0.0, 1.85);
                    float isBuoy = _IsBuoyancy > 1.5 ? 1.0 : 0.0;
                    posWS += UEToUnityMeters(ShoalBuoyancyOffsetUE(restUE, t, amp, isBuoy));
                }
                o.posCS = TransformWorldToHClip(posWS);
                return o;
            }
            half4 DepthFrag(Vary i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
