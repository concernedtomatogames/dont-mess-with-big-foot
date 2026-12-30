using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// An arm or a leg of a character: two bones and what hangs from them. It puts its end where you ask, and bends at the
    /// joint like a real one. Make it while the character is in its rest pose.
    /// </summary>
    public sealed class Limb
    {
        readonly Transform upper;
        readonly Transform lower;
        readonly Transform end;
        readonly float upperLength;
        readonly float lowerLength;
        readonly Quaternion upperRest;
        readonly Quaternion lowerRest;

        /// <param name="root">The character. Directions are its own.</param>
        /// <param name="bends">Where the lower half goes when the limb bends: forward for an arm, back for a leg.</param>
        public Limb(Transform root, Transform upper, Transform lower, Transform end, Vector3 bends)
        {
            this.upper = upper;
            this.lower = lower;
            this.end = end;
            Vector3 upperWay = lower.position - upper.position;
            Vector3 lowerWay = end.position - lower.position;
            upperLength = upperWay.magnitude;
            lowerLength = lowerWay.magnitude;
            Vector3 hinge = Vector3.Cross(upperWay, root.TransformDirection(bends));
            upperRest = Quaternion.Inverse(Quaternion.LookRotation(upperWay, hinge)) * upper.rotation;
            lowerRest = Quaternion.Inverse(Quaternion.LookRotation(lowerWay, hinge)) * lower.rotation;
        }

        public float Length => upperLength + lowerLength;

        /// <summary>Everything in world space.</summary>
        /// <param name="target">Where the end goes, or as close as the limb reaches.</param>
        /// <param name="joint">The direction where the elbow or the knee goes.</param>
        public void Reach(Vector3 target, Vector3 joint)
        {
            Vector3 from = upper.position;
            Vector3 way = target - from;
            float distance = Mathf.Clamp(way.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.02f, Length * 0.999f);
            way = way.normalized;
            Vector3 side = Vector3.ProjectOnPlane(joint, way).normalized;
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float out_ = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 upperWay = way * along + side * out_;
            Vector3 lowerWay = way * distance - upperWay;
            // The joint sticks out on one side, so the lower half bends towards the other.
            Vector3 hinge = Vector3.Cross(way, -side);
            upper.rotation = Quaternion.LookRotation(upperWay, hinge) * upperRest;
            lower.rotation = Quaternion.LookRotation(lowerWay, hinge) * lowerRest;
        }

        /// <summary>Moves the end and keeps its rotation and the direction of the joint.</summary>
        public void Shift(Vector3 offset)
        {
            Quaternion turn = end.rotation;
            Vector3 middle = (upper.position + end.position) * 0.5f;
            Vector3 joint = lower.position - middle;
            Reach(end.position + offset, joint);
            end.rotation = turn;
        }
    }
}
