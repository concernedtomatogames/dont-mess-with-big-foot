using UnityEngine;

namespace DontMess
{
    /// <summary>What Bigfoot can see and hear. Trees, rocks, walls and bushes block his eyes, but not his ears.</summary>
    public static class BigFootSenses
    {
        /// <summary>From his feet to his eyes.</summary>
        public const float EyeHeight = 2.55f;

        /// <summary>By day.</summary>
        public const float SightRange = 40f;
        public const float SightRangeAtNight = 26f;
        /// <summary>He sees this many degrees to each side of where he looks.</summary>
        public const float HalfCone = 60f;
        /// <summary>This close he notices someone at his side too, but never behind his back.</summary>
        public const float CloseRange = 5f;
        public const float CloseHalfCone = 100f;

        /// <summary>From this far he can tell that something in the grass is a photo.</summary>
        public const float PhotoRange = 18f;

        /// <summary>How far he sees at this hour, in the weather of the match.</summary>
        public static float SightAt(float hour) => SightAt(hour, Weather.Now);

        public static float SightAt(float hour, Weather weather) =>
            Mathf.Lerp(SightRange, SightRangeAtNight, DayTime.Darkness(hour)) * weather.SightShare;

        /// <summary>True if the point is in front of his eyes. Something may still be in between.</summary>
        public static bool InCone(Vector3 eyes, Vector3 looks, Vector3 point, float sight = SightRange)
        {
            Vector3 way = point - eyes;
            var flat = new Vector3(way.x, 0f, way.z);
            float distance = flat.magnitude;
            if (distance > sight)
            {
                return false;
            }

            looks.y = 0f;
            float angle = Vector3.Angle(looks, flat);
            return angle <= HalfCone || (distance <= CloseRange && angle <= CloseHalfCone);
        }

        /// <summary>True if nothing blocks the view between two points.</summary>
        public static bool IsClear(Vector3 eyes, Vector3 point) =>
            // Bushes are triggers.
            !Physics.Linecast(eyes, point, Layers.BlocksSight, QueryTriggerInteraction.Collide);

        public static bool SeesPhoto(Vector3 eyes, Vector3 looks, Vector3 photo, float sight = SightRange) =>
            InCone(eyes, looks, photo, sight) && Vector3.Distance(eyes, photo) <= PhotoRange * sight / SightRange && IsClear(eyes, photo + Vector3.up * 0.25f);

        /// <summary>How much of a person he sees: 0 is nothing, and 1 their head, chest and legs.</summary>
        public static float ShareSeen(Vector3 eyes, Vector3 looks, Vector3 feet, float height, float sight = SightRange)
        {
            if (!InCone(eyes, looks, feet, sight))
            {
                return 0f;
            }

            int seen = 0;
            for (int part = 0; part < 3; part++)
            {
                Vector3 point = feet + Vector3.up * (height * (part == 0 ? 0.92f : part == 1 ? 0.6f : 0.25f));
                if (IsClear(eyes, point))
                {
                    seen++;
                }
            }

            return seen / 3f;
        }

        /// <summary>
        /// How fast he realizes that it is a person, in shares per second: at 1 he is sure. Close by it is immediate, and
        /// far away someone who crouches has a lot of time.
        /// </summary>
        public static float Suspicion(float shareSeen, float distance, Stance stance, float sight = SightRange)
        {
            if (shareSeen <= 0f || distance > sight)
            {
                return 0f;
            }

            float near = 1f - Mathf.InverseLerp(4f, sight, distance);
            float pace = Mathf.Lerp(0.16f, 5f, near * near * near);
            float moves = stance switch
            {
                Stance.Crouching => 0.45f,
                Stance.Sprinting => 1.6f,
                Stance.Airborne => 1.6f,
                _ => 1f,
            };
            return pace * moves * Mathf.Lerp(0.45f, 1f, shareSeen);
        }

        public static bool Hears(Vector3 ears, Vector3 noise, float reach) => (noise - ears).sqrMagnitude <= reach * reach;

        /// <summary>Where he thinks the noise was. The further away, the bigger his mistake.</summary>
        /// <param name="error">A random point in a circle of radius 1.</param>
        public static Vector3 Guess(Vector3 ears, Vector3 noise, Vector2 error)
        {
            float mistake = Mathf.Min(Vector3.Distance(ears, noise) * 0.15f, 3f);
            return noise + new Vector3(error.x, 0f, error.y) * mistake;
        }
    }
}
