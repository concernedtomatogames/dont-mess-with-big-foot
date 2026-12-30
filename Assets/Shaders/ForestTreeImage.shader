// Far trees: each one is a flat picture that turns towards the camera. The texture has every model from eight sides, and the
// tree brings the color of its leaves. It takes over where the model goes away. See FarTrees.cs.
Shader "Dont Mess/Forest Tree Image"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Color", 2D) = "white" {}
        [NoScaleOffset] _NormalMap("Normal, Leaves", 2D) = "bump" {}
        _Sides("Sides", Float) = 8
        _Models("Models", Float) = 4
        _Bottom("Height Where the Image Starts", Float) = -0.2
        _ModelHeight("Height on the Screen Where the Model Ends", Float) = 0.15
    }

    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);
        TEXTURE2D(_NormalMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float _Sides;
            float _Models;
            float _Bottom;
            float _ModelHeight;
        CBUFFER_END

        // How far the quality level pushes the models. FarTrees.cs sets it.
        float _TreeModelReach;

        struct Attributes
        {
            float3 position : POSITION;
            float2 corner : TEXCOORD0;
            float4 shape : TEXCOORD1; // Width, height, turn and model.
            float2 model : TEXCOORD2; // The size of its model, or 0 if it only has an image.
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half3 color : TEXCOORD1;
            half3 right : TEXCOORD2;
            half3 out3 : TEXCOORD3;
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            float3 toCamera = _WorldSpaceCameraPos - (input.position + float3(0, input.shape.y * 0.5, 0));
            // The same rule that Unity uses for its levels of detail. A little earlier, so there is never a gap.
            float height = input.model.x * abs(UNITY_MATRIX_P._m11) * 0.5 * _TreeModelReach / length(toCamera);
            if (height > _ModelHeight * 1.05)
            {
                output.positionCS = float4(2, 2, 2, 1);
                return output;
            }

            float3 out3 = normalize(float3(toCamera.x, 0, toCamera.z) + float3(0, 0, 1e-4));
            float3 right = float3(-out3.z, 0, out3.x);
            float3 position = input.position + right * ((input.corner.x - 0.5) * input.shape.x)
                + float3(0, input.corner.y * input.shape.y + _Bottom, 0);
            output.positionCS = TransformWorldToHClip(position);

            float side = round((atan2(out3.x, out3.z) - input.shape.z) / 6.2831853 * _Sides);
            side -= floor(side / _Sides) * _Sides;
            output.uv = (float2(side, input.shape.w) + input.corner) / float2(_Sides, _Models);
            output.color = input.color.rgb;
            output.right = right;
            output.out3 = out3;
            return output;
        }

        half3 Normal(Varyings input, half2 flat)
        {
            half2 n = flat * 2 - 1;
            return normalize(input.right * n.x + half3(0, n.y, 0) + input.out3 * sqrt(saturate(1 - dot(n, n))));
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(paint.a - 0.5);
                half3 shape = SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, input.uv).rgb;
                half3 normal = Normal(input, shape.rg);
                half3 color = paint.rgb * lerp(half3(1, 1, 1), input.color, smoothstep(0.3, 0.7, shape.b));
                // Too far away for shadows.
                Light sun = GetMainLight();
                color *= sun.color * saturate(dot(normal, sun.direction)) + SampleSH(normal);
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
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - 0.5);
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
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - 0.5);
                return half4(Normal(input, SAMPLE_TEXTURE2D(_NormalMap, sampler_BaseMap, input.uv).rg), 0);
            }
            ENDHLSL
        }
    }
}
