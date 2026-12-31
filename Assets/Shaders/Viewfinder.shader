// Everything the viewfinder draws over the view, in a single full screen pass: the dark border, the vignette, the lines
// and the blades of the lens. See Viewfinder.cs.
Shader "Dont Mess/Viewfinder"
{
    Properties
    {
        [HideInInspector] _MainTex ("Unused", 2D) = "white" {}
        _Line ("Lines", Color) = (1, 0.953, 0.863, 1)
        _Closed ("Lens closed", Range(0, 1)) = 0
        _Side ("Side of the photo", Float) = 0.86
        [HideInInspector] _Sun ("Sun in the photo", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            #include "SunFlare.hlsl"
            #include "RainOnLens.hlsl"

            float4 _Line;
            float4 _Sun;
            float _Closed;
            float _Side;

            struct Corner { float4 place : POSITION; float2 uv : TEXCOORD0; };
            struct Pixel { float4 place : SV_POSITION; float2 uv : TEXCOORD0; };

            Pixel Vertex(Corner corner)
            {
                Pixel pixel;
                pixel.place = UnityObjectToClipPos(corner.place);
                pixel.uv = corner.uv;
                return pixel;
            }

            float RoundBox(float2 at, float2 size, float radius)
            {
                float2 away = abs(at) - size + radius;
                return length(max(away, 0)) + min(max(away.x, away.y), 0) - radius;
            }

            void Over(inout float4 under, float3 color, float alpha)
            {
                under = float4(color * alpha, alpha) + under * (1 - alpha);
            }

            float Stroke(float distance, float width)
            {
                return saturate((width * 0.5 - abs(distance)) * _ScreenParams.y + 0.5);
            }

            float4 Fragment(Pixel pixel) : SV_Target
            {
                // From the middle, in screen heights.
                float2 at = (pixel.uv - 0.5) * float2(_ScreenParams.x / _ScreenParams.y, 1);
                float reach = _Side * 0.5;
                float2 inside = at / reach;
                float box = RoundBox(at, reach.xx, 0.028);
                float4 color = 0;

                // Outside the photo it gets dark, like the inside of the eyepiece.
                float outside = saturate(box * 700 + 0.5);
                Over(color, float3(0.016, 0.010, 0.007), outside * lerp(0.60, 0.93, smoothstep(0, 0.42, box)));
                Over(color, float3(0.02, 0.012, 0.008), (1 - outside) * smoothstep(0.62, 1.5, length(inside)) * 0.62);

                [branch]
                if (_RainOnLens.w > 0 && outside < 1)
                {
                    float4 rain = RainOnLens(at / _Side);
                    Over(color, rain.rgb, rain.a * (1 - outside));
                }

                // Light that is added, so it covers nothing.
                color.rgb += SunFlare(at / _Side, _Sun) * (1 - outside);

                float grid = min(min(abs(inside.x - 1.0 / 3), abs(inside.x + 1.0 / 3)), min(abs(inside.y - 1.0 / 3), abs(inside.y + 1.0 / 3))) * reach;
                float2 crossing = abs(abs(inside) - 1.0 / 3) * reach;
                float marked = 1 - smoothstep(0.012, 0.022, max(crossing.x, crossing.y));
                float within = step(box, -0.02);
                float lines = Stroke(grid, 0.0016) * lerp(0.34, 0.95, marked) * within;
                float circle = length(at) - 0.052;
                float ring = Stroke(circle, 0.0020) * 0.62;
                // Only the corners of the border.
                float corner = step(0.80, min(abs(inside.x), abs(inside.y)));
                float border = Stroke(box + 0.006, 0.0044) * corner * 0.95;
                // A soft shade keeps the lines visible on a bright sky.
                float shade = max(max(Stroke(grid, 0.006) * within * 0.10, Stroke(circle, 0.007) * 0.16), Stroke(box + 0.006, 0.010) * corner * 0.25);
                Over(color, 0, shade);
                Over(color, _Line.rgb, max(max(lines, ring), border));

                if (_Closed > 0)
                {
                    // Seven blades that turn while they close.
                    const float blades = 7;
                    float open = (1 - _Closed) * 1.15;
                    float slice = 6.2831853 / blades;
                    float turned = (atan2(at.y, at.x) + _Closed * 0.9) / slice;
                    float edge = length(at) * cos((frac(turned) - 0.5) * slice) - open;
                    float metal = saturate(edge * _ScreenParams.y + 0.5);
                    // Each blade rests on the next one, which leaves a line and a soft light across it.
                    float spiral = turned + max(length(at) - open, 0) * 0.55;
                    float side = frac(spiral);
                    float light = 0.020 + 0.030 * side + 0.012 * frac((floor(spiral) - blades * floor(floor(spiral) / blades)) * 0.37 + 0.2);
                    light += 0.10 * exp(-side * 60) + 0.10 * exp(-max(edge, 0) * 160) * (1 - _Closed);
                    light *= 1 - 0.55 * smoothstep(0.2, 1.0, length(at));
                    Over(color, light * float3(1.0, 0.93, 0.86), metal);
                }

                return color;
            }
            ENDHLSL
        }
    }
}
