using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>Bends two bones, like an arm or a leg, so that their end gets to a place.</summary>
    public static class TwoBones
    {
        /// <param name="bendTowards">The elbow or the knee points there.</param>
        public static void Reach(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 bendTowards)
        {
            Vector3 root = upper.position;
            float first = Vector3.Distance(root, lower.position);
            float second = Vector3.Distance(lower.position, end.position);
            Vector3 way = target - root;
            float distance = Mathf.Clamp(way.magnitude, Mathf.Abs(first - second) + 0.001f, (first + second) * 0.999f);
            way.Normalize();
            Vector3 side = Vector3.ProjectOnPlane(bendTowards - root, way).normalized;
            float along = (first * first + distance * distance - second * second) / (2f * distance);
            Vector3 joint = root + way * along + side * Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
            upper.rotation = Quaternion.FromToRotation(lower.position - root, joint - root) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, root + way * distance - lower.position) * lower.rotation;
        }
    }

    /// <summary>
    /// An arm of a human character with the skeleton of ArtSource/Adventurer/rig.py. Make it before anything moves the bones.
    /// </summary>
    public sealed class Arm
    {
        readonly Transform upper;
        readonly Transform fore;
        readonly Transform hand;
        readonly Quaternion upperRest;
        readonly Quaternion foreRest;
        readonly Quaternion handFromFrame;
        readonly List<Joint> joints = new();

        struct Joint
        {
            public Transform Bone;
            public Quaternion Rest;
            public Vector3 Axis;
            public bool IsThumb;
            public bool IsIndex;
            public bool IsTip;
        }

        public Arm(string side, IReadOnlyDictionary<string, Transform> bones, Vector3 up)
        {
            upper = bones[side + "Arm"];
            fore = bones[side + "ForeArm"];
            hand = bones[side + "Hand"];
            upperRest = upper.localRotation;
            foreRest = fore.localRotation;

            // The exporter may turn the axes of the bones, so the directions come from where the fingers are.
            Vector3 fingers = (bones[side + "HandMiddle1"].position - hand.position).normalized;
            Vector3 across = bones[side + "HandIndex1"].position - bones[side + "HandRing1"].position;
            Vector3 back = Vector3.Cross(fingers, across).normalized;
            if (Vector3.Dot(back, up) < 0f)
            {
                back = -back;
            }

            handFromFrame = Quaternion.Inverse(Quaternion.LookRotation(fingers, back)) * hand.rotation;
            foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring" })
            {
                bool thumb = finger == "Thumb";
                for (int i = 1; i <= 2; i++)
                {
                    Transform bone = bones[side + "Hand" + finger + i];
                    // The thumb closes across the palm, and the others towards it.
                    Vector3 axis = thumb ? Vector3.Cross(across, -back - across.normalized * 0.6f) : Vector3.Cross(fingers, -back);
                    joints.Add(new Joint
                    {
                        Bone = bone,
                        Rest = bone.localRotation,
                        Axis = bone.InverseTransformDirection(axis.normalized),
                        IsThumb = thumb,
                        IsIndex = finger == "Index",
                        IsTip = i == 2,
                    });
                }
            }
        }

        /// <summary>Bends the elbow towards a point so the wrist gets to its place, or as near as the arm allows.</summary>
        public void Reach(Vector3 wrist, Vector3 fingers, Vector3 back, Vector3 elbowTowards)
        {
            upper.localRotation = upperRest;
            fore.localRotation = foreRest;
            TwoBones.Reach(upper, fore, hand, wrist, elbowTowards);
            hand.rotation = Quaternion.LookRotation(fingers, back) * handFromFrame;
        }

        /// <summary>Closes the fingers, in degrees for the first and the second joint.</summary>
        /// <param name="index">How much of it the index finger does. With 0 it points at something.</param>
        public void Curl(float finger, float fingerTip, float thumb, float thumbTip, float index = 1f)
        {
            foreach (Joint joint in joints)
            {
                float angle = joint.IsThumb ? joint.IsTip ? thumbTip : thumb : joint.IsTip ? fingerTip : finger;
                joint.Bone.localRotation = joint.Rest * Quaternion.AngleAxis(joint.IsIndex ? angle * index : angle, joint.Axis);
            }
        }
    }
}
