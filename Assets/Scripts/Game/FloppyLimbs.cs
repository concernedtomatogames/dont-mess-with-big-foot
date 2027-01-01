using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Arms and legs that swing around while someone flies through the air. It only works with a Humanoid skeleton, and
    /// does nothing with others.
    /// </summary>
    public sealed class FloppyLimbs
    {
        static readonly (HumanBodyBones bone, float degrees)[] Joints =
        {
            (HumanBodyBones.LeftUpperArm, 75f), (HumanBodyBones.RightUpperArm, 75f), (HumanBodyBones.LeftLowerArm, 45f),
            (HumanBodyBones.RightLowerArm, 45f), (HumanBodyBones.LeftUpperLeg, 50f), (HumanBodyBones.RightUpperLeg, 50f),
            (HumanBodyBones.LeftLowerLeg, 45f), (HumanBodyBones.RightLowerLeg, 45f), (HumanBodyBones.Head, 28f),
            (HumanBodyBones.Spine, 16f),
        };

        readonly Transform[] bones = new Transform[Joints.Length];
        readonly Quaternion[] poses = new Quaternion[Joints.Length];
        readonly Quaternion[] flopped = new Quaternion[Joints.Length];

        /// <summary>The bone of their chest, or null without a Humanoid skeleton.</summary>
        public Transform Chest => bones[^1];

        public FloppyLimbs(Animator animator)
        {
            if (animator == null || !animator.isHuman)
            {
                return;
            }

            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = animator.GetBoneTransform(Joints[i].bone);
            }
        }

        static bool IsLeg(HumanBodyBones bone) => bone is HumanBodyBones.LeftUpperLeg or HumanBodyBones.RightUpperLeg
            or HumanBodyBones.LeftLowerLeg or HumanBodyBones.RightLowerLeg;

        /// <summary>Call it every frame, after the animation.</summary>
        /// <param name="amount">0 leaves the pose as it is.</param>
        /// <param name="speed">1 while they fly and 0 when they lie still.</param>
        /// <param name="legs">False keeps their legs as they are, like on a wheelchair.</param>
        public void Flop(float time, float amount, float speed, bool legs = true)
        {
            // It slows down without jumping back: this is the integral of a speed that goes to zero.
            float phase = 9f * (time - 0.5f * (1f - speed) * time);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null || (!legs && IsLeg(Joints[i].bone)))
                {
                    continue;
                }

                // An Animator that nobody sees doesn't move the bones, and the turns would add up.
                if (bones[i].localRotation != flopped[i])
                {
                    poses[i] = bones[i].localRotation;
                }

                float degrees = Joints[i].degrees * amount;
                float x = Mathf.PerlinNoise(phase * 0.35f, i * 7.3f) * 2f - 1f;
                float y = Mathf.PerlinNoise(i * 5.1f, phase * 0.35f) * 2f - 1f;
                flopped[i] = poses[i] * Quaternion.Euler(x * degrees, y * degrees * 0.4f, (x - y) * degrees * 0.6f);
                bones[i].localRotation = flopped[i];
            }
        }
    }
}
