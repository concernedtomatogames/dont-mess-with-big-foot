using UnityEngine;

namespace DontMess
{
    public enum YogurtKind : byte
    {
        Plain,
        /// <summary>From <see cref="YogurtSupply.StickyFrom"/>. Leaves a puddle that slows everyone in it.</summary>
        Sticky,
        /// <summary>From <see cref="YogurtSupply.ExplosiveFrom"/>. Launches everyone near it.</summary>
        Explosive,
        /// <summary>Only when he is berserk. Sends the whole group flying.</summary>
        Giant,
    }

    /// <summary>What each kind of yogurt does to people.</summary>
    public static class YogurtRecipe
    {
        /// <summary>Whoever is this close to where it lands gets it too, in meters.</summary>
        public static float Reach(YogurtKind kind) => kind switch
        {
            YogurtKind.Explosive => 4.5f,
            YogurtKind.Giant => 7f,
            _ => 1.15f,
        };

        /// <summary>One splash of the others only hits one person.</summary>
        public static bool HitsEveryone(YogurtKind kind) => kind is YogurtKind.Explosive or YogurtKind.Giant;

        /// <summary>How big its cup is, compared with the others.</summary>
        public static float Size(YogurtKind kind) => kind == YogurtKind.Giant ? 2.6f : 1f;

        /// <summary>Seconds that it keeps them down.</summary>
        public static float Stun(YogurtKind kind) => HitsEveryone(kind) ? 5f : PhotographerStun.Plain;

        /// <summary>How fast it sends them away, compared with plain yogurt.</summary>
        public static float Push(YogurtKind kind) => HitsEveryone(kind) ? 1.15f : 1f;

        /// <summary>How fast it sends them up, compared with plain yogurt.</summary>
        public static float Lift(YogurtKind kind) => kind switch
        {
            YogurtKind.Explosive => 1.55f,
            YogurtKind.Giant => 1.75f,
            _ => 1f,
        };

        /// <summary>How many whole turns they make in the air.</summary>
        public static int Turns(YogurtKind kind) => kind switch
        {
            YogurtKind.Explosive => 2,
            YogurtKind.Giant => 3,
            _ => 1,
        };

        /// <summary>Which way someone flies: flat, and one meter long.</summary>
        /// <param name="way">Where the yogurt was going, also flat and one meter long.</param>
        public static Vector3 PushFrom(YogurtKind kind, Vector3 splash, Vector3 feet, Vector3 way)
        {
            if (!HitsEveryone(kind))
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
