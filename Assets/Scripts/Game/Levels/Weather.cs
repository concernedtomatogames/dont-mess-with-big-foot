using System;
using UnityEngine;

namespace DontMess
{
    /// <summary>How much it rains and how thick the fog is, and what that does to everyone's eyes and ears.</summary>
    [Serializable]
    public struct Weather
    {
        /// <summary>On a clear day everything closer than this has its full color, in meters.</summary>
        public const float ClearFogStart = 60f;

        /// <summary>From here on there is only fog, so nothing further is drawn.</summary>
        public const float ClearFogEnd = 205f;

        [Range(0f, 1f)] public float rain;
        [Range(0f, 1f)] public float fog;

        public Weather(float rain, float fog)
        {
            this.rain = rain;
            this.fog = fog;
        }

        /// <summary>The one of the match. Clear if there is none.</summary>
        public static Weather Now => MatchLevel.Current != null ? MatchLevel.Current.Settings.weather : default;

        /// <summary>How much of the sky is covered, from 0 to 1.</summary>
        public readonly float Clouds => Mathf.Max(rain, fog);

        /// <summary>No sun in the lens.</summary>
        public readonly bool HidesSun => Clouds >= 0.5f;

        // Heavy rain hides what is far away too, only much less.
        public readonly float FogStart => Mathf.Min(Mathf.Lerp(ClearFogStart, 20f, rain), Mathf.Lerp(ClearFogStart, 5f, fog));

        public readonly float FogEnd => Mathf.Min(Mathf.Lerp(ClearFogEnd, 130f, rain), Mathf.Lerp(ClearFogEnd, 48f, fog));

        /// <summary>How far Bigfoot sees, as a share of a clear day or night.</summary>
        public readonly float SightShare => Mathf.Lerp(1f, 0.5f, fog);

        /// <summary>How far footsteps carry, as a share of what they do without rain. His and everyone's.</summary>
        public readonly float StepsShare => Mathf.Lerp(1f, 0.4f, rain);
    }
}
