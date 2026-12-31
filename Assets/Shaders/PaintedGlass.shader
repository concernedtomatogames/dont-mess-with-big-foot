// The old windows of the cabin and the jar of the yogurt machine: almost clear, dusty at the edges, with two painted streaks
// of glare that are stronger when it is seen from the side.
Shader "Dont Mess/Painted Glass"
{
    Properties
    {
        _BaseColor("Glare", Color) = (0.98, 0.97, 0.93, 1)
        _Tint("Glass", Color) = (0.52, 0.85, 0.9, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.position);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half facing = abs(dot(normalize(input.normal), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                half side = pow(1 - facing, 2);
                // It moves a little with whoever looks at it, like a real one.
                float slide = dot(input.positionWS - _WorldSpaceCameraPos, float3(0.06, 0, 0.06));
                float across = input.uv.x + input.uv.y * 0.45 + sin(slide) * 0.18;
                half streak = 1 - smoothstep(0.075, 0.10, abs(across - 0.52));
                streak = max(streak, 0.7 * (1 - smoothstep(0.018, 0.035, abs(across - 0.70))));
                float2 border = min(input.uv, 1 - input.uv);
                half dust = 1 - smoothstep(0.0, 0.16, min(border.x, border.y));

                half glare = streak * lerp(0.34, 0.75, side);
                half alpha = saturate(0.10 + 0.22 * side + glare + 0.16 * dust);
                half3 color = lerp(_Tint.rgb, _BaseColor.rgb, saturate(streak + dust * 0.6));
                return half4(BlendDistanceFog(color, input.positionCS), alpha);
            }
            ENDHLSL
        }
    }
}
