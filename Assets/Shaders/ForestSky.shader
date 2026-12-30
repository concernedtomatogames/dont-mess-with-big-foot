// Two colors. The lower one is also the color of the fog, so far away things melt into the sky without a line.
Shader "Dont Mess/Forest Sky"
{
    Properties
    {
        [HDR] _Horizon("Horizon and Fog", Color) = (0.84, 0.87, 0.8, 1)
        [HDR] _Top("Top", Color) = (0.36, 0.62, 0.72, 1)
        _Start("Height Where It Starts to Change", Range(0, 0.5)) = 0.07
        _End("Height Where It Ends", Range(0.1, 1)) = 0.75
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Horizon;
                half4 _Top;
                half _Start;
                half _End;
            CBUFFER_END

            struct Corner
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Corner Vertex(float4 position : POSITION)
            {
                Corner corner;
                corner.position = TransformObjectToHClip(position.xyz);
                corner.direction = position.xyz;
                return corner;
            }

            half4 Fragment(Corner corner) : SV_Target
            {
                half height = normalize(corner.direction).y;
                return half4(lerp(_Horizon.rgb, _Top.rgb, smoothstep(_Start, _End, height)), 1);
            }
            ENDHLSL
        }
    }
}
