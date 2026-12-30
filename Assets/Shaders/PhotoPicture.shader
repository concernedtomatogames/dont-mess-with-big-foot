// The picture of a photo, as instant film shows it, from dark film to the finished colors. See PhotoPrint.cs.
Shader "Dont Mess/Photo Picture"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _Developed ("Developed", Range(0, 1)) = 1
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Developed;

            struct Corner { float4 place : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 place : SV_POSITION; float2 uv : TEXCOORD0; };

            Pixel Vertex(Corner corner)
            {
                Pixel pixel;
                pixel.place = UnityObjectToClipPos(corner.place);
                pixel.uv = corner.uv;
                return pixel;
            }

            float4 Fragment(Pixel pixel) : SV_Target
            {
                float3 color = tex2D(_MainTex, pixel.uv).rgb;
                // Instant film: milky blacks, warm lights, a little less color and darker corners.
                float gray = dot(color, float3(0.2126, 0.7152, 0.0722));
                color = lerp(gray.xxx, color, 0.9);
                color = color * float3(1.05, 1.0, 0.9) + float3(0.012, 0.009, 0.010) * (1 - gray);
                color *= 1 - smoothstep(0.32, 0.78, length(pixel.uv - 0.5)) * 0.45;

                // It starts as dark brown film. The light parts appear first.
                float3 film = float3(0.040, 0.034, 0.026);
                float shown = saturate(_Developed * 1.7 - (1 - saturate(gray * 1.6)) * 0.7);
                float3 pale = lerp(film, color * 0.55 + float3(0.10, 0.08, 0.04), shown);
                return float4(lerp(pale, color, smoothstep(0.55, 1, _Developed)), 1);
            }
            ENDHLSL
        }
    }
}
