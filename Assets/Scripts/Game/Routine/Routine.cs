using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Chooses what Bigfoot does next in his own life, from the table "Daily routine" in GDD.md. It doesn't touch the scene, so
    /// it can be tested without one. Only the host has one.
    /// </summary>
    public sealed class Routine
    {
        /// <summary>Everything he does when nothing worries him. A walk is <see cref="BigFootState.Wander"/>.</summary>
        public static readonly IReadOnlyList<BigFootState> Everything = new[]
        {
            BigFootState.Wander, BigFootState.Watering, BigFootState.MakingYogurt, BigFootState.WatchingTv, BigFootState.Dancing,
            BigFootState.Sleeping,
        };

        /// <summary>He makes yogurt after this many walks, when he has what he needs for it.</summary>
        public const int WalksForYogurt = 2;

        // Around sunset.
        const float DanceFrom = 17f;
        const float DanceUntil = 19.3f;
        // Something this far away is only worth the walk now and then.
        const float Far = 150f;
        const float ShareWhenFar = 0.35f;

        readonly HashSet<BigFootState> doneToday = new();
        BigFootState last = BigFootState.Wander;
        int walks;

        /// <summary>What he will do now.</summary>
        /// <param name="hour">From <see cref="DayTime"/>.</param>
        /// <param name="distance">Meters to the place for each thing, or infinity if there is none.</param>
        /// <param name="roll">A random number from 0 to 1.</param>
        public BigFootState Next(float hour, Func<BigFootState, float> distance, float roll)
        {
            float total = 0f;
            foreach (BigFootState one in Everything)
            {
                total += Weight(one, hour, distance);
            }

            float left = Mathf.Clamp01(roll) * total;
            foreach (BigFootState one in Everything)
            {
                float weight = Weight(one, hour, distance);
                if (weight > 0f && left < weight)
                {
                    return one;
                }

                left -= weight;
            }

            return BigFootState.Wander;
        }

        /// <summary>He did it, at least for a while.</summary>
        public void Did(BigFootState what)
        {
            last = what;
            if (what == BigFootState.Wander)
            {
                walks++;
                return;
            }

            doneToday.Add(what);
            if (what == BigFootState.MakingYogurt)
            {
                walks = 0;
            }
        }

        /// <summary>True if the GDD has him doing it at this hour.</summary>
        public static bool IsTimeFor(BigFootState what, float hour) => what switch
        {
            BigFootState.Watering => hour < DayTime.Noon,
            BigFootState.WatchingTv => hour >= DayTime.Noon,
            BigFootState.Dancing => hour is >= DanceFrom and < DanceUntil,
            BigFootState.Wander or BigFootState.MakingYogurt or BigFootState.Sleeping => true,
            _ => false,
        };

        /// <summary>How long it takes him, once he is there.</summary>
        /// <param name="roll">A random number from 0 to 1.</param>
        public static float Seconds(BigFootState what, float roll) => what switch
        {
            BigFootState.Watering => Mathf.Lerp(20f, 28f, roll),
            // Whole turns of what he does at the machine.
            BigFootState.MakingYogurt => BigFootMoves.Yogurt * (roll < 0.5f ? 2f : 3f) + 2.5f,
            BigFootState.WatchingTv => Mathf.Lerp(35f, 50f, roll),
            BigFootState.Dancing => Mathf.Lerp(18f, 24f, roll),
            BigFootState.Sleeping => Mathf.Lerp(35f, 45f, roll),
            // A rest at the end of a walk.
            _ => Mathf.Lerp(4f, 9f, roll),
        };

        float Weight(BigFootState what, float hour, Func<BigFootState, float> distance)
        {
            if (what == BigFootState.Wander)
            {
                return 3f;
            }

            if (what == last || !IsTimeFor(what, hour))
            {
                return 0f;
            }

            float weight = what switch
            {
                BigFootState.Watering => 4f,
                BigFootState.MakingYogurt => walks >= WalksForYogurt ? 3f : 0f,
                BigFootState.WatchingTv => hour < DayTime.Nightfall ? 2f : 4f,
                // The rare ones, at most once a day.
                BigFootState.Dancing => doneToday.Contains(what) ? 0f : 1.5f,
                BigFootState.Sleeping => doneToday.Contains(what) ? 0f : 0.35f,
                _ => 0f,
            };
            float away = distance(what);
            return float.IsInfinity(away) ? 0f : weight * Mathf.Lerp(1f, ShareWhenFar, away / Far);
        }
    }
}
