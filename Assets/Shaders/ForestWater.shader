// The lake: clear over the sand and dark blue in the middle, with small waves that climb the shore, foam and bubbles.
// The mesh says in its first UV how deep the water is and how far the shore is, in meters, both negative on dry land.
// The foam around the boat comes from the depth texture, which every quality level already has.
Shader "Dont Mess/Forest Water"
{
    Properties
    {
        [NoScaleOffset] _FoamMap("Foam Lace, Patches, Small Patches", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _RippleMap("Ripples", 2D) = "bump" {}
        _Shallow("Color at the Shore", Color) = (0.38, 0.7, 0.77, 1)
        _Middle("Color", Color) = (0.17, 0.5, 0.65, 1)
        _Deep("Color in the Middle", Color) = (0.07, 0.25, 0.42, 1)
        _Foam("Foam", Color) = (0.98, 0.97, 0.92, 1)
        _ShallowAlpha("Opacity at the Shore", Range(0, 1)) = 0.56
        _DeepAlpha("Opacity in the Middle", Range(0, 1)) = 0.94
        _Flow("Meters That It Flows in a Second", Vector) = (0, 0, 0, 0)
        _DeepAt("Meters From the Shore to the Darkest Blue", Float) = 9.5
        _ShoreWave("Height of the Waves at the Shore", Range(0, 0.1)) = 0.045
        _OpenWave("Height of the Waves in the Middle", Range(0, 0.1)) = 0.02

        // Set by ForestBuilder.
        [HideInInspector] _Lake("Middle and Half Size", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Boat("Place and Direction", Vector) = (0, 0, 0, 1)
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_FoamMap);
            TEXTURE2D(_RippleMap);
            SAMPLER(sampler_FoamMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Middle;
                half4 _Deep;
                half4 _Foam;
                float4 _Lake;
                float4 _Boat;
                float4 _Flow;
                half _ShallowAlpha;
                half _DeepAlpha;
                half _DeepAt;
                half _ShoreWave;
                half _OpenWave;
            CBUFFER_END

            struct Attributes
            {
                float4 position : POSITION;
                float2 shore : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 shore : TEXCOORD1; // How deep, with the wave, and how far the shore is.
                float2 slope : TEXCOORD2;
                float phase : TEXCOORD3; // Of the waves that go to the shore. They are highest at a quarter of a turn.
            };

            static const float TwoPi = 6.2831853;

            // The waves that climb the sand. They bend, so they don't arrive everywhere at once.
            float ShorePhase(float2 at, float away)
            {
                float bend = sin(at.x * 0.31 + at.y * 0.17) * 1.5 + sin(at.y * 0.43 - at.x * 0.12) * 1.1;
                return away * 1.7 + _Time.y * 1.45 + bend;
            }

            Varyings Vertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 position = TransformObjectToWorld(input.position.xyz);
                float2 at = position.xz;

                float phase = ShorePhase(at, input.shore.y);
                float tall = lerp(_ShoreWave, _OpenWave * 0.5, smoothstep(0.5, 6.0, input.shore.y));
                float2 middle = _Lake.xy - at;
                float2 inwards = middle / (_Lake.zw * _Lake.zw);
                inwards /= max(length(inwards), 1e-4);
                float height = sin(phase) * tall;
                float2 slope = inwards * (cos(phase) * tall * 1.7);

                float2 wayA = float2(0.86, 0.51) * 1.25;
                float2 wayB = float2(-0.42, 0.91) * 1.9;
                float open = _OpenWave * smoothstep(0.0, 3.0, input.shore.y);
                float a = dot(at, wayA) + _Time.y * 1.1;
                float b = dot(at, wayB) + _Time.y * 1.6;
                height += (sin(a) + 0.6 * sin(b)) * open;
                slope += (cos(a) * wayA + 0.6 * cos(b) * wayB) * open;

                position.y += height;
                output.positionWS = position;
                output.positionCS = TransformWorldToHClip(position);
                output.shore = float2(input.shore.x + height, input.shore.y);
                output.slope = slope;
                output.phase = phase;
                return output;
            }

            // Half the width of the hull at the height of the water. See hull() in ArtSource/Forest/boat.py.
            bool InsideTheBoat(float2 at)
            {
                float2 offset = at - _Boat.xy;
                float ahead = dot(offset, _Boat.zw);
                float side = abs(offset.x * _Boat.w - offset.y * _Boat.z);
                float t = ahead + 0.25;
                float bow = saturate(t / 2.15);
                float stern = saturate(-t / 1.5);
                float wide = t > 0 ? 0.70 * pow(max(1 - bow * bow, 0), 0.375) : 0.70 * (1 - 0.2 * stern * stern);
                return side < wide && t < 2.15 && t > -1.46;
            }

            float3 Random(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yzz) * p.zyx);
            }

            // One bubble in each cell, that grows, waits, pops and leaves a ring. It is half a ball that sticks out of the water.
            // x is how much it covers and y how bright it is there.
            half2 Bubble(float2 at, float size, float3 view, float seed)
            {
                float2 cell = floor(at / size);
                float3 random = Random(cell + seed);
                float clock = _Time.y * lerp(0.13, 0.24, random.x) + random.y * 17;
                float life = frac(clock);
                // Somewhere else each time.
                random = Random(cell + seed + floor(clock) * 7.13);
                half patch = SAMPLE_TEXTURE2D_LOD(_FoamMap, sampler_FoamMap, (cell + 0.5) * size / 13.0, 3).g;
                float alive = step(lerp(1.0, 0.25, smoothstep(0.56, 0.80, patch)), random.z);

                float2 center = (cell + 0.5 + (random.xy - 0.5) * 0.4) * size;
                float radius = size * lerp(0.07, 0.16, random.x * random.x) * smoothstep(0, 0.25, life);
                float3 start = float3(at.x - center.x, 0, at.y - center.y);
                float along = -dot(start, view);
                float3 nearest = start + view * max(along, 0);
                float miss = dot(nearest, nearest) / max(radius * radius, 1e-6);
                float inside = step(miss, 1) * step(life, 0.72) * alive;
                float3 normal = normalize(nearest + view * sqrt(max(1 - miss, 0)) * radius + 1e-5);
                half rim = smoothstep(0.45, 1.0, miss);
                half shine = smoothstep(0.93, 0.97, dot(normal, normalize(view + _MainLightPosition.xyz)));
                half2 ball = half2(0.18 + 0.72 * rim + shine, 0.75 + 0.35 * rim + shine) * inside;

                float grown = saturate((life - 0.72) / 0.28);
                float ring = abs(length(start) - radius - size * 0.22 * grown);
                half wave = smoothstep(0.022, 0.006, ring) * (1 - grown) * step(0.72, life) * alive * 0.7;
                return max(ball, half2(wave, 1));
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 at = input.positionWS.xz;
                if (InsideTheBoat(at))
                {
                    discard;
                }

                float deep = input.shore.x;
                float away = input.shore.y;
                float time = _Time.y;
                // What floats on a river goes with it.
                float2 floats = at - _Flow.xy * time;
                float3 toCamera = _WorldSpaceCameraPos - input.positionWS;
                float distance = length(toCamera);
                float3 view = toCamera / distance;

                half3 rippleA = UnpackNormal(SAMPLE_TEXTURE2D(_RippleMap, sampler_FoamMap, floats / 5.3 + float2(0.021, 0.013) * time));
                half3 rippleB = UnpackNormal(SAMPLE_TEXTURE2D(_RippleMap, sampler_FoamMap, floats.yx / 3.1 + float2(-0.017, 0.024) * time));
                half2 ripple = rippleA.xy + rippleB.yx;
                float3 normal = normalize(float3(-input.slope.x - ripple.x * 0.16, 1, -input.slope.y - ripple.y * 0.16));

                // The lace swims a little with the ripples, and the two layers never repeat together.
                float2 swim = ripple * 0.035;
                half3 foamA = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, floats / 3.6 + swim + float2(0.012, -0.008) * time).rgb;
                half3 foamB = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, floats / 11.0 + swim * 0.5 + float2(-0.006, 0.009) * time).rgb;
                half lace = foamA.r;
                half patches = foamB.g;
                half small = foamB.b;

                // ---- color
                float shareDeep = smoothstep(0.0, 1.0, saturate((away + (patches - 0.5) * 1.6) / _DeepAt));
                half3 color = lerp(_Shallow.rgb, _Middle.rgb, smoothstep(0.0, 0.42, shareDeep));
                color = lerp(color, _Deep.rgb, smoothstep(0.30, 1.0, shareDeep));
                half alpha = lerp(_ShallowAlpha, _DeepAlpha, smoothstep(0.0, 0.55, shareDeep)) * smoothstep(-0.01, 0.12, deep);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shade = sun.shadowAttenuation;
                // The sun is warm and would turn the blue gray, so only part of its color counts.
                half3 daylight = sun.color * lerp(0.25, 1.0, shade) * saturate(dot(normal, sun.direction)) + SampleSH(half3(0, 1, 0));
                half3 light = lerp(Luminance(daylight).xxx, daylight, 0.15);
                // Lighter where the wave leans towards the sun.
                half lean = saturate(0.5 - dot(normal.xz, view.xz) * 2.2);
                color *= lerp(0.80, 1.28, lean);
                color *= light;

                // Light that the ripples gather on the sand.
                half caustic = smoothstep(0.62, 0.95, lace) * smoothstep(0.05, 0.2, deep) * (1 - smoothstep(1.5, 5.0, away));
                color += caustic * shade * 0.10 * sun.color;

                // Mostly the light blue of the shore. The sky is much brighter and would hide the water.
                half mirror = pow(1 - saturate(dot(normal, view)), 5) * 0.30;
                color = lerp(color, lerp(unity_FogColor.rgb, _Shallow.rgb * light, 0.9), mirror);
                alpha = lerp(alpha, 1, mirror);
                half3 between = normalize(sun.direction + view);
                half glint = smoothstep(0.9965, 0.9985, dot(normalize(normal + half3(ripple.x, 0, ripple.y) * 0.10), between)) * shade;

                // ---- foam
                half crest = sin(input.phase) * 0.5 + 0.5;
                // Where the water ends on the sand.
                float edge = deep + (small - 0.5) * 0.035;
                half foam = 1 - smoothstep(0.014, 0.024, edge);
                // Behind it, foam with round holes that grow away from the sand. The wave brings more.
                half worn = max(edge, 0) / lerp(0.085, 0.17, crest);
                half band = 1 - smoothstep(0.85, 1.0, worn + (foamA.b - 0.5) * 0.5);
                foam = max(foam, band * smoothstep(0.0, 0.14, lace - lerp(0.08, 0.80, saturate(worn))));
                // Pieces of a line of foam that come in with each wave.
                half line1 = smoothstep(0.93, 0.975, crest + (small - 0.5) * 0.12) * (1 - smoothstep(2.0, 4.5, away));
                line1 *= smoothstep(0.46, 0.54, patches * 0.6 + foamA.b * 0.4);
                foam = max(foam, line1 * smoothstep(0.12, 0.34, lace) * 0.9);
                // White caps on the open water, longer across the wind, that last as long as their wave is high.
                float2 wind = float2(dot(floats, float2(0.86, 0.51)), dot(floats, float2(-0.51, 0.86)));
                half gust = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, float2(wind.x / 4.5 + time * 0.02, wind.y / 12.0) + swim).b;
                half high = sin(wind.x * 1.25 + time * 1.1 + patches * 4.0) * 0.5 + 0.5;
                half cap = smoothstep(0.645, 0.70, gust * 0.55 + high * 0.33) * smoothstep(2.0, 4.0, away);
                foam = max(foam, cap * smoothstep(0.08, 0.34, lace) * 0.85);

                // Around whatever stands in the water. The shore already has its own.
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                float behind = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                float below = view.y * distance * (behind / input.positionCS.w - 1);
                half touch = 1 - smoothstep(0.03, 0.10, below + (small - 0.5) * 0.06);
                foam = max(foam, touch * smoothstep(0.06, 0.14, deep));

                // ---- bubbles
                half close = 1 - smoothstep(10.0, 20.0, distance);
                if (close > 0)
                {
                    half2 bubble = max(Bubble(at, 0.62, view, 3.0), Bubble(at + 0.31, 0.37, view, 41.0));
                    bubble.x *= close * smoothstep(0.08, 0.16, deep);
                    color = lerp(color, _Foam.rgb * light * bubble.y, saturate(bubble.x));
                    alpha = max(alpha, saturate(bubble.x));
                }

                color = lerp(color, _Foam.rgb * light, foam);
                alpha = max(alpha, foam * 0.96);
                // The end of the water is ragged, or it would show the straight sides of the triangles of the sand.
                alpha *= smoothstep(0.0, 0.006, deep - 0.002 - small * 0.034);
                color += glint * sun.color * 0.9;
                alpha = max(alpha, glint);

                // The fog is so bright that a little of it turns dark blue into gray, so close to the camera there is none.
                // In bad weather the fog ends closer, and so does this.
                float reach = unity_FogParams.z < 0 ? saturate(-unity_FogParams.w / unity_FogParams.z / 205.0) : 1;
                color = lerp(color, BlendDistanceFog(color, input.positionCS), smoothstep(8.0 * reach, 60.0 * reach, distance));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
