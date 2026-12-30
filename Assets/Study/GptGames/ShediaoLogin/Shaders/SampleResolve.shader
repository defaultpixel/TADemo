Shader "Hidden/Shediao/Sample Resolve"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Sample",2D)="black"{}
        _Weight("Weight",Float)=1
    }
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One Zero
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Weight;
            float4 frag(v2f_img i) : SV_Target
            {
                return float4(tex2D(_MainTex,i.uv).rgb, _Weight);
            }
            ENDHLSL
        }
    }
}
