// Copies the square of the photo from the screen, smeared if the photographer was moving. See PhotoCapture.cs.
Shader "Dont Mess/Photo Capture"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment
            // Blit.hlsl needs what this one defines, and without it the shader is empty in a build.
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #include "SunFlare.hlsl"
            #include "RainOnLens.hlsl"

            float4 _Blur;
            float4 _Sun;

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                const int samples = 24;
                float3 sum = 0;
                for (int i = 0; i < samples; i++)
                {
                    float along = (i + 0.5) / samples - 0.5;
                    // A little curve, like a hand that shakes. The photo's units become the screen's.
                    float2 off = (_Blur.xy * along + _Blur.yx * along * along * float2(-0.8, 0.8)) * _BlitScaleBias.xy;
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord + off, 0).rgb;
                }

                // The same drops and flare as in the viewfinder, which is not on the screen yet.
                float2 at = (input.texcoord - _BlitScaleBias.zw) / _BlitScaleBias.xy - 0.5;
                float4 rain = RainOnLens(at);
                return half4(lerp(sum / samples, rain.rgb, rain.a) + SunFlare(at, _Sun), 1);
            }
            ENDHLSL
        }
    }
}
