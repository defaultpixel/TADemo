Shader "MiniMax/PBR/EnvCapture"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "EnvCapture"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "MiniMaxPBR_EnvCommon.hlsl"

            int _FaceIndex;      // 0..5 = +X −X +Y −Y +Z −Z
            int _OutputMode;     // 0 = 立方体贴图的一个面；1 = 等距柱状图（球谐读回用）
            int _SourceMode;     // 与 MiniMaxPBREnvSource 一致：0 = 摄影棚天空；1 = 白色熔炉；2 = 自定义立方体贴图
            float _SourceIntensity;
            TEXTURECUBE(_SourceCube);
            SAMPLER(sampler_SourceCube);

            MiniMaxPBREnvVaryings Vert(uint vertexID : SV_VertexID)
            {
                return MiniMaxPBR_EnvFullscreenVertex(vertexID);
            }

            float4 Frag(MiniMaxPBREnvVaryings input) : SV_Target
            {
                float3 dir = _OutputMode == 0
                    ? MiniMaxPBR_CubeFaceDirection(_FaceIndex, input.uv)
                    : MiniMaxPBR_EquirectDirection(input.uv);

                float3 color;
                if (_SourceMode == 0)
                {
                    color = MiniMaxPBR_StudioSky(dir);
                }
                else if (_SourceMode == 2)
                {
                    color = SAMPLE_TEXTURECUBE_LOD(_SourceCube, sampler_SourceCube, dir, 0.0).rgb * _SourceIntensity;
                }
                else
                {
                    color = float3(1.0, 1.0, 1.0) * _SourceIntensity;
                }
                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
