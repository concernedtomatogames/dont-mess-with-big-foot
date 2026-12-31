using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>The sky, the fog and the sun, and how they change during the day. DayLight.cs shows it in the game.</summary>
    public static class ForestLight
    {
        /// <summary>Everything closer than this has its full color, in meters.</summary>
        public const float FogStart = Weather.ClearFogStart;

        /// <summary>From here on there is only fog, so nothing further is drawn.</summary>
        public const float FogEnd = Weather.ClearFogEnd;

        const string LookPath = "Assets/Settings/DayLook.asset";

        public static void Apply(ForestPalette palette)
        {
            DayLook look = MakeLook(palette);
            Material sky = ForestMaterials.Get("Sky", "Dont Mess/Forest Sky");
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            Camera.main.farClipPlane = FogEnd + DayLight.BehindFog;
            // Shadows take the colors around them: the sky from above and the grass from below.
            RenderSettings.ambientMode = AmbientMode.Trilight;

            Light sun = Array.Find(Object.FindObjectsByType<Light>(FindObjectsSortMode.None), one => one.type == LightType.Directional);
            if (sun == null)
            {
                throw new InvalidOperationException("The scene has no sun");
            }

            sun.useColorTemperature = false;
            sun.shadowStrength = 0.8f;
            RenderSettings.sun = sun;
            if (!sun.TryGetComponent(out DayLight day))
            {
                day = sun.gameObject.AddComponent<DayLight>();
            }

            Fields.Set(day, "look", look);
            DayLight.Show(look, DayLight.HourWithoutMatch, sun, sky);
        }

        static DayLook MakeLook(ForestPalette palette)
        {
            var look = AssetDatabase.LoadAssetAtPath<DayLook>(LookPath);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<DayLook>();
                AssetDatabase.CreateAsset(look, LookPath);
            }

            Color grass = ForestPalette.Parse(palette.grassLight);
            float clear = ForestPalette.Parse(palette.shade).grayscale;
            look.moments = Array.ConvertAll(palette.day, one =>
            {
                Color horizon = Pick(one.horizon, palette.horizon);
                Color shade = Pick(one.shade, palette.shade);
                float bright = shade.grayscale / clear;
                return new DayMoment
                {
                    hour = one.hour,
                    horizon = BeforeToneMapping(horizon),
                    skyTop = BeforeToneMapping(Pick(one.skyTop, palette.skyTop)),
                    light = Pick(one.light, palette.sun),
                    lightStrength = one.lightStrength,
                    shadeAbove = horizon * 0.85f,
                    shadeAround = shade * 0.8f,
                    shadeBelow = grass * (0.5f * bright),
                    reflections = Mathf.Clamp01(bright * bright),
                    stars = one.stars,
                };
            });
            look.rainSky = ForestPalette.Parse(palette.rainSky);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssetIfDirty(look);
            return look;

            static Color Pick(string own, string clearDay) => ForestPalette.Parse(string.IsNullOrEmpty(own) ? clearDay : own);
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
