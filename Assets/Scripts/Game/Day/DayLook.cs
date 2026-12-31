using System;
using UnityEngine;

namespace DontMess
{
    /// <summary>The colors of the sky and the light at one hour.</summary>
    [Serializable]
    public struct DayMoment
    {
        public float hour;
        /// <summary>Also the fog. Brighter than on the screen, because the tone mapping darkens it.</summary>
        [ColorUsage(false, true)] public Color horizon;
        [ColorUsage(false, true)] public Color skyTop;
        /// <summary>The sun, or the moon.</summary>
        public Color light;
        public float lightStrength;
        // The light in the shade: from above, from the sides and from the grass.
        public Color shadeAbove;
        public Color shadeAround;
        public Color shadeBelow;
        /// <summary>How much shiny things reflect, from 0 to 1.</summary>
        public float reflections;
        /// <summary>From 0 to 1.</summary>
        public float stars;

        public static DayMoment Lerp(in DayMoment from, in DayMoment to, float share) => new()
        {
            hour = Mathf.Lerp(from.hour, to.hour, share),
            horizon = Color.Lerp(from.horizon, to.horizon, share),
            skyTop = Color.Lerp(from.skyTop, to.skyTop, share),
            light = Color.Lerp(from.light, to.light, share),
            lightStrength = Mathf.Lerp(from.lightStrength, to.lightStrength, share),
            shadeAbove = Color.Lerp(from.shadeAbove, to.shadeAbove, share),
            shadeAround = Color.Lerp(from.shadeAround, to.shadeAround, share),
            shadeBelow = Color.Lerp(from.shadeBelow, to.shadeBelow, share),
            reflections = Mathf.Lerp(from.reflections, to.reflections, share),
            stars = Mathf.Lerp(from.stars, to.stars, share),
        };
    }

    /// <summary>
    /// How the light changes during the day. ForestLight.cs makes it from the "day" of ArtSource/Forest/palette.json.
    /// </summary>
    public sealed class DayLook : ScriptableObject
    {
        /// <summary>At this hour the sun goes away and the moon takes its place. There is no light from any of them then.</summary>
        public const float SunToMoon = 19.5f;

        const float Sunrise = 5.5f;
        const float Moonset = 27.5f;

        /// <summary>From the first hour to the last.</summary>
        public DayMoment[] moments;

        /// <summary>Heavy rain tints the sky with this.</summary>
        public Color rainSky = Color.white;

        public DayMoment At(float hour)
        {
            for (int i = 1; i < moments.Length; i++)
            {
                if (hour < moments[i].hour)
                {
                    return DayMoment.Lerp(moments[i - 1], moments[i], Mathf.InverseLerp(moments[i - 1].hour, moments[i].hour, hour));
                }
            }

            return moments[^1];
        }

        /// <summary>The same hour under the clouds. They dull the sky, and hide the sun, the moon and the stars.</summary>
        public DayMoment At(float hour, Weather weather)
        {
            DayMoment now = At(hour);
            float clouds = weather.Clouds;
            if (clouds <= 0f)
            {
                return now;
            }

            // At night it is already dark, and everyone still has to find their way.
            float night = DayTime.Darkness(hour);
            Color tint = Color.Lerp(Color.white, rainSky, weather.rain * (1f - 0.6f * night));
            now.horizon = Dull(now.horizon, clouds) * tint;
            // Fog is above too. Otherwise the trees would melt into the horizon and stand out against the sky over it.
            now.skyTop = Color.Lerp(Dull(now.skyTop, clouds) * tint, now.horizon, Mathf.Max(weather.fog, 0.5f * weather.rain));
            now.light = Dull(now.light, clouds);
            now.lightStrength *= 1f - Mathf.Max(0.7f * weather.rain, 0.55f * weather.fog);
            // The light that doesn't come straight from the sun or the moon comes from everywhere.
            float around = 1f + 0.25f * clouds * night;
            now.shadeAbove = Dull(now.shadeAbove, clouds) * around;
            now.shadeAround = Dull(now.shadeAround, clouds) * around;
            now.shadeBelow *= around;
            now.reflections *= 1f - 0.5f * clouds;
            now.stars *= 1f - clouds;
            return now;

            static Color Dull(Color color, float clouds)
            {
                float gray = color.grayscale;
                return Color.Lerp(color, new Color(gray, gray, gray, color.a), 0.45f * clouds);
            }
        }

        public static bool IsMoon(float hour) => hour >= SunToMoon;

        /// <summary>Where the light goes. The sun crosses from the river to the cliff, and the moon does the same after it.</summary>
        public static Quaternion Direction(float hour)
        {
            if (IsMoon(hour))
            {
                float night = Mathf.InverseLerp(SunToMoon, Moonset, hour);
                return Quaternion.Euler(24f + 18f * Mathf.Sin(night * Mathf.PI), Mathf.Lerp(-60f, 60f, night), 0f);
            }

            // Never very low, or the shadow of the forest would cover everything.
            float day = Mathf.InverseLerp(Sunrise, SunToMoon, hour);
            return Quaternion.Euler(9f + 31.9f * Mathf.Sin(day * Mathf.PI), Mathf.Lerp(-90f, 90f, day), 0f);
        }
    }
}
