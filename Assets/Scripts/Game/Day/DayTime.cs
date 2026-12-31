using System;
using System.Globalization;
using UnityEngine;

namespace DontMess
{
    public enum DayPhase
    {
        Morning,
        Afternoon,
        Night,
    }

    /// <summary>The day of a match. Hours go on after midnight, so 3 a.m. is 27.</summary>
    public static class DayTime
    {
        public const float Start = 6f;
        public const float Noon = 12f;
        public const float Nightfall = 19f;
        public const float End = 27f;

        /// <summary>How long the whole day takes.</summary>
        public const float MatchSeconds = 720f;

        public const float HoursPerSecond = (End - Start) / MatchSeconds;

        // It gets dark little by little.
        const float Dusk = 18f;
        const float Dark = 20.5f;

        public static DayPhase PhaseAt(float hour) =>
            hour < Noon ? DayPhase.Morning : hour < Nightfall ? DayPhase.Afternoon : DayPhase.Night;

        /// <summary>From 0, by day, to 1, at night.</summary>
        public static float Darkness(float hour) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Dusk, Dark, hour));

        /// <summary>How many times ten minutes went by since midnight.</summary>
        public static int TenMinutes(float hour) => Mathf.FloorToInt(hour * 6f + 0.001f);

        /// <summary>The hour on the screen, in steps of ten minutes: a minute of the match lasts half a second.</summary>
        public static string Label(float hour)
        {
            int tens = TenMinutes(hour);
            int day = tens / 6 % 24;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1}0 {2}", (day + 11) % 12 + 1, tens % 6, day < 12 ? "AM" : "PM");
        }

        /// <summary>The hour after some seconds of match.</summary>
        public static float After(float hour, double seconds, float hoursPerSecond) =>
            (float)Math.Min(hour + Math.Max(seconds, 0.0) * hoursPerSecond, End);
    }
}
