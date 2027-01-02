using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The water of the lake or of the river. Whoever walks in gets thrown back to the shore, see <see cref="PhotographerStun"/>.
    /// It also keeps photos out of the water, where nobody could get them.
    /// </summary>
    public abstract class Water : MonoBehaviour
    {
        /// <summary>They can get their feet wet, but not go deeper than this, in meters.</summary>
        public const float Deep = 0.3f;

        /// <summary>From the water to where someone lands.</summary>
        const float Beach = 1.6f;
        /// <summary>The ground is dry when it is this much higher than the water.</summary>
        protected const float Dry = 0.06f;
        const float BodyRadius = 0.5f;

        static readonly List<Water> all = new();

        [SerializeField] Collider ground;
        [Tooltip("Makes water of the drops of plain yogurt.")]
        [SerializeField] Color drops = Color.white;

        public float Level => transform.position.y;

        public Color Drops => drops;

        protected virtual void OnEnable() => all.Add(this);

        protected virtual void OnDisable() => all.Remove(this);

        /// <summary>The one that these feet are too deep in, or null.</summary>
        public static Water With(Vector3 feet) => all.Find(one => one.IsIn(feet));

        /// <summary>The one that is or was here, however deep, or null.</summary>
        public static Water Around(Vector3 place) => all.Find(one => one.IsNear(place));

        /// <summary>The same place, or the nearest dry one if it is in any water.</summary>
        public static Vector3 KeepDry(Vector3 place)
        {
            foreach (Water one in all)
            {
                place = one.OutOfWater(place);
            }

            return place;
        }

        /// <summary>Further away than this it is land, even in the dips that are lower than the water.</summary>
        protected abstract bool IsNear(Vector3 place);

        /// <summary>Goes straight to the shore until the ground is dry, and then a bit more.</summary>
        /// <param name="turn">Degrees away from the shortest way.</param>
        protected abstract bool FindShore(Vector3 from, float turn, float further, out Vector3 shore);

        /// <summary>True for feet that are too deep in the water.</summary>
        public bool IsIn(Vector3 feet) => feet.y < Level - Deep && IsNear(feet);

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
            bool isDry = !IsNear(place) || !TryGround(place, out Vector3 below) || below.y > Level + Dry;
            return !isDry && FindShore(place, 0f, 0.4f, out Vector3 shore) ? shore : place;
        }

        // Only the ground itself: a rock or the boat is not the shore.
        protected bool TryGround(Vector3 place, out Vector3 below)
        {
            bool found = ground.Raycast(new Ray(new Vector3(place.x, Level + 40f, place.z), Vector3.down), out RaycastHit hit, 80f);
            below = found ? hit.point : place;
            return found;
        }

        static bool HasRoom(Vector3 feet) =>
            !Physics.CheckCapsule(feet + Vector3.up * (BodyRadius + 0.25f), feet + Vector3.up * 1.7f, BodyRadius, 1 << Layers.World, QueryTriggerInteraction.Ignore);
    }
}
