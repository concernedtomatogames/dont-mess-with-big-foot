// Two colors, with the sun or the moon, and stars at night. The lower color is also the color of the fog, so far away things
// melt into the sky without a line. DayLight.cs changes all of it during the day.
Shader "Dont Mess/Forest Sky"
{
    Properties
    {
        [HDR] _Horizon("Horizon and Fog", Color) = (0.84, 0.87, 0.8, 1)
        [HDR] _Top("Top", Color) = (0.36, 0.62, 0.72, 1)
        _Start("Height Where It Starts to Change", Range(0, 0.5)) = 0.07
        _End("Height Where It Ends", Range(0.1, 1)) = 0.75
        _Toward("Direction of the Sun or the Moon", Vector) = (0, 1, 0, 0)
        [HDR] _Disc("Color of the Sun or the Moon", Color) = (0, 0, 0, 1)
        _Moon("Is It the Moon", Range(0, 1)) = 0
        _Stars("Stars", Range(0, 1)) = 0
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
                half4 _Disc;
                float4 _Toward;
                half _Start;
                half _End;
                half _Moon;
                half _Stars;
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

            float3 Random(float3 cell)
            {
                float3 p = frac(cell * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // At most one in each cube around the camera, so each pixel only looks at its own.
            half Star(float3 direction)
            {
                float3 cell = floor(direction * 22.0);
                float3 random = Random(cell);
                float3 star = normalize(cell + 0.3 + 0.4 * random);
                float radius = lerp(0.0011, 0.0030, random.x * random.x * random.x);
                half shine = 1 - smoothstep(radius * 0.4, radius, length(direction - star));
                half twinkle = 0.75 + 0.25 * sin(_Time.y * lerp(1.0, 2.6, random.y) + random.z * 40.0);
                return shine * twinkle * step(0.62, random.z);
            }

            half4 Fragment(Corner corner) : SV_Target
            {
                float3 direction = normalize(corner.direction);
                half height = direction.y;
                half3 color = lerp(_Horizon.rgb, _Top.rgb, smoothstep(_Start, _End, height));
                // Behind the fog of the horizon there is nothing.
                half clear = smoothstep(0.0, 0.16, height);

                if (_Stars > 0)
                {
                    color += Star(direction) * _Stars * clear * half3(0.85, 0.92, 1.0);
                }

                float away = length(direction - _Toward.xyz);
                half radius = lerp(0.055, 0.075, _Moon);
                half disc = 1 - smoothstep(radius * 0.94, radius, away);
                // Three painted craters.
                float3 side = normalize(cross(float3(0, 1, 0), _Toward.xyz));
                float2 on = float2(dot(direction, side), dot(direction, cross(_Toward.xyz, side))) / radius;
                half craters = smoothstep(0.30, 0.25, length(on - float2(-0.30, 0.28)));
                craters = max(craters, smoothstep(0.20, 0.16, length(on - float2(0.36, 0.05))));
                craters = max(craters, smoothstep(0.24, 0.20, length(on - float2(-0.08, -0.45))));
                half halo = pow(saturate(1 - away / 0.55), 3) * lerp(0.30, 0.10, _Moon);
                color += _Disc.rgb * halo * clear;
                color = lerp(color, _Disc.rgb * (1 - 0.22 * craters * _Moon), disc * clear * step(0.001, _Disc.g) * saturate(_Disc.g * 2));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
