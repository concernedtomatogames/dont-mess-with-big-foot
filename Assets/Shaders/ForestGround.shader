// Grass and dirt, tiled by position in the world so they stay sharp on a map of any size. The mesh says where the dirt is
// in its first UV: above 0.5 is dirt, and the value falls slowly around it so the shader can draw a clean edge. The second
// number is 1 where water makes the sand wet, and -1 on the bare rock of the cliff and the mountain.
Shader "Dont Mess/Forest Ground"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Grass", 2D) = "white" {}
        [NoScaleOffset] _BumpMap("Grass Normal", 2D) = "bump" {}
        [NoScaleOffset] _DirtMap("Dirt", 2D) = "white" {}
        [NoScaleOffset] _DirtBumpMap("Dirt Normal", 2D) = "bump" {}
        _PatchColor("Lighter Grass Patches", Color) = (0.66, 0.7, 0.3, 1)
        _RockColor("Rock", Color) = (0.61, 0.58, 0.55, 1)
        _SnowColor("Snow", Color) = (0.95, 0.96, 0.98, 1)
        _SnowHeight("Height Where the Snow Starts", Float) = 58

        // Set by ForestBuilder.
        [HideInInspector] _WaterLevel("Water Level", Float) = -100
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
            #pragma vertex LitPassVertexSimple
            #pragma fragment GroundFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #define BUMP_SCALE_NOT_SUPPORTED 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"

            TEXTURE2D(_DirtMap);
            TEXTURE2D(_DirtBumpMap);
            half4 _PatchColor;
            half4 _RockColor;
            half4 _SnowColor;
            float _SnowHeight;
            float _WaterLevel;

            float Random(float2 cell)
            {
                float3 p = frac(cell.xyx * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // Smooth noise from 0 to 1.
            float Noise(float2 at)
            {
                float2 cell = floor(at);
                float2 f = at - cell;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Random(cell), Random(cell + float2(1, 0)), f.x),
                    lerp(Random(cell + float2(0, 1)), Random(cell + 1), f.x), f.y);
            }

            half4 GroundFragment(Varyings input) : SV_Target
            {
                float2 at = input.positionWS.xz;
                float2 grassUV = at / 3.2;
                float2 dirtUV = at / 2.7;

                half3 grass = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, grassUV).rgb;
                half3 dirt = SAMPLE_TEXTURE2D(_DirtMap, sampler_BaseMap, dirtUV).rgb;
                half3 grassBump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, grassUV));
                half3 dirtBump = UnpackNormal(SAMPLE_TEXTURE2D(_DirtBumpMap, sampler_BaseMap, dirtUV));

                // Wide patches, so the tiles don't show from far away.
                half wide = Noise(at / 9.0) * 0.65 + Noise(at / 3.7 + 17) * 0.35;
                half small = Noise(at * 1.3) * 0.7 + Noise(at * 4.1) * 0.3;
                // Painted dabs with a soft edge, where the sun has dried the grass.
                half dab = smoothstep(0.56, 0.62, wide * 0.55 + small * 0.45);
                grass = lerp(grass * lerp(0.88, 1.06, wide), _PatchColor.rgb, dab * 0.42);
                dirt *= lerp(0.88, 1.06, wide);

                float edge = input.uv.x + (small - 0.5) * 0.02;
                half share = smoothstep(0.495, 0.505, edge);
                // The side of the grass is in its own shade, and the earth below it is damp.
                half rim = smoothstep(0.455, 0.5, edge) * (1 - share) * 0.38 + share * (1 - smoothstep(0.5, 0.58, edge)) * 0.32;
                // The waves keep the sand wet a little above the water. The pits are lower, but far from it.
                half damp = 1 - smoothstep(0.07, 0.15, input.positionWS.y - _WaterLevel + (small - 0.5) * 0.05);
                damp *= step(0.5, input.uv.y);
                rim = max(rim, damp * 0.34);
                half3 bump = lerp(grassBump, dirtBump, share);

                half rock = smoothstep(0.42, 0.52, -input.uv.y + (small - 0.5) * 0.35);
                // Rock has flat plates, like the loose ones.
                half3 plate = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                plate *= sign(dot(plate, input.normalWS) + 1e-4);
                input.normalWS = normalize(lerp(input.normalWS + half3(bump.x, 0, bump.y) * 0.55, plate, rock));
                half3 stone = _RockColor.rgb * lerp(0.62, 1.0, saturate(plate.y * 0.8 + 0.35)) * lerp(0.92, 1.06, wide);
                half snow = smoothstep(0.0, 1.5, input.positionWS.y - _SnowHeight + (wide - 0.5) * 22) * smoothstep(0.34, 0.42, plate.y);
                stone = lerp(stone, _SnowColor.rgb, snow);
                InputData inputData;
                InitializeInputData(input, half3(0, 0, 1), inputData);
                InitializeBakedGIData(input, inputData);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(lerp(grass, dirt, share) * (1 - rim), stone, rock);
                surface.alpha = 1;
                surface.occlusion = 1;
                surface.normalTS = half3(0, 0, 1);

                half4 color = UniversalFragmentBlinnPhong(inputData, surface, false, false, true, false);
                color.rgb = BlendDistanceFog(color.rgb, input.positionCS);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Simple Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Simple Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Simple Lit/DEPTHNORMALS"
    }
}
