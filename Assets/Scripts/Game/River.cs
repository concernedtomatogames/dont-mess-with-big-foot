using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The water of the river, where the forest ends in the east. Nobody gets to the other side: it always throws people back to
    /// the west, where they came from.
    /// </summary>
    public sealed class River : Water
    {
        /// <summary>Its banks aren't straight.</summary>
        const float Margin = 1f;
        const float Step = 0.2f;
        // Any more sideways than this, it would throw them far along the river.
        const float MostTurn = 60f;

        [Tooltip("Along its middle, on the map.")]
        [SerializeField] Vector2[] middle = { };
        [Tooltip("From its middle to its shore.")]
        [SerializeField] float half = 1f;

        /// <summary>For the editor.</summary>
        public void Fill(Vector2[] line, float width) => (middle, half) = (line, width);

        protected override bool IsNear(Vector3 place) => Vector2.Distance(Nearest(place, out _), Flat(place)) < half + Margin;

        protected override bool FindShore(Vector3 from, float turn, float further, out Vector3 shore)
        {
            shore = from;
            if (Mathf.Abs(turn) > MostTurn)
            {
                return false;
            }

            Nearest(from, out Vector2 along);
            Vector2 across = new Vector2(-along.y, along.x).normalized;
            across *= across.x > 0f ? -1f : 1f;
            Vector3 way = Quaternion.Euler(0f, turn, 0f) * new Vector3(across.x, 0f, across.y);
            for (float gone = 0f; gone < 4f * half; gone += Step)
            {
                if (TryGround(from + way * gone, out Vector3 below) && below.y > Level + Dry)
                {
                    return TryGround(from + way * (gone + further), out shore);
                }
            }

            return false;
        }

        static Vector2 Flat(Vector3 place) => new(place.x, place.z);

        /// <summary>The nearest point of its middle, and the way the river goes there.</summary>
        Vector2 Nearest(Vector3 place, out Vector2 along)
        {
            Vector2 at = Flat(place);
            Vector2 best = Vector2.positiveInfinity;
            along = Vector2.up;
            for (int i = 1; i < middle.Length; i++)
            {
                Vector2 way = middle[i] - middle[i - 1];
                Vector2 there = middle[i - 1] + way * Mathf.Clamp01(Vector2.Dot(at - middle[i - 1], way) / way.sqrMagnitude);
                if ((there - at).sqrMagnitude < (best - at).sqrMagnitude)
                {
                    (best, along) = (there, way);
                }
            }

            return best;
        }
    }
}
