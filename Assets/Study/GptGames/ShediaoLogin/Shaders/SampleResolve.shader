Shader "Hidden/Shediao/Sample Resolve"
{
    // 由 ShediaoSampling.EndView 调用。四个采样位置轮流抖动，当前样本与历史颜色在混合单元中合成。
    Properties
    {
        [NoScaleOffset] _MainTex ("Sample", 2D) = "black" {}
        _Weight ("Weight", Float) = 1
    }

    SubShader
    {
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One Zero

            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Weight;

            // 这里的 Alpha 存样本权重。RGB = 当前样本 × 权重 + 历史颜色 × (1 − 权重)。
            // 重置后首帧权重为 1，旧图被覆盖。随后用 1/n，n 在 24 封顶，此后逐帧平滑。
            float4 frag(v2f_img input) : SV_Target
            {
                return float4(tex2D(_MainTex, input.uv).rgb, _Weight);
            }
            ENDHLSL
        }
    }
}
