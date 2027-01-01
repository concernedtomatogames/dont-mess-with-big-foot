using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The two things that he does without a clip: he falls on his back, and he bends down to pet his dog. It goes on top
    /// of standing still, and everyone sees the same because it follows the clock of the match.
    /// </summary>
    [DefaultExecutionOrder(5)] // After BigFootAnimation has put his feet on the ground.
    [RequireComponent(typeof(BigFootAnimation))]
    public sealed class BigFootTricks : MonoBehaviour
    {
        /// <summary>How long each thing takes, in seconds.</summary>
        public const float Slip = 3.4f;
        public const float Admire = BigFootMoves.Celebrate;
        public const float Argue = 4.4f;
        public const float PetDog = 4.5f;
        public const float Rage = 2f * BigFootMoves.Stomp + BigFootMoves.Notice;
        /// <summary>How long he is in the air, and all of it: the fall, on his back, and a look around.</summary>
        public const float PitFall = 0.6f;
        public const float InPit = Slip + BigFootMoves.Search;

        const float FallTime = 0.45f;
        const float RiseTime = 0.9f;
        // He is thick, so his hips don't touch the ground when he lies on it.
        const float LyingHeight = 0.55f;
        const float Hop = 0.35f;
        const float BendTime = 0.6f;
        const float BendDepth = 0.9f;
        // The top of them, from the dog.
        static readonly Vector3 DogHead = new(0f, 0.50f, 0.17f);
        static readonly Vector3 DogBack = new(0f, 0.40f, -0.08f);
        const float PalmLength = 0.22f;
        const float PalmHeight = 0.10f;

        BigFoot self;
        Transform hips;
        Transform spine;
        Transform hand;
        readonly Transform[] feet = new Transform[2];
        readonly Limb[] legs = new Limb[2];
        Limb arm;
        FloppyLimbs limbs;

        /// <summary>Seconds that he spends on something that interests him.</summary>
        public static float LengthOf(BigFootState state) => state switch
        {
            BigFootState.Admire => Admire,
            BigFootState.Argue => Argue,
            BigFootState.PetDog => PetDog,
            BigFootState.Slip => Slip,
            BigFootState.InPit => InPit,
            _ => 0f,
        };

        /// <summary>From 0, standing, to 1, on his back.</summary>
        public static float DownAt(float time) =>
            Mathf.SmoothStep(0f, 1f, time / FallTime) * Mathf.SmoothStep(1f, 0f, (time - (Slip - RiseTime)) / RiseTime);

        /// <summary>From 0, standing, to 1, with his hand on the dog.</summary>
        public static float BentAt(float time) =>
            Mathf.SmoothStep(0f, 1f, time / BendTime) * Mathf.SmoothStep(1f, 0f, (time - (PetDog - BendTime)) / BendTime);

        void Awake()
        {
            self = GetComponent<BigFoot>();
            var animator = GetComponent<Animator>();
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            feet[0] = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            feet[1] = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            // He is still in the pose of his model.
            legs[0] = new Limb(transform, animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), feet[0], Vector3.back);
            legs[1] = new Limb(transform, animator.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                animator.GetBoneTransform(HumanBodyBones.RightLowerLeg), feet[1], Vector3.back);
            arm = new Limb(transform, animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                animator.GetBoneTransform(HumanBodyBones.RightLowerArm), hand, Vector3.forward);
            limbs = new FloppyLimbs(animator);
        }

        void LateUpdate()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            if (self.State == BigFootState.Slip || (self.State == BigFootState.InPit && self.Since < Slip))
            {
                Fall(self.Since);
            }
            else if (self.State == BigFootState.PetDog)
            {
                Bend(self.Since);
            }
        }

        void Fall(float time)
        {
            float down = DownAt(time);
            float fallen = Mathf.Clamp01(time / FallTime);
            float height = hips.position.y - transform.position.y;
            Vector3 lies = transform.position + transform.forward * 0.6f + Vector3.up * LyingHeight;
            // His feet go up first, as in a cartoon.
            hips.position = Vector3.Lerp(hips.position, lies, down)
                + Vector3.up * (Mathf.Sin(fallen * Mathf.PI) * Hop * Mathf.Min(height, 1f));
            hips.rotation = Quaternion.AngleAxis(-88f * down, transform.right) * hips.rotation;
            limbs.Flop(time, Mathf.Lerp(1f, 0.3f, fallen) * Mathf.Clamp01(down * 2f), 1f - fallen);
        }

        void Bend(float time)
        {
            float bent = BentAt(time);
            Vector3 left = feet[0].position;
            Vector3 right = feet[1].position;
            Quaternion leftTurn = feet[0].rotation;
            Quaternion rightTurn = feet[1].rotation;
            hips.position -= (Vector3.up * BendDepth + transform.forward * 0.3f) * bent;
            spine.rotation = Quaternion.AngleAxis(42f * bent, transform.right) * spine.rotation;
            legs[0].Reach(left, transform.forward - transform.right * 0.3f);
            legs[1].Reach(right, transform.forward + transform.right * 0.3f);
            feet[0].rotation = leftTurn;
            feet[1].rotation = rightTurn;

            // From its head to its back, again and again. His palm goes on from the wrist.
            float stroke = 0.5f - 0.5f * Mathf.Cos(time * 5f);
            Vector3 fur = Dog.Current != null
                ? Dog.Current.Figure.TransformPoint(Vector3.Lerp(DogHead, DogBack, stroke))
                : transform.TransformPoint(new Vector3(0.2f, 0.5f, 1.3f));
            Vector3 wrist = fur - transform.forward * PalmLength + Vector3.up * PalmHeight;
            arm.Reach(Vector3.Lerp(hand.position, wrist, bent), transform.right - transform.forward * 0.4f);
        }
    }
}
