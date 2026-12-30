// The paper, the stars and the digits of a photo, one on top of the other. See PhotoPrint.cs.
Shader "Dont Mess/Photo Ink"
{
    Properties
    {
        _MainTex ("Image", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Corner { float4 place : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Pixel { float4 place : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            Pixel Vertex(Corner corner)
            {
                Pixel pixel;
                pixel.place = UnityObjectToClipPos(corner.place);
                pixel.uv = corner.uv;
                pixel.color = float4(GammaToLinearSpace(corner.color.rgb), corner.color.a);
                return pixel;
            }

            float4 Fragment(Pixel pixel) : SV_Target
            {
                return tex2D(_MainTex, pixel.uv) * pixel.color;
            }
            ENDHLSL
        }
    }
}
