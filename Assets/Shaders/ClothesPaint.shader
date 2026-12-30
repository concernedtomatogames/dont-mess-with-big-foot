// Gives another color to the part of a texture that a mask shows, and keeps its folds and stitches. See ClothesPaint.cs.
Shader "Dont Mess/Clothes Paint"
{
    Properties
    {
        _MainTex ("Character", 2D) = "white" {}
        _Mask ("Clothes, in white", 2D) = "black" {}
        _Color ("New color", Color) = (1, 1, 1, 1)
        _Old ("Their color in the texture", Color) = (0.604, 0.235, 0.127, 1)
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _Mask;
            float4 _Color;
            float4 _Old;

            float4 Fragment(v2f_img pixel) : SV_Target
            {
                const float3 weights = float3(0.2126, 0.7152, 0.0722);
                float3 color = tex2D(_MainTex, pixel.uv).rgb;
                float light = dot(color, weights) / dot(_Old.rgb, weights);
                return float4(lerp(color, saturate(_Color.rgb * light), tex2D(_Mask, pixel.uv).r), 1);
            }
            ENDHLSL
        }
    }
}
