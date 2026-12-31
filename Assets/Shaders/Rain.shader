// The drops that fall around the camera: thin lines that take the light of the sky, so they are dark at night. See RainView.cs.
Shader "Dont Mess/Rain"
{
    Properties
    {
        _Color("Color", Color) = (1, 1, 1, 0.4)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(TransformObjectToWorld(input.position));
                output.uv = input.uv;
                // The whole drop has the same light, so the pixels have nothing to calculate.
                output.color.rgb = _Color.rgb * (SampleSH(half3(0, 1, 0)) * 1.5 + _MainLightColor.rgb * 0.1);
                // One right in front of the eyes would cross the whole screen.
                output.color.a = _Color.a * saturate((output.positionCS.w - 0.5) / 1.5);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half2 middle = 1 - abs(input.uv * 2 - 1);
                return half4(input.color.rgb, input.color.a * saturate(middle.x * 2) * saturate(middle.y * 2));
            }
            ENDHLSL
        }
    }
}
