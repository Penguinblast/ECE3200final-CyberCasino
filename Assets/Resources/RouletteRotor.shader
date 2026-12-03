Shader "Hidden/Casino/RouletteRotor"
{
    Properties
    {
        _MainTex ("Rotor", 2D) = "white" {}
        _Rotation ("Inverse rotation (cos, sin)", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Rotate
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float2 _Rotation;

            fixed4 Rotate(v2f_img input) : SV_Target
            {
                float2 p = input.uv - 0.5;
                float2 uv = float2(
                    _Rotation.x * p.x - _Rotation.y * p.y,
                    _Rotation.y * p.x + _Rotation.x * p.y
                ) + 0.5;
                return tex2D(_MainTex, uv);
            }
            ENDCG
        }
    }
    Fallback Off
}
