// Draws one tree from one side into its place in the image of all trees. Only for the editor, see TreeImages.cs.
Shader "Hidden/Dont Mess/Tree Image Bake"
{
    Properties
    {
        _BaseMap("Color", 2D) = "white" {}
    }

    SubShader
    {
        Pass
        {
            Cull Back
            ZTest LEqual
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float3 _ImageRight;
            float3 _ImageOut; // From the tree to whoever looks at it.
            float4 _ImageFrame; // Its size and the height where it starts.
            float _ImageLeaves;
            float _ImageNormals;

            struct Corner
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Corner Vertex(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Corner corner;
                float2 at = float2(dot(position, _ImageRight) / _ImageFrame.x + 0.5, (position.y - _ImageFrame.y) / _ImageFrame.x) * 2 - 1;
                // Unity expects this in a texture where the first row is at the top, and chooses the front faces for it.
                #if UNITY_UV_STARTS_AT_TOP
                at.y = -at.y;
                #endif
                float near = 0.5 + dot(position, _ImageOut) / (_ImageFrame.x * 4);
                #if !UNITY_REVERSED_Z
                near = 1 - near;
                #endif
                corner.position = float4(at, near, 1);
                corner.normal = float3(dot(normal, _ImageRight), normal.y, dot(normal, _ImageOut));
                corner.uv = uv;
                return corner;
            }

            half4 Fragment(Corner corner) : SV_Target
            {
                if (_ImageNormals > 0.5)
                {
                    float3 normal = normalize(corner.normal);
                    return half4(normal.xy * 0.5 + 0.5, _ImageLeaves, 1);
                }

                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, corner.uv).rgb, 1);
            }
            ENDHLSL
        }
    }
}
