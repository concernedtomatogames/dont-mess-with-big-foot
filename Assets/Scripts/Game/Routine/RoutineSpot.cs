using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// A place of the scene where Bigfoot does something of his routine. He stands here and looks to its front. The editor's
    /// RoutinePlaces makes them.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class RoutineSpot : MonoBehaviour
    {
        static readonly List<RoutineSpot> Everywhere = new();

        [SerializeField] BigFootState activity;
        [Tooltip("Where he sits, or empty. His feet can't walk there, so he stands in front of it first.")]
        [SerializeField] Transform seat;
        [Tooltip("What he takes from here, if he comes to gather.")]
        [SerializeField] Ingredient ingredient;

        public static IReadOnlyList<RoutineSpot> All => Everywhere;

        public BigFootState Activity => activity;

        public Transform Seat => seat;

        public Ingredient Ingredient => ingredient;

        /// <summary>For the editor.</summary>
        public void Fill(BigFootState what, Transform sitsOn)
        {
            activity = what;
            seat = sitsOn;
        }

        /// <summary>For the editor.</summary>
        public void Fill(Ingredient what)
        {
            activity = BigFootState.Gathering;
            ingredient = what;
        }

        /// <summary>The nearest one for this, or null.</summary>
        public static RoutineSpot Nearest(BigFootState what, Vector3 from)
        {
            RoutineSpot nearest = null;
            float best = float.PositiveInfinity;
            foreach (RoutineSpot one in Everywhere)
            {
                float distance = (one.transform.position - from).sqrMagnitude;
                if (one.activity == what && distance < best)
                {
                    (nearest, best) = (one, distance);
                }
            }

            return nearest;
        }

        void OnEnable() => Everywhere.Add(this);

        void OnDisable() => Everywhere.Remove(this);
    }
}
