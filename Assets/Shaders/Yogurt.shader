// Drops, puddles and blobs of yogurt. The picture already has its volume and its shine painted in, so this only adds the
// light of the forest. Unity's own particle shader does the same with 512 variants, which take a quarter of an hour to build.
Shader "Dont Mess/Yogurt"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Color", 2D) = "white" {}
    }

    SubShader
    {
        // Cut out, not see-through: overlapping drops cost nothing and never sort in the wrong order.
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        struct Attributes
        {
            float3 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normal : TEXCOORD2;
            // From the particle. It turns plain yogurt into another kind.
            half3 tint : TEXCOORD3;
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.position);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = input.uv;
            output.tint = input.color.rgb;
            // Always the side that is seen.
            half3 normal = TransformObjectToWorldNormal(input.normal);
            output.normal = dot(normal, _WorldSpaceCameraPos - output.positionWS) < 0 ? -normal : normal;
            return output;
        }

        half4 Paint(float2 uv)
        {
            half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
            clip(paint.a - 0.5);
            return paint;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 color = Paint(input.uv).rgb * input.tint;
                half3 normal = normalize(input.normal);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                // Light goes through yogurt, so its dark side is never very dark.
                half facing = saturate(dot(normal, sun.direction) * 0.6 + 0.4);
                color *= sun.color * (facing * sun.shadowAttenuation) + SampleSH(normal);
                return half4(BlendDistanceFog(color, input.positionCS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            half Fragment(Varyings input) : SV_Target
            {
                Paint(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            half4 Fragment(Varyings input) : SV_Target
            {
                Paint(input.uv);
                return half4(normalize(input.normal), 0);
            }
            ENDHLSL
        }
    }
}
