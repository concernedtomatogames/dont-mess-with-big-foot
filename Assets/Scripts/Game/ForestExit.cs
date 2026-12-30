using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The open side of the forest, where the road goes home. Whoever walks out that way remembers why they came and turns
    /// around. It looks towards the forest.
    /// </summary>
    public sealed class ForestExit : MonoBehaviour
    {
        /// <summary>How far they walk back, in meters.</summary>
        const float WayBack = 3f;

        /// <summary>The one in the scene, or null.</summary>
        public static ForestExit Current { get; private set; }

        [TextArea] [SerializeField] string thought = "I can't leave yet. I still have to prove that Bigfoot exists!";

        public string Thought => thought;

        /// <summary>The direction of the forest, in degrees.</summary>
        public float WayIn => transform.eulerAngles.y;

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        public bool IsLeaving(Vector3 position) => Inside(position) < 0f;

        public bool IsBack(Vector3 position) => Inside(position) > WayBack;

        float Inside(Vector3 position) => Vector3.Dot(position - transform.position, transform.forward);
    }
}
