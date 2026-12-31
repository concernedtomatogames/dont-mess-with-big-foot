using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess
{
    /// <summary>
    /// A pit of the forest, in the middle of its floor. Its front looks to the ramp. It is part of the ground, so people just fall
    /// in; this is for Bigfoot, who always finds the way around it, except when he only sees who he runs after.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class Pit : MonoBehaviour
    {
        /// <summary>He jumps in from this far from its edge, in meters.</summary>
        const float Reach = 1.9f;
        /// <summary>From further away he still goes around it.</summary>
        const float Furthest = 13f;
        /// <summary>If he is lower than this over the floor, he comes down the ramp and sees it.</summary>
        const float LeastDrop = 1.4f;

        static readonly List<Pit> Everywhere = new();

        [Tooltip("Of its floor and walls, in meters.")]
        [SerializeField] float radius = 3f;

        public static IReadOnlyList<Pit> All => Everywhere;

        public Vector3 Bottom => transform.position;

        public float Radius => radius;

        /// <summary>For the editor.</summary>
        public void Fill(float size) => radius = size;

        /// <summary>The one at his feet on the straight way to someone, or null.</summary>
        public static Pit Before(Vector3 from, Vector3 to)
        {
            foreach (Pit one in Everywhere)
            {
                if (IsBefore(one.Bottom, one.radius, from, to))
                {
                    return one;
                }
            }

            return null;
        }

        /// <summary>
        /// True if a pit is the first thing in the straight way to someone, and nothing else blocks it. His map of the ground knows
        /// every pit, so without this he would always go around them.
        /// </summary>
        /// <param name="edge">The last place before it where he can stand.</param>
        public static bool IsFirst(Vector3 from, Vector3 to, out Vector3 edge)
        {
            edge = from;
            if (!NavMesh.Raycast(from, to, out NavMeshHit hit, NavMesh.AllAreas) || hit.distance > Furthest)
            {
                return false;
            }

            edge = hit.position;
            return Before(edge, to) != null;
        }

        public static bool IsBefore(Vector3 bottom, float radius, Vector3 from, Vector3 to)
        {
            var toMiddle = new Vector2(bottom.x - from.x, bottom.z - from.z);
            if (from.y - bottom.y < LeastDrop || toMiddle.magnitude > radius + Reach)
            {
                return false;
            }

            var way = new Vector2(to.x - from.x, to.z - from.z);
            float ahead = Vector2.Dot(toMiddle, way.normalized);
            // Not if he would only touch its side, or if they are on this side of it.
            return ahead > 0f && way.magnitude > ahead - radius * 0.5f && Mathf.Sqrt(Mathf.Max(0f, toMiddle.sqrMagnitude - ahead * ahead)) < radius * 0.75f;
        }

        void OnEnable() => Everywhere.Add(this);

        void OnDisable() => Everywhere.Remove(this);
    }
}
