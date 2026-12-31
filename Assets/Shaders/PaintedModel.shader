// Bigfoot's home. The texture repeats all over it, so everything that belongs to one place is in the colors of the vertices:
// red, green and blue are the shade of the corners and the tone of each log, and alpha is how much Bigfoot has worn it there.
// See ArtSource/Cabin/kit.py.
Shader "Dont Mess/Painted Model"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Paint", 2D) = "white" {}
        [NoScaleOffset] _BumpMap("Normal", 2D) = "bump" {}
        // Not for highlights, which this shader doesn't have. With a name that Simple Lit knows, its batches still work.
        _SpecColor("Worn Color", Color) = (0.87, 0.71, 0.49, 1)

        [HideInInspector] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cutoff("Cutoff", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "SimpleLit" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PaintedVertex
            #pragma fragment PaintedFragment

            #pragma shader_feature_local _NORMALMAP
            // The TV while it is on. See TvSet.cs.
            #pragma shader_feature_local_fragment _SCREEN_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #define BUMP_SCALE_NOT_SUPPORTED 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"

            struct PaintedAttributes
            {
                Attributes common;
                half4 paint : COLOR;
            };

            struct PaintedVaryings
            {
                Varyings common;
                half4 paint : COLOR;
            };

            PaintedVaryings PaintedVertex(PaintedAttributes input)
            {
                PaintedVaryings output;
                output.common = LitPassVertexSimple(input.common);
                output.paint = input.paint;
                // The brightest tone is a little more than the texture itself. See finish() in kit.py.
                output.paint.rgb *= 1.35;
                return output;
            }

            #if defined(_SCREEN_ON)
            // The patch called "screen" in ArtSource/Cabin/sheets.py. Nothing else of the model uses it.
            static const float2 ScreenFrom = float2(517, 261) / 1024;
            static const float2 ScreenSize = float2(246, 246) / 1024;

            // An old cartoon: hills go by behind a ball that never stops jumping. Every 3 seconds comes another scene.
            // The colors are in palette.md, here in linear light.
            half3 Show(float2 at)
            {
                float time = _Time.y;
                float scene = floor(time / 3);
                half other = frac(scene * 0.618);
                half3 sky = lerp(half3(0.263, 0.604, 0.711), half3(0.911, 0.448, 0.147), other);
                half3 hills = lerp(half3(0.059, 0.274, 0.296), half3(0.342, 0.084, 0.107), other);
                half3 meadow = lerp(half3(0.015, 0.107, 0.107), half3(0.095, 0.027, 0.064), other);
                half3 cream = half3(1.000, 0.848, 0.570);

                half3 color = lerp(sky, cream, at.y * 0.35);
                float2 sun = at - float2(0.72, 0.72 - other * 0.2);
                color = lerp(color, cream, 1 - smoothstep(0.11, 0.13, length(sun)));
                float x = at.x + time * 0.12;
                color = lerp(hills, color, smoothstep(0, 0.02, at.y - 0.42 - 0.09 * sin(x * 7) - 0.03 * sin(x * 17)));
                x = at.x + time * 0.33 + scene;
                color = lerp(meadow, color, smoothstep(0, 0.02, at.y - 0.22 - 0.05 * sin(x * 9)));
                float jump = abs(sin(time * 4.2));
                float2 ball = at - float2(0.36, 0.34 + 0.27 * jump);
                ball.y *= 1.25 - 0.3 * jump;
                color = lerp(color, half3(0.807, 0.089, 0.015), 1 - smoothstep(0.075, 0.09, length(ball)));

                // The lines of the tube, a band that climbs, and snow for a moment between two scenes.
                color *= 0.90 + 0.10 * sin(at.y * 190);
                color *= 1 + 0.10 * smoothstep(0.86, 1, sin((at.y - time * 0.25) * 6.28));
                half snow = frac(sin(dot(floor(at * 46) + floor(time * 24), float2(12.99, 78.23))) * 43758.5);
                color = lerp(color, snow.xxx, step(frac(time / 3), 0.05));
                float2 edge = abs(at * 2 - 1);
                return color * (1 - 0.45 * pow(max(edge.x, edge.y), 6)) * 1.35;
            }
            #endif

            half4 PaintedFragment(PaintedVaryings varyings) : SV_Target
            {
                Varyings input = varyings.common;
                LODFadeCrossFade(input.positionCS);

                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 bump = SampleNormal(input.uv, UseNormalMap());

                // The raised, light fibers wear first, and the dark grooves keep their dirt.
                half light = dot(color, half3(0.3, 0.6, 0.1));
                half worn = smoothstep(0.30, 0.75, varyings.paint.a + (light - 0.16) * 2.2) * saturate(varyings.paint.a * 4);
                half3 smooth_ = _SpecColor.rgb * (0.45 + 2.2 * light);
                color = lerp(color, min(smooth_, _SpecColor.rgb * 1.05), worn * 0.68);
                bump = normalize(lerp(bump, half3(0, 0, 1), worn * 0.5));

                InputData inputData;
                InitializeInputData(input, bump, inputData);
                InitializeBakedGIData(input, inputData);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = color * varyings.paint.rgb;
                surface.alpha = 1;
                surface.occlusion = 1;
                surface.normalTS = bump;

                half4 lit = UniversalFragmentBlinnPhong(inputData, surface, false, false, true, false);
                #if defined(_SCREEN_ON)
                float2 onScreen = (input.uv - ScreenFrom) / ScreenSize;
                if (all(onScreen >= -0.01) && all(onScreen <= 1.01))
                {
                    // The glass still shines a little.
                    lit.rgb = Show(saturate(onScreen)) + lit.rgb * 0.15;
                }
                #endif

                lit.rgb = BlendDistanceFog(lit.rgb, input.positionCS);
                return half4(lit.rgb, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Simple Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Simple Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Simple Lit/DEPTHNORMALS"
    }
}
