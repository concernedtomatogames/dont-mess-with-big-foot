using UnityEngine;

namespace DontMess
{
    public enum YogurtKind : byte
    {
        Plain,
        /// <summary>From noon. Leaves a puddle that slows everyone in it.</summary>
        Sticky,
        /// <summary>From nightfall. Launches everyone near it.</summary>
        Explosive,
    }

    /// <summary>What each kind of yogurt does to people.</summary>
    public static class YogurtRecipe
    {
        /// <summary>Whoever is this close to where it lands gets it too, in meters.</summary>
        public static float Reach(YogurtKind kind) => kind == YogurtKind.Explosive ? 4.5f : 1.15f;

        /// <summary>One splash of the others only hits one person.</summary>
        public static bool HitsEveryone(YogurtKind kind) => kind == YogurtKind.Explosive;

        /// <summary>Seconds that it keeps them down.</summary>
        public static float Stun(YogurtKind kind) => kind == YogurtKind.Explosive ? 5f : PhotographerStun.Plain;

        /// <summary>How fast it sends them away, compared with plain yogurt.</summary>
        public static float Push(YogurtKind kind) => kind == YogurtKind.Explosive ? 1.15f : 1f;

        /// <summary>How fast it sends them up, compared with plain yogurt.</summary>
        public static float Lift(YogurtKind kind) => kind == YogurtKind.Explosive ? 1.55f : 1f;

        /// <summary>Which way someone flies: flat, and one meter long.</summary>
        /// <param name="way">Where the yogurt was going, also flat and one meter long.</param>
        public static Vector3 PushFrom(YogurtKind kind, Vector3 splash, Vector3 feet, Vector3 way)
        {
            if (kind != YogurtKind.Explosive)
            {
                return way;
            }

            // Away from the blast, but whoever has it on their chest flies where the yogurt was going.
            Vector3 away = feet - splash;
            away.y = 0f;
            return Vector3.Slerp(way, away.sqrMagnitude > 0.01f ? away.normalized : way, Mathf.InverseLerp(0.3f, 1f, away.magnitude)).normalized;
        }
    }
}
