// The small star over a banana on the ground. It shines by itself, also at night. Unity's own particle shader has hundreds of
// variants, which take a quarter of an hour to build.
Shader "Dont Mess/Glint"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Shape", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float3 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                // A bit nearer to the eye, or the banana would hide it.
                float3 place = TransformObjectToWorld(input.position);
                place += normalize(_WorldSpaceCameraPos - place) * 0.15;
                output.position = TransformWorldToHClip(place);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                return half4(input.color.rgb, input.color.a * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a);
            }
            ENDHLSL
        }
    }
}
