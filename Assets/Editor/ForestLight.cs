using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>The sky, the fog and the sun of a clear morning. TO-DO 2.2 makes them change during the day.</summary>
    public static class ForestLight
    {
        /// <summary>Everything closer than this has its full color, in meters.</summary>
        public const float FogStart = 60f;

        /// <summary>From here on there is only fog, so nothing further is drawn.</summary>
        public const float FogEnd = 205f;

        public static void Apply(ForestPalette palette)
        {
            Color horizon = ForestPalette.Parse(palette.horizon);
            Color glow = BeforeToneMapping(horizon);
            Material sky = ForestMaterials.Get("Sky", "Dont Mess/Forest Sky");
            // Unity converts the color of the fog to linear by itself, but not the HDR colors of a material.
            sky.SetColor("_Horizon", glow.linear);
            sky.SetColor("_Top", BeforeToneMapping(ForestPalette.Parse(palette.skyTop)).linear);
            RenderSettings.skybox = sky;

            // The same color on purpose. With any other, a line shows where the trees end and the sky starts.
            RenderSettings.fog = true;
            RenderSettings.fogColor = glow;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            Camera.main.farClipPlane = FogEnd + 2f;

            // Shadows take the colors around them: the sky from above and the grass from below.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = horizon * 0.85f;
            RenderSettings.ambientEquatorColor = ForestPalette.Parse(palette.shade) * 0.8f;
            RenderSettings.ambientGroundColor = ForestPalette.Parse(palette.grassLight) * 0.5f;

            Light sun = Array.Find(Object.FindObjectsByType<Light>(FindObjectsSortMode.None), one => one.type == LightType.Directional);
            if (sun == null)
            {
                throw new InvalidOperationException("The scene has no sun");
            }

            sun.useColorTemperature = false;
            sun.color = ForestPalette.Parse(palette.sun);
            sun.intensity = 1.8f;
            sun.shadowStrength = 0.8f;
            // Low, from the front left of whoever walks from the van to the cabin.
            sun.transform.rotation = Quaternion.Euler(36f, 32f, 0f);
            RenderSettings.sun = sun;
        }

        /// <summary>
        /// The brighter color that ends up as this one on the screen. The neutral tone mapping of the scene darkens bright
        /// colors and takes their color away, which would leave a turquoise sky gray.
        /// </summary>
        static Color BeforeToneMapping(Color wanted)
        {
            return new Color(Before(wanted.r), Before(wanted.g), Before(wanted.b));

            static float Before(float value)
            {
                float target = Mathf.GammaToLinearSpace(value);
                float low = 0f;
                float high = 5f;
                for (int i = 0; i < 30; i++)
                {
                    float middle = (low + high) * 0.5f;
                    (low, high) = Neutral(middle) < target ? (middle, high) : (low, middle);
                }

                return Mathf.LinearToGammaSpace(low);
            }

            // NeutralTonemap in the Color.hlsl of the render pipeline.
            static float Neutral(float value)
            {
                const float white = 5.3f;
                return Curve(value / Curve(white)) / Curve(white);
            }

            static float Curve(float x) => (x * (0.2f * x + 0.24f * 0.29f) + 0.272f * 0.02f) / (x * (0.2f * x + 0.29f) + 0.272f * 0.3f) - 0.02f / 0.3f;
        }
    }
}
