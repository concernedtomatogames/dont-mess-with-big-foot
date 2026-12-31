using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// How far a voice carries. Every microphone gives other numbers, so it only matters how much louder someone is than when
    /// they talk normally.
    /// </summary>
    public static class VoiceLoudness
    {
        /// <summary>For Bigfoot's ears, in meters.</summary>
        public const float Talking = 8f;
        public const float Shouting = 25f;
        const float Whispering = 1.5f;

        /// <summary>Decibels below or above a normal voice.</summary>
        const float Silent = -18f;
        const float Loudest = 15f;

        /// <summary>Of a normal voice, until the player calibrates their microphone.</summary>
        public const float UsualLevel = -30f;
        public const float LowestLevel = -60f;
        public const float HighestLevel = -5f;

        /// <summary>0 is as loud as a microphone can hear, and silence is around -80.</summary>
        public static float Decibels(float[] samples, int count)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                sum += samples[i] * samples[i];
            }

            return 10f * Mathf.Log10(Mathf.Max(sum / Mathf.Max(count, 1), 1e-8f));
        }

        /// <param name="normal">The level of this player when they talk normally.</param>
        /// <returns>Zero if he can't hear it even next to him.</returns>
        public static float Reach(float decibels, float normal)
        {
            float louder = decibels - normal;
            if (louder <= Silent)
            {
                return 0f;
            }

            return louder < 0f
                ? Mathf.Lerp(Talking, Whispering, louder / Silent)
                : Mathf.Lerp(Talking, Shouting, louder / Loudest);
        }
    }
}
