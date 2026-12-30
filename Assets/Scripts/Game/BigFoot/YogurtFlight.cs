using UnityEngine;

namespace DontMess
{
    /// <summary>The path of a thrown yogurt. It depends only on how it starts, so every computer draws the same one.</summary>
    public static class YogurtFlight
    {
        public const float Gravity = -13f;
        const float Speed = 15f;
        const float ShortestFlight = 0.22f;
        const float Radius = 0.16f;

        /// <summary>Seconds from one point to the other.</summary>
        public static float Duration(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            way.y = 0f;
            return Mathf.Max(way.magnitude / Speed, ShortestFlight);
        }

        /// <summary>How to throw it so that it goes through the target.</summary>
        public static Vector3 Velocity(Vector3 from, Vector3 to)
        {
            float time = Duration(from, to);
            Vector3 velocity = (to - from) / time;
            velocity.y -= 0.5f * Gravity * time;
            return velocity;
        }

        public static Vector3 At(Vector3 from, Vector3 velocity, float time) =>
            from + velocity * time + Vector3.up * (0.5f * Gravity * time * time);

        /// <summary>True if nothing solid is on the way to the target. Yogurt flies through the leaves of a bush.</summary>
        public static bool IsClear(Vector3 from, Vector3 to)
        {
            const int steps = 6;
            float time = Duration(from, to);
            Vector3 velocity = Velocity(from, to);
            Vector3 before = from;
            // The last bit may touch the ground where they stand.
            for (int i = 1; i <= steps; i++)
            {
                Vector3 next = At(from, velocity, time * 0.95f * i / steps);
                if (Hits(before, next, out _))
                {
                    return false;
                }

                before = next;
            }

            return true;
        }

        /// <summary>Something solid between two points of the path.</summary>
        public static bool Hits(Vector3 from, Vector3 to, out RaycastHit hit)
        {
            Vector3 way = to - from;
            return Physics.SphereCast(from, Radius, way.normalized, out hit, way.magnitude, 1 << Layers.World, QueryTriggerInteraction.Ignore);
        }
    }
}
