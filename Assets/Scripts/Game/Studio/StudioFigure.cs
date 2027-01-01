using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// Somebody who poses in the studio. Each character has a way to stand there, a face that goes with it and something that they do
    /// from time to time. When they change, they turn around once, or look at what they have just put on.
    /// </summary>
    [DefaultExecutionOrder(20)] // After the animation.
    public sealed class StudioFigure : MonoBehaviour
    {
        enum Change
        {
            None,
            Character,
            Hat,
            Glasses,
            Clothes,
        }

        const float BlinkShift = 0.77f;
        // Seconds from one pose to the next.
        const float ChangeTime = 0.9f;
        // The music in their head, in beats for each second.
        const float Beat = 1.85f;
        // In meters. So much lower is the head of somebody who sits.
        const float SeatedLower = 0.10f;

        [SerializeField] Figure figure;
        [SerializeField] Animator animator;
        [SerializeField] Text label;
        [Tooltip("So that they don't all do the same at the same time.")]
        [SerializeField] float shift;

        PhotographerBody.Skeleton bones;
        Transform hips;
        Transform[] eyes;
        Change change;
        float changedAt = float.NegativeInfinity;
        bool isShown;
        Transform nameTag;
        float nameHeight;

        // What a pose decides every frame. Angles are in degrees: to their left, down and towards their left shoulder.
        Expression face;
        Vector3 head;
        Vector2 gaze;

        public Figure Figure => figure;

        /// <summary>The name over their head.</summary>
        public string Name => label.text;

        void Awake()
        {
            Prepare();
            // They stand in the same animation as in the forest. The bones are moved every frame from there, so it can't stop.
            animator.SetFloat("Rate", 1f);
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        /// <summary>Learns the bones. Call it before the animator does anything.</summary>
        public void Prepare()
        {
            bones = new PhotographerBody.Skeleton(animator.transform);
            nameTag = label.GetComponentInParent<Canvas>(true).transform;
            nameHeight = nameTag.localPosition.y;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            eyes = new[] { animator.GetBoneTransform(HumanBodyBones.LeftEye), animator.GetBoneTransform(HumanBodyBones.RightEye) };
        }

        void OnEnable() => animator.SetFloat("Rate", 1f);

        void OnDisable() => isShown = false;

        public void Show(Look look, int slot, string name)
        {
            Look before = figure.Look;
            int color = before.ColorFor(slot);
            figure.Wear(look, slot);
            label.text = name;
            if (isShown && !look.Equals(before))
            {
                change = look.Character != before.Character || look.InWheelchair != before.InWheelchair ? Change.Character
                    : look.Hat != before.Hat ? Change.Hat
                    : look.Glasses != before.Glasses ? Change.Glasses
                    : look.Outfit != before.Outfit || look.ColorFor(slot) != color ? Change.Clothes : change;
                changedAt = Time.unscaledTime;
            }

            isShown = true;
        }

        void LateUpdate()
        {
            Pose(Time.unscaledTime + shift);
            if (figure.Chair != null)
            {
                // The wheels turn when they turn around.
                figure.Chair.Ride(animator.transform, false, false, Time.unscaledDeltaTime, true);
            }
        }

        /// <summary>Everything that goes on top of the animation. It must run once for each update of the animator.</summary>
        public void Pose(float time)
        {
            bool blinks = BigFootFace.BlinksAt(time + shift * BlinkShift);
            face = new Expression { Calm = FigureFace.UsualCalm, MouthClosed = 1f };
            head = Vector3.zero;
            gaze = Vector2.zero;
            Transform root = animator.transform;
            root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (figure.Chair != null)
            {
                bones.Sit(figure.Chair, 0f);
            }

            nameTag.localPosition = (nameHeight - (figure.Chair != null ? SeatedLower : 0f)) * Vector3.up;
            switch (figure.Look.Character)
            {
                case CharacterKind.Birdwatcher:
                    BeAnnoyed(time);
                    break;
                case CharacterKind.DiscoChampion:
                    Dance(time);
                    break;
                case CharacterKind.Explorer:
                    BeLost(time);
                    break;
                case CharacterKind.Painter:
                    Measure(time);
                    break;
                case CharacterKind.Rocker:
                    Comb(time);
                    break;
                default:
                    Worry(time);
                    break;
            }

            React(root);
            bones.Head.rotation = root.rotation * Quaternion.Euler(head.y, -head.x, head.z) * Quaternion.Inverse(root.rotation) * bones.Head.rotation;
            foreach (Transform eye in eyes)
            {
                eye.rotation = Quaternion.AngleAxis(-gaze.x, root.up) * Quaternion.AngleAxis(gaze.y, root.right) * eye.rotation;
            }

            if (blinks && face.Fear < 0.3f)
            {
                face.LeftEyeClosed = face.RightEyeClosed = 1f;
            }

            figure.Face.Show(face);
        }

        /// <summary>The Adventurer rubs his hands and hears something behind him again and again.</summary>
        void Worry(float time)
        {
            float cycle = Mathf.Repeat(time, 8f);
            float left = Bump(cycle, 2.6f, 3.9f);
            float right = Bump(cycle, 3.9f, 5.4f);
            head = new Vector3(38f * left - 44f * right, 4f - 5f * (left + right), 3f);
            gaze = new Vector2(9f * left - 9f * right, 0f);
            face.Fear = 0.85f * Mathf.Max(left, right);
            face.Calm *= 1f - face.Fear;
            face.MouthClosed = 1f - face.Fear;
            float rub = Mathf.Sin(time * 5.5f) * 0.014f * (1f - face.Fear);
            // The tips of their fingers tap each other.
            foreach ((Arm arm, float side) in new[] { (bones.Left, -1f), (bones.Right, 1f) })
            {
                Hold(arm, side, new Vector3(side * (0.105f + rub), -0.150f, 0.205f), new Vector3(side * -0.62f, 0.70f, 0.35f), new Vector3(side * 0.75f, 0.60f, 0.15f));
                arm.Curl(14f, 16f, 10f, 8f);
            }
        }

        /// <summary>The Birdwatcher has asked for silence three times, with her hands on her hips.</summary>
        void BeAnnoyed(float time)
        {
            float cycle = Mathf.Repeat(time, 9f);
            float no = Bump(cycle, 4f, 6.2f);
            float aside = Bump(cycle, 6.8f, 8.6f);
            head = new Vector3(16f * no * Mathf.Sin(cycle * 7f) - 12f * aside, 5f - 9f * aside, 7f);
            // Her eyes go up when somebody says something stupid.
            gaze = new Vector2(-6f * aside, -13f * aside);
            face.Calm = Mathf.Lerp(0.85f, 0.45f, aside);
            OnHip(bones.Left, -1f);
            OnHip(bones.Right, 1f);
        }

        /// <summary>The Disco Champion never stopped. One arm goes from his hip to the sky, and then he winks.</summary>
        void Dance(float time)
        {
            float beat = time * Beat;
            float cycle = Mathf.Repeat(beat, 16f);
            // Two beats up and two down, and at the end of the dance it stays up.
            float up = cycle > 10f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.PingPong(cycle, 2f) * 1.6f - 0.3f);
            float sway = Mathf.Sin(beat * Mathf.PI);
            float bob = Mathf.Abs(Mathf.Cos(beat * Mathf.PI));
            if (figure.Chair == null)
            {
                bones.Bend(0.10f + 0.12f * bob, 0f);
            }

            Transform root = bones.Root;
            bones.Chest.rotation = Quaternion.AngleAxis(6f * sway, root.forward) * Quaternion.AngleAxis(-10f * sway, root.up) * bones.Chest.rotation;
            Vector3 chest = root.InverseTransformPoint(bones.Chest.position);
            Vector3 low = new(0.16f, -0.20f, 0.20f);
            Vector3 high = new(-0.34f, 0.42f, 0.08f);
            Vector3 way = Vector3.Lerp(new Vector3(0.5f, -0.8f, 0.3f), new Vector3(-0.38f, 0.92f, 0.1f), up);
            Vector3 wrist = Vector3.Lerp(low, high, up) + new Vector3(-0.10f, 0f, 0.22f) * Mathf.Sin(up * Mathf.PI);
            bones.Left.Reach(root.TransformPoint(chest + wrist), root.rotation * way, root.rotation * new Vector3(-0.5f, 0.2f, 1f),
                root.TransformPoint(chest + new Vector3(-0.6f, -0.1f, 0.1f)));
            bones.Left.Curl(78f, 84f, 40f, 30f, 0f);
            OnHip(bones.Right, 1f);
            head = new Vector3(14f * up - 8f, 3f - 7f * up, -5f * sway);
            gaze = new Vector2(-4f * up, 0f);
            face.Calm = 0.38f;
            face.LeftEyeClosed = Bump(cycle, 12f, 13.6f);
        }

        /// <summary>The Explorer knows exactly where she is. She only has to look a little more.</summary>
        void BeLost(float time)
        {
            float cycle = Mathf.Repeat(time, 10f);
            float left = Bump(cycle, 1.5f, 4f);
            float right = Bump(cycle, 4f, 6.6f);
            float oops = Bump(cycle, 7.2f, 9f);
            head = new Vector3(36f * left - 36f * right, -6f * (left + right) + 4f * oops, 8f * (1f - left - right) - 4f);
            gaze = new Vector2(10f * left - 10f * right, -6f * (left + right));
            face.Fear = 0.45f * oops;
            face.MouthClosed = 1f - 0.8f * oops;
            // A hand on her chin, and the other one under its elbow.
            Hold(bones.Right, 1f, new Vector3(0.085f, 0.115f, 0.215f), new Vector3(-0.35f, 0.9f, -0.1f), new Vector3(0.35f, 0.2f, 1f));
            bones.Right.Curl(46f, 52f, 4f, 2f);
            Hold(bones.Left, -1f, new Vector3(0.02f, -0.155f, 0.20f), new Vector3(1f, 0.1f, 0.05f), new Vector3(0f, 0.2f, 1f));
            bones.Left.Curl(24f, 28f, 14f, 8f);
        }

        /// <summary>The Painter measures you with her thumb and one eye closed. Your proportions could be better.</summary>
        void Measure(float time)
        {
            float cycle = Mathf.Repeat(time, 9f);
            float aims = Bump(cycle, 1.2f, 6.4f);
            float doubts = Bump(cycle, 6.8f, 8.6f);
            // The thumb goes up and down a little, as if you had a height.
            float scan = Mathf.Sin(cycle * 2.4f) * 0.022f * aims;
            head = new Vector3(5f * aims - 7f * doubts, 2f + 3f * doubts, 9f * aims - 10f * doubts);
            gaze = new Vector2(3f * aims, 0f);
            face.Calm = 0.30f + 0.30f * doubts;
            face.LeftEyeClosed = Bump(cycle, 1.7f, 6.0f);
            Hold(bones.Right, 1f, Vector3.Lerp(new Vector3(0.16f, -0.10f, 0.22f), new Vector3(0.105f, 0.155f + scan, 0.315f), aims),
                new Vector3(-0.95f, 0.10f, 0.35f), new Vector3(0.30f, 0f, 1f));
            bones.Right.Curl(74f, 82f, -18f, -8f);
            OnHip(bones.Left, -1f);
        }

        /// <summary>The Rocker smooths his hair back, and then points at whoever is looking.</summary>
        void Comb(float time)
        {
            float cycle = Mathf.Repeat(time, 8f);
            float combs = Bump(cycle, 0.8f, 3.6f);
            float points = Bump(cycle, 4.4f, 6.6f);
            float stroke = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(Mathf.Max(0f, cycle - 1.1f), 1.1f) / 1.1f);
            head = new Vector3(-12f * combs + 6f * points, -5f * combs + 2f * points, -6f * combs + 7f * points);
            gaze = new Vector2(9f * combs, -3f * combs);
            face.Calm = 0.42f;
            face.LeftEyeClosed = Bump(cycle, 5.0f, 5.9f);
            Vector3 rest = new(0.20f, -0.17f, 0.17f);
            // Next to his hair, or to the brim of a hat.
            Vector3 temple = Vector3.Lerp(new Vector3(0.245f, 0.335f, 0.10f), new Vector3(0.255f, 0.345f, -0.06f), stroke);
            Vector3 ahead = new(0.13f, 0.04f, 0.34f);
            Vector3 wrist = Vector3.Lerp(Vector3.Lerp(rest, temple, combs), ahead, points);
            Vector3 fingers = Vector3.Lerp(Vector3.Lerp(new Vector3(-0.5f, 0.1f, 0.8f), new Vector3(-0.30f, 0.80f, -0.35f), combs), new Vector3(-0.15f, 0.12f, 1f), points);
            Vector3 back = Vector3.Lerp(new Vector3(0.9f, 0.3f, 0.2f), new Vector3(1f, 0.25f, 0.1f), Mathf.Max(combs, points));
            Hold(bones.Right, 1f, wrist, fingers, back);
            bones.Right.Curl(Mathf.Lerp(46f, 14f, combs), Mathf.Lerp(52f, 18f, combs), 8f, 4f);
            OnHip(bones.Left, -1f);
        }

        void React(Transform root)
        {
            float age = (Time.unscaledTime - changedAt) / ChangeTime;
            if (age >= 1f)
            {
                return;
            }

            float there = Mathf.Sin(age * Mathf.PI);
            float hop = Mathf.Max(0f, Mathf.Sin(Mathf.Min(age * 1.7f, 1f) * Mathf.PI));
            float rest = 1f - there;
            head *= rest;
            gaze *= rest;
            switch (change)
            {
                case Change.Character:
                    // Somebody else lands where the last one was.
                    float left = 1f - age;
                    root.localRotation = Quaternion.Euler(0f, 360f * left * left * left, 0f);
                    root.localPosition = 0.14f * hop * Vector3.up;
                    face.Fear = Mathf.Max(face.Fear * rest, 0.5f * left);
                    face.MouthClosed = Mathf.Min(face.MouthClosed, 1f - left);
                    break;
                case Change.Hat:
                    root.localPosition = 0.04f * hop * Vector3.up;
                    head += new Vector3(0f, -12f, 5f) * there;
                    gaze += new Vector2(0f, -16f) * there;
                    face.Calm *= rest;
                    break;
                case Change.Glasses:
                    // First from one side, then from the other, like in front of a mirror.
                    root.localPosition = 0.03f * hop * Vector3.up;
                    head += new Vector3(30f * Mathf.Sin(age * 2f * Mathf.PI), -5f * there, 4f * there);
                    face.Calm *= rest;
                    break;
                case Change.Clothes:
                    root.localPosition = 0.04f * hop * Vector3.up;
                    head += new Vector3(14f * Mathf.Sin(age * 2f * Mathf.PI), 22f * there, 0f);
                    gaze += new Vector2(0f, 12f) * there;
                    face.Calm *= rest;
                    break;
            }
        }

        /// <param name="wrist">From the chest, in the direction of the body.</param>
        void Hold(Arm arm, float side, Vector3 wrist, Vector3 fingers, Vector3 back)
        {
            Transform root = bones.Root;
            Vector3 chest = bones.Chest.position;
            arm.Reach(chest + root.rotation * wrist, root.rotation * fingers, root.rotation * back,
                chest + root.rotation * new Vector3(side * 0.55f, -0.45f, -0.05f));
        }

        void OnHip(Arm arm, float side)
        {
            Transform root = bones.Root;
            Vector3 wrist = hips.position + root.rotation * new Vector3(side * 0.225f, 0.155f, 0.01f);
            arm.Reach(wrist, root.rotation * new Vector3(side * -0.35f, -0.45f, 0.8f), root.rotation * new Vector3(side, 0.35f, 0.25f),
                bones.Chest.position + root.rotation * new Vector3(side * 0.75f, -0.18f, -0.30f));
            arm.Curl(34f, 30f, 10f, 6f);
        }

        /// <summary>From 0 to 1 and back between two moments, and it stays there most of the time.</summary>
        static float Bump(float now, float start, float end)
        {
            const float change = 0.32f;
            return Mathf.SmoothStep(0f, 1f, (now - start) / change) * Mathf.SmoothStep(0f, 1f, (end - now) / change);
        }
    }
}
