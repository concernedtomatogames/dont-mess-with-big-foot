using UnityEngine;

namespace DontMess
{
    /// <summary>The water of the lake. It throws people back to the shore that is nearest to them.</summary>
    public sealed class Lake : Water
    {
        // Its shore is at about 0.94 of its size.
        const float Edge = 1.15f;
        const float Step = 0.01f;

        [Tooltip("From its middle to its shore, to the east and to the north.")]
        [SerializeField] Vector2 half = Vector2.one;

        /// <summary>The one in the scene, or null.</summary>
        public static Lake Current { get; private set; }

        /// <summary>For the editor.</summary>
        public void Fill(Vector2 shape) => half = shape;

        protected override void OnEnable()
        {
            base.OnEnable();
            Current = this;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>The edge of the water on the side of this place.</summary>
        /// <param name="further">Meters from the edge, outwards. Less than 0 is in the water.</param>
        public bool TryFindEdge(Vector3 near, float further, out Vector3 edge)
        {
            Vector2 way = Offset(near);
            way = way.sqrMagnitude > 0.0001f ? way.normalized : Vector2.up;
            return FindShore(At(Vector2.Scale(way, half) * 0.5f), 0f, further, out edge);
        }

        protected override bool IsNear(Vector3 place) => Offset(place).magnitude < Edge;

        // Straight out from the middle.
        protected override bool FindShore(Vector3 from, float turn, float further, out Vector3 shore)
        {
            Vector2 offset = Offset(from);
            Vector2 way = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.up;
            way = Quaternion.Euler(0f, 0f, turn) * way;
            Vector2 out_ = Vector2.Scale(way, half);
            for (float share = offset.magnitude; share < Edge; share += Step)
            {
                if (TryGround(At(out_ * share), out Vector3 below) && below.y > Level + Dry)
                {
                    return TryGround(At(out_ * share + out_.normalized * further), out shore);
                }
            }

            shore = from;
            return false;
        }

        /// <summary>1 on its shore and 0 in its middle.</summary>
        Vector2 Offset(Vector3 place)
        {
            Vector3 away = place - transform.position;
            return new Vector2(away.x / half.x, away.z / half.y);
        }

        Vector3 At(Vector2 fromMiddle) => transform.position + new Vector3(fromMiddle.x, 0f, fromMiddle.y);
    }
}
