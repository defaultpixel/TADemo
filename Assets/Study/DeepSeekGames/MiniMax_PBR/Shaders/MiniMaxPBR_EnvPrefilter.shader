Shader "MiniMax/PBR/EnvPrefilter"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "EnvPrefilter"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "MiniMaxPBR_BRDF.hlsl"
            #include "MiniMaxPBR_EnvCommon.hlsl"

            int _FaceIndex;
            float _PerceptualRoughness; // 该 mip 对应的感知粗糙度
            int _SampleCount;
            float _SourceSize;          // 源立方体贴图每面边长
            TEXTURECUBE(_SourceCube);
            SAMPLER(sampler_SourceCube);

            MiniMaxPBREnvVaryings Vert(uint vertexID : SV_VertexID)
            {
                return MiniMaxPBR_EnvFullscreenVertex(vertexID);
            }

            // [F] "Precomputing L for image-based lighting" / Karis 2013 / Filament cmgen：
            //   LD(n, α) = Σ NoL·L(l_i) / Σ NoL        （预滤波假设 v = n，可见性项已折入 DFG）
            // 采样方向按 GGX 法线分布做重要性采样（[FS] importanceSamplingNdfDggx），
            // 使用无 fp16 钳位的 float32 D_GGX_Full 计算 ipdf 与 source mip（Krivanek 2014，K = 4）。
            float3 Prefilter(float3 N, float perceptualRoughness)
            {
                float roughness = perceptualRoughness * perceptualRoughness; // α
                float3 t, b;
                MiniMaxPBR_OrthonormalBasis(N, t, b);

                float omegaP = 4.0 * PI / (6.0 * _SourceSize * _SourceSize); // 源贴图纹素立体角
                uint sampleCount = (uint)max(_SampleCount, 1);
                float invSampleCount = 1.0 / float(sampleCount);

                float3 LD = float3(0.0, 0.0, 0.0);
                float weightSum = 0.0;

                for (uint i = 0u; i < sampleCount; i++)
                {
                    float2 u = MiniMaxPBR_Hammersley(i, sampleCount);

                    float a2 = roughness * roughness;
                    float phi = 2.0 * PI * u.x;
                    float cosTheta2 = (1.0 - u.y) / (1.0 + (a2 - 1.0) * u.y);
                    float cosTheta = sqrt(max(cosTheta2, 0.0));
                    float sinTheta = sqrt(max(0.0, 1.0 - cosTheta2));
                    float3 H = normalize(t * (cos(phi) * sinTheta) + b * (sin(phi) * sinTheta) + N * cosTheta);

                    float3 L = 2.0 * dot(N, H) * H - N;
                    float NoL = dot(N, L);
                    if (NoL > 0.0)
                    {
                        float NoH = max(dot(N, H), 1e-6);
                        float VoH = saturate(dot(N, H));
                        float D = MiniMaxPBR_D_GGX_Full(roughness, NoH);
                        float ipdf = 4.0 * VoH / max(D * NoH, 1e-12);
                        float omegaS = invSampleCount * ipdf;
                        float mipLevel = 0.5 * log2(max(4.0 * omegaS / omegaP, 1e-8));

                        float3 c = SAMPLE_TEXTURECUBE_LOD(_SourceCube, sampler_SourceCube, L, mipLevel).rgb;
                        LD += c * NoL;
                        weightSum += NoL;
                    }
                }
                return LD / max(weightSum, 1e-6);
            }

            float4 Frag(MiniMaxPBREnvVaryings input) : SV_Target
            {
                float3 N = MiniMaxPBR_CubeFaceDirection(_FaceIndex, input.uv);
                float3 color;
                if (_PerceptualRoughness <= 0.0)
                {
                    // 粗糙度 0 的 mip：直接拷贝源贴图
                    color = SAMPLE_TEXTURECUBE_LOD(_SourceCube, sampler_SourceCube, N, 0.0).rgb;
                }
                else
                {
                    color = Prefilter(N, _PerceptualRoughness);
                }
                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
