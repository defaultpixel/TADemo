Shader "Hidden/GhostOf/Resolve"
{
    Properties { _MainTex ("Current sample",2D)="black"{} _Weight("Proportion",Float)=1 }
    SubShader
    {
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One Zero
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Resolve
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Weight;
            float4 Resolve(v2f_img i) : SV_Target { return float4(tex2D(_MainTex,i.uv).rgb,_Weight); }
            ENDHLSL
        }
    }
}
