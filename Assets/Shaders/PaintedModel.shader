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
