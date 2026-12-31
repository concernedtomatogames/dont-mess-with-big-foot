using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The water of the lake. Whoever walks in gets thrown back to the shore, see <see cref="PhotographerStun"/>. It also keeps
    /// photos out of the water, where nobody could get them.
    /// </summary>
    public sealed class Lake : MonoBehaviour
    {
        /// <summary>They can get their feet wet, but not go deeper than this, in meters.</summary>
        public const float Deep = 0.3f;

        /// <summary>From the water to where someone lands.</summary>
        const float Beach = 1.6f;
        const float Dry = 0.06f;
        // Its shore is at about 0.94 of its size. Further away than this it is land, even in the dips that are lower than the water.
        const float Edge = 1.15f;
        const float Step = 0.01f;
        const float BodyRadius = 0.5f;

        [Tooltip("From its middle to its shore, to the east and to the north.")]
        [SerializeField] Vector2 half = Vector2.one;
        [SerializeField] Collider ground;
        [Tooltip("Makes water of the drops of plain yogurt.")]
        [SerializeField] Color drops = Color.white;

        /// <summary>The one in the scene, or null.</summary>
        public static Lake Current { get; private set; }

        public float Level => transform.position.y;

        public Color Drops => drops;

        /// <summary>For the editor.</summary>
        public void Fill(Vector2 shape) => half = shape;

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>True for feet that are too deep in the water.</summary>
        public bool IsIn(Vector3 feet) => feet.y < Level - Deep && Offset(feet).magnitude < Edge;

        /// <summary>The nearest place on the shore with room for someone to land.</summary>
        public Vector3 ShoreFrom(Vector3 place)
        {
            for (float turn = 0f; turn <= 180f; turn += 10f)
            {
                foreach (float side in new[] { turn, -turn })
                {
                    if (FindShore(place, side, Beach, out Vector3 shore) && HasRoom(shore))
                    {
                        return shore;
                    }
                }
            }

            FindShore(place, 0f, Beach, out Vector3 nearest);
            return nearest;
        }

        /// <summary>The same place, or the nearest dry one if it is in the water.</summary>
        public Vector3 OutOfWater(Vector3 place)
        {
            bool isDry = Offset(place).magnitude > Edge || !TryGround(place, out Vector3 below) || below.y > Level + Dry;
            return !isDry && FindShore(place, 0f, 0.4f, out Vector3 shore) ? shore : place;
        }

        /// <summary>Goes straight out from the middle until the ground is dry, and then a bit more.</summary>
        bool FindShore(Vector3 from, float turn, float further, out Vector3 shore)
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

        // Only the ground itself: a rock or the boat is not the shore.
        bool TryGround(Vector3 place, out Vector3 below)
        {
            bool found = ground.Raycast(new Ray(new Vector3(place.x, Level + 40f, place.z), Vector3.down), out RaycastHit hit, 80f);
            below = found ? hit.point : place;
            return found;
        }

        static bool HasRoom(Vector3 feet) =>
            !Physics.CheckCapsule(feet + Vector3.up * (BodyRadius + 0.25f), feet + Vector3.up * 1.7f, BodyRadius, 1 << Layers.World, QueryTriggerInteraction.Ignore);
    }
}
