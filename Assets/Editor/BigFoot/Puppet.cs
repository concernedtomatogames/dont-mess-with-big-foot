using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>
    /// Bigfoot as a puppet: poses him with body, hands and feet instead of bones, and records the poses as a clip.
    /// Everything is in his own space, in meters: forward is +Z and the ground is at 0.
    /// </summary>
    public sealed class Puppet : IDisposable
    {
        public const float FrameRate = 30f;

        /// <summary>The bottom of his foot, measured from the point below his ankle.</summary>
        public const float Heel = -0.32f;
        public const float Ball = 0.38f;
        const float Toe = 0.62f;
        const float AnkleHeight = 0.24f;
        const float BallHeight = 0.07f;

        // The outline of his body from above, a bit more than what the fur measures.
        const float BellyWidth = 0.69f;
        const float BellyDepth = 0.62f;

        static readonly HumanBodyBones[] LeftArmBones =
        {
            HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal,
            HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate,
        };

        readonly Animator animator;
        readonly Dictionary<HumanBodyBones, Transform> bones = new();
        readonly Dictionary<HumanBodyBones, (Vector3 position, Quaternion rotation)> rest = new();
        readonly Limb[] arms = new Limb[2];
        readonly Limb[] legs = new Limb[2];
        readonly HumanPoseHandler handler;
        readonly Vector3[] ankleRest = new Vector3[2];

        public GameObject Figure { get; }

        public Puppet()
        {
            Figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.ModelPath));
            animator = Figure.GetComponent<Animator>();
            for (HumanBodyBones bone = 0; bone < HumanBodyBones.LastBone; bone++)
            {
                Transform one = animator.GetBoneTransform(bone);
                if (one != null)
                {
                    bones[bone] = one;
                    rest[bone] = (one.position, one.rotation);
                }
            }

            for (int side = 0; side < 2; side++)
            {
                arms[side] = new Limb(Figure.transform, Of(HumanBodyBones.LeftUpperArm, side), Of(HumanBodyBones.LeftLowerArm, side),
                    Of(HumanBodyBones.LeftHand, side), Vector3.forward);
                legs[side] = new Limb(Figure.transform, Of(HumanBodyBones.LeftUpperLeg, side), Of(HumanBodyBones.LeftLowerLeg, side),
                    Of(HumanBodyBones.LeftFoot, side), Vector3.back);
                ankleRest[side] = Of(HumanBodyBones.LeftFoot, side).position;
            }

            handler = new HumanPoseHandler(animator.avatar, Figure.transform);
        }

        public void Dispose()
        {
            handler.Dispose();
            Object.DestroyImmediate(Figure);
        }

        public Transform Bone(HumanBodyBones bone) => bones[bone];

        /// <summary>Unity lists the left bones and then the right ones, or both in pairs.</summary>
        static HumanBodyBones Mirror(HumanBodyBones left) => Enum.Parse<HumanBodyBones>(left.ToString().Replace("Left", "Right"));

        Transform Of(HumanBodyBones left, int side) => bones[side == 0 ? left : Mirror(left)];

        public void Rest()
        {
            foreach ((HumanBodyBones bone, (Vector3 position, Quaternion rotation) pose) in rest.OrderBy(one => Depth(bones[one.Key])))
            {
                bones[bone].SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        static int Depth(Transform one) => one.parent == null ? 0 : 1 + Depth(one.parent);

        /// <summary>A clip made for people, without the way its body goes.</summary>
        public void Sample(AnimationClip clip, float time)
        {
            clip.SampleAnimation(Figure, time);
            Figure.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform hips = bones[HumanBodyBones.Hips];
            hips.position = new Vector3(0f, hips.position.y, 0f);
        }

        void Turn(HumanBodyBones bone, Quaternion turn)
        {
            if (bones.TryGetValue(bone, out Transform one))
            {
                one.rotation = turn * rest[bone].rotation;
            }
        }

        /// <param name="offset">From where his hips are when he stands.</param>
        public void Hips(Vector3 offset, Quaternion turn)
        {
            bones[HumanBodyBones.Hips].position = rest[HumanBodyBones.Hips].position + offset;
            Turn(HumanBodyBones.Hips, turn);
        }

        public void MoveHips(Vector3 offset)
        {
            Transform hips = bones[HumanBodyBones.Hips];
            hips.position = rest[HumanBodyBones.Hips].position + offset;
        }

        /// <summary>Bends the back little by little from the hips to the chest. The head looks where you say.</summary>
        public void Back(Quaternion hips, Quaternion chest, Quaternion head)
        {
            Turn(HumanBodyBones.Spine, Quaternion.Slerp(hips, chest, 0.35f));
            Turn(HumanBodyBones.Chest, Quaternion.Slerp(hips, chest, 0.7f));
            Turn(HumanBodyBones.UpperChest, chest);
            Turn(HumanBodyBones.Neck, Quaternion.Slerp(chest, head, 0.4f));
            Turn(HumanBodyBones.Head, head);
        }

        /// <summary>Turns the face towards the front, and keeps a share of how the clip moves the head.</summary>
        public void FaceForward(float share, float pitch)
        {
            Transform head = bones[HumanBodyBones.Head];
            Quaternion now = head.rotation * Quaternion.Inverse(rest[HumanBodyBones.Head].rotation);
            Quaternion wanted = Quaternion.Slerp(now, Quaternion.Euler(pitch, 0f, 0f), share);
            Transform neck = bones[HumanBodyBones.Neck];
            Quaternion chest = neck.rotation * Quaternion.Inverse(rest[HumanBodyBones.Neck].rotation);
            Turn(HumanBodyBones.Neck, Quaternion.Slerp(chest, wanted, 0.45f));
            Turn(HumanBodyBones.Head, wanted);
        }

        /// <summary>
        /// Puts a foot on the ground, or over it. Rolled forward it stands on its ball and the toes stay flat; rolled back
        /// it stands on its heel.
        /// </summary>
        /// <param name="sole">Where the point below the ankle would be if the foot were flat.</param>
        /// <param name="roll">Degrees. Positive lifts the heel, negative lifts the toes.</param>
        /// <param name="yaw">Degrees that the toes point outwards, from how he stands.</param>
        /// <param name="kneeUp">Sitting down, his knees point up instead of forward.</param>
        /// <returns>How far the foot is from there because the leg is too short.</returns>
        public float Foot(int side, Vector3 sole, float roll, float yaw = 0f, bool kneeUp = false)
        {
            Quaternion out_ = Quaternion.Euler(0f, side == 0 ? -yaw : yaw, 0f);
            Vector3 ankle = sole + out_ * AnkleFromSole(roll);
            Quaternion turn = out_ * Quaternion.Euler(roll, 0f, 0f);
            // His knees point a bit outwards, like his feet.
            Vector3 knee = out_ * new Vector3(side == 0 ? -0.25f : 0.25f, 0f, 1f);
            if (kneeUp)
            {
                legs[side].Reach(ankle, Vector3.up);
            }
            else
            {
                ReachOverTheFoot(side, ankle, knee, out_ * Vector3.right);
            }

            Transform foot = Of(HumanBodyBones.LeftFoot, side);
            foot.rotation = turn * rest[side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot].rotation;
            Transform toes = Of(HumanBodyBones.LeftToes, side);
            Quaternion flat = out_ * Quaternion.Euler(ToesRoll(roll), 0f, 0f);
            toes.rotation = flat * rest[side == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes].rotation;
            return Vector3.Distance(foot.position, ankle);
        }

        /// <summary>
        /// Turns the knee until the shin leans only forward or back over the foot. The ankle of a Humanoid clip can't lean to
        /// the side, so otherwise an edge of the foot would sink into the ground.
        /// </summary>
        void ReachOverTheFoot(int side, Vector3 ankle, Vector3 knee, Vector3 right)
        {
            const float most = 55f;
            const float metersPerDegree = 0.0011f;
            Transform shin = Of(HumanBodyBones.LeftLowerLeg, side);
            float best = 0f;
            float least = float.PositiveInfinity;
            for (float turn = -most; turn <= most; turn += 2.5f)
            {
                legs[side].Reach(ankle, Quaternion.Euler(0f, turn, 0f) * knee);
                float lean = Vector3.Dot(shin.position - ankle, right);
                float cost = lean * lean + turn * turn * metersPerDegree * metersPerDegree;
                if (cost < least)
                {
                    (least, best) = (cost, turn);
                }
            }

            legs[side].Reach(ankle, Quaternion.Euler(0f, best, 0f) * knee);
        }

        /// <summary>Where the ankle is over the sole when the foot rolls over its ball or its heel.</summary>
        public static Vector3 AnkleFromSole(float roll)
        {
            var pivot = new Vector3(0f, roll > 0f ? BallHeight : 0f, roll > 0f ? Ball : Heel);
            return pivot + Quaternion.Euler(roll, 0f, 0f) * (new Vector3(0f, AnkleHeight, 0f) - pivot);
        }

        /// <summary>The lowest point of a rolled foot whose ankle is here.</summary>
        public static float Lowest(Vector3 ankle, float roll)
        {
            Quaternion turn = Quaternion.Euler(roll, 0f, 0f);
            float heel = (turn * new Vector3(0f, -AnkleHeight, Heel)).y;
            if (roll <= 0f)
            {
                return ankle.y + Mathf.Min(heel, (turn * new Vector3(0f, -AnkleHeight, Toe)).y);
            }

            Quaternion toes = Quaternion.Euler(ToesRoll(roll), 0f, 0f);
            float ball = (turn * new Vector3(0f, BallHeight - AnkleHeight, Ball)).y;
            float front = ball + Mathf.Min((toes * new Vector3(0f, -BallHeight, 0f)).y, (toes * new Vector3(0f, -BallHeight, Toe - Ball)).y);
            return ankle.y + Mathf.Min(heel, front);
        }

        /// <summary>The toes stay flat when the heel goes up, but they only bend so far.</summary>
        static float ToesRoll(float roll) => Mathf.Min(roll, 0f) + Mathf.Max(0f, roll - 45f);

        /// <summary>Where the point below the ankle is when he stands.</summary>
        public Vector3 Stand(int side) => new(ankleRest[side].x, 0f, ankleRest[side].z);

        /// <param name="wrist">Where it goes.</param>
        /// <param name="elbow">The direction where the elbow goes.</param>
        /// <param name="twist">Degrees that the hand turns around the arm. Positive turns the palm forward.</param>
        /// <param name="bend">Degrees that the hand bends up, away from its palm.</param>
        /// <param name="curl">0 is an open hand and 1 a fist.</param>
        public void Hand(int side, Vector3 wrist, Vector3 elbow, float twist, float bend, float curl)
        {
            Transform shoulder = Of(HumanBodyBones.LeftShoulder, side);
            // The shoulder follows a raised arm.
            Vector3 joint = Of(HumanBodyBones.LeftUpperArm, side).position;
            float raise = Mathf.InverseLerp(0f, 0.6f, (wrist - joint).y / arms[side].Length) * 16f;
            shoulder.rotation = Quaternion.AngleAxis(side == 0 ? -raise : raise, Vector3.forward) * shoulder.rotation;
            arms[side].Reach(wrist, elbow);
            Transform hand = Of(HumanBodyBones.LeftHand, side);
            Transform forearm = Of(HumanBodyBones.LeftLowerArm, side);
            HumanBodyBones forearmName = side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
            HumanBodyBones handName = side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            Quaternion arm = forearm.rotation * Quaternion.Inverse(rest[forearmName].rotation);
            Vector3 along = side == 0 ? Vector3.left : Vector3.right;
            float mirror = side == 0 ? 1f : -1f;
            Quaternion turn = arm * Quaternion.AngleAxis(-twist * mirror, along) * Quaternion.AngleAxis(bend * -mirror, Vector3.forward);
            hand.rotation = turn * rest[handName].rotation;
            Fingers(side, curl);
        }

        public void Fingers(int side, float curl)
        {
            Transform hand = Of(HumanBodyBones.LeftHand, side);
            HumanBodyBones handName = side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            Quaternion turn = hand.rotation * Quaternion.Inverse(rest[handName].rotation);
            float mirror = side == 0 ? 1f : -1f;
            foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
            {
                for (int joint = 0; joint < 2; joint++)
                {
                    var bone = Enum.Parse<HumanBodyBones>((side == 0 ? "Left" : "Right") + finger + (joint == 0 ? "Proximal" : "Intermediate"));
                    bones[bone].rotation = turn * Quaternion.AngleAxis((4f + 62f * curl) * (joint + 1) * mirror, Vector3.forward) * rest[bone].rotation;
                }
            }

            foreach (string joint in new[] { "Proximal", "Intermediate" })
            {
                var bone = Enum.Parse<HumanBodyBones>((side == 0 ? "Left" : "Right") + "Thumb" + joint);
                bones[bone].rotation = turn * Quaternion.AngleAxis(20f * curl * mirror, Vector3.forward) * rest[bone].rotation;
            }
        }

        /// <summary>How deep an arm is inside his body, in meters. Zero or less is outside.</summary>
        public float InsideBelly(int side)
        {
            Transform spine = bones[HumanBodyBones.Chest];
            (Vector3 position, Quaternion rotation) spineRest = rest[HumanBodyBones.Chest];
            Quaternion back = spineRest.rotation * Quaternion.Inverse(spine.rotation);
            float deepest = float.NegativeInfinity;
            foreach (HumanBodyBones left in LeftArmBones)
            {
                bool finger = left is not (HumanBodyBones.LeftLowerArm or HumanBodyBones.LeftHand);
                float radius = left == HumanBodyBones.LeftLowerArm ? 0.05f : finger ? 0.08f : 0.13f;
                Vector3 at = spineRest.position + back * (Of(left, side).position - spine.position);
                if (at.y is < 0.75f or > 1.95f)
                {
                    continue;
                }

                // Narrower under the belly and at the shoulders.
                float share = at.y < 1.1f ? Mathf.Lerp(0.85f, 1f, (at.y - 0.75f) / 0.35f) : at.y > 1.6f ? Mathf.Lerp(1f, 0.8f, (at.y - 1.6f) / 0.35f) : 1f;
                var flat = new Vector2(at.x / (BellyWidth * share), at.z / (BellyDepth * share));
                float distance = (flat.magnitude - 1f) * Mathf.Min(BellyWidth, BellyDepth) * share - radius;
                deepest = Mathf.Max(deepest, -distance);
            }

            return deepest;
        }

        /// <summary>Opens an arm sideways, away from his body.</summary>
        public void OpenArm(int side, float degrees)
        {
            Transform arm = Of(HumanBodyBones.LeftUpperArm, side);
            Vector3 axis = bones[HumanBodyBones.UpperChest].rotation * Quaternion.Inverse(rest[HumanBodyBones.UpperChest].rotation) * Vector3.forward;
            arm.rotation = Quaternion.AngleAxis(side == 0 ? -degrees : degrees, axis) * arm.rotation;
        }

        /// <summary>Records the pose of every frame as a clip for his Animator. The clip keeps its GUID if it existed.</summary>
        public AnimationClip Record(string path, float length, bool loop, Action<float> pose)
        {
            int frames = Mathf.RoundToInt(length * FrameRate);
            var muscles = new AnimationCurve[HumanTrait.MuscleCount];
            for (int i = 0; i < muscles.Length; i++)
            {
                muscles[i] = new AnimationCurve();
            }

            AnimationCurve[] body = Enumerable.Range(0, 7).Select(_ => new AnimationCurve()).ToArray();
            var human = new HumanPose();
            Quaternion before = Quaternion.identity;
            for (int frame = 0; frame <= frames; frame++)
            {
                float time = length * frame / frames;
                Rest();
                // The last frame of a loop is the first one again.
                pose(loop && frame == frames ? 0f : time);
                handler.GetHumanPose(ref human);
                for (int i = 0; i < muscles.Length; i++)
                {
                    muscles[i].AddKey(time, human.muscles[i]);
                }

                Quaternion turn = human.bodyRotation;
                if (Quaternion.Dot(before, turn) < 0f)
                {
                    turn = new Quaternion(-turn.x, -turn.y, -turn.z, -turn.w);
                }

                before = turn;
                float[] values = { human.bodyPosition.x, human.bodyPosition.y, human.bodyPosition.z, turn.x, turn.y, turn.z, turn.w };
                for (int i = 0; i < values.Length; i++)
                {
                    body[i].AddKey(time, values[i]);
                }
            }

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }

            clip.ClearCurves();
            clip.frameRate = FrameRate;
            for (int i = 0; i < muscles.Length; i++)
            {
                Smooth(muscles[i], loop);
                clip.SetCurve("", typeof(Animator), CurveName(HumanTrait.MuscleName[i]), muscles[i]);
            }

            string[] names = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            for (int i = 0; i < names.Length; i++)
            {
                Smooth(body[i], loop);
                clip.SetCurve("", typeof(Animator), names[i], body[i]);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            // The body moves inside the pose. The game moves him, not the clip.
            settings.loopBlendOrientation = settings.loopBlendPositionY = settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = settings.keepOriginalPositionY = settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, path);
            }

            EditorUtility.SetDirty(clip);
            return clip;
        }

        static void Smooth(AnimationCurve curve, bool loop)
        {
            Keyframe[] keys = curve.keys;
            int last = keys.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                int before = i > 0 ? i - 1 : loop ? last - 1 : 0;
                int after = i < last ? i + 1 : loop ? 1 : last;
                float span = (i > 0 || loop ? 1f : 0f) + (i < last || loop ? 1f : 0f);
                float tangent = (keys[after].value - keys[before].value) / Mathf.Max(span, 1f) * last / Mathf.Max(keys[last].time, 1e-4f);
                keys[i].inTangent = keys[i].outTangent = tangent;
            }

            curve.keys = keys;
        }

        /// <summary>Unity calls the muscles of the fingers in a different way inside a clip.</summary>
        static string CurveName(string muscle)
        {
            foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            {
                foreach (string side in new[] { "Left", "Right" })
                {
                    if (muscle.StartsWith(side + " " + finger + " "))
                    {
                        return side + "Hand." + finger + "." + muscle[(side.Length + finger.Length + 2)..];
                    }
                }
            }

            return muscle;
        }
    }
}
