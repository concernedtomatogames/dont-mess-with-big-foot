using UnityEngine;

namespace DontMess
{
    /// <summary>The only place to bank photos. See <see cref="ProofMeter"/>.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Van : MonoBehaviour
    {
        /// <summary>How far from its sides someone can deliver their photos, in meters.</summary>
        public const float Reach = 2.2f;

        Collider body;

        /// <summary>The one in the scene, or null.</summary>
        public static Van Current { get; private set; }

        void Awake() => body = GetComponent<Collider>();

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <param name="feet">Where someone stands. They don't have to look at the van, because they may be in a hurry.</param>
        /// <param name="slack">More meters, to allow for a slow connection.</param>
        public bool IsInReach(Vector3 feet, float slack = 0f) => DistanceTo(feet) <= Reach + slack;

        /// <summary>From its nearest side, in meters.</summary>
        public float DistanceTo(Vector3 place) => Vector3.Distance(body.ClosestPoint(place), place);
    }
}
