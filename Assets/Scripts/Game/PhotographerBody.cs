using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// How the others see a photographer: they walk, run and crouch, look where the player looks, and carry the camera in the
    /// right hand and the photos in the left, turned so that everyone can see them. Or they do all of that in a <see cref="Wheelchair"/>.
    /// </summary>
    [DefaultExecutionOrder(20)] // After the animation, and after everything has moved.
    public sealed class PhotographerBody : NetworkBehaviour
    {
        const float PhotoScale = 1.5f;
        const float Smooth = 10f;
        /// <summary>Faster than this, the legs of a runner are a blur, so they slide a little instead.</summary>
        const float MostRate = 2.5f;

        static readonly int PaceId = Animator.StringToHash("Pace");
        static readonly int RateId = Animator.StringToHash("Rate");

        // From the chest, in the direction of the body. Rotations in degrees.
        static readonly Pose CameraLow = At(0.150f, 0.030f, 0.270f, 22f, -14f, 0f);
        static readonly Pose PhotosLow = At(-0.185f, -0.010f, 0.280f, -12f, -14f, 8f);
        static readonly Pose PhotosClose = At(-0.060f, 0.080f, 0.300f, 20f, 185f, 0f);
        /// <summary>Whoever curves their back in a wheelchair has the head where the camera would be.</summary>
        static readonly Vector3 CameraBelowHead = new(0.06f, -0.13f, 0.02f);
        // From the middle between the eyes, in the direction they look. The eyepiece is on the left of the camera.
        static readonly Pose CameraUp = At(0.075f, -0.030f, 0.175f, 0f, 0f, 0f);

        [SerializeField] Animator animator;
        [SerializeField] HeldItems items;
        [Tooltip("How fast the walk goes by itself, in meters per second.")]
        [SerializeField] float walkClipSpeed = 1f;
        [SerializeField] float runClipSpeed = 3f;

        PhotographerMovement movement;
        PhotographerStun stun;
        Film film;
        CameraDamage damage;
        CameraFlash flash;
        PhotographerView view;
        CameraInHand cameraInHand;
        PhotoHand photos;
        DistractionHand distractions;
        PhotographerWheelchair wheels;
        Skeleton bones;
        Vector3 lastPosition;
        float speed;
        float raising;
        float looking;
        float tuck;

        /// <summary>For whatever else they hold.</summary>
        public Skeleton Bones => bones;

        static Pose At(float x, float y, float z, float pitch, float yaw, float roll) =>
            new(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, roll));

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            stun = GetComponent<PhotographerStun>();
            film = GetComponent<Film>();
            damage = GetComponent<CameraDamage>();
            flash = GetComponent<CameraFlash>();
            view = GetComponent<PhotographerView>();
            cameraInHand = GetComponent<CameraInHand>();
            photos = GetComponent<PhotoHand>();
            distractions = GetComponent<DistractionHand>();
            wheels = GetComponent<PhotographerWheelchair>();
            bones = new Skeleton(animator.transform);
            // The bones are moved every frame starting from the animation, so the animation can't stop.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        public override void OnNetworkSpawn()
        {
            lastPosition = transform.position;
        }

        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            // From where they are, so it is the same for the player and for the others.
            float time = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 step = transform.InverseTransformVector(transform.position - lastPosition);
            lastPosition = transform.position;
            step.y = 0f;
            float now = Mathf.Min(step.magnitude / time, 12f) * (step.z < -0.3f * step.magnitude ? -1f : 1f);
            // Nobody runs through the air.
            speed = Mathf.Lerp(speed, stun.IsStunned ? 0f : now, 1f - Mathf.Exp(-Smooth * time));

            float fast = Mathf.Abs(speed);
            // Their walk is almost a run, because the clips take short steps.
            float pace = fast < 0.8f ? fast / 0.8f : 1f + Mathf.InverseLerp(0.8f, Speeds.PhotographerWalk * 1.15f, fast);
            float natural = Mathf.Lerp(walkClipSpeed, runClipSpeed, pace - 1f);
            // In a wheelchair they only breathe, and the wheels do the rest.
            bool still = wheels.IsUsed || fast < 0.1f;
            animator.SetFloat(PaceId, wheels.IsUsed ? 0f : pace);
            animator.SetFloat(RateId, still ? 1f : Mathf.Clamp(speed / natural, -MostRate, MostRate));

            raising = Mathf.MoveTowards(raising, cameraInHand.IsRaised ? 1f : 0f, time / 0.2f);
            looking = Mathf.MoveTowards(looking, photos.IsLooking && !cameraInHand.IsRaised ? 1f : 0f, time / 0.2f);
            tuck = Mathf.MoveTowards(tuck, movement.Stance == Stance.Airborne ? 1f : 0f, time / 0.12f);
        }

        void LateUpdate()
        {
            if (IsSpawned)
            {
                items.Display.Show(film.Left, damage.Cracks, flash.IsOn);
            }

            // While they tumble, PhotographerStun moves the body.
            if (IsSpawned && stun.IsStunned)
            {
                items.KeepPhotos(photos.Count);
                if (wheels.Chair != null)
                {
                    bones.Sit(wheels.Chair, 0f);
                }
            }
            else if (IsSpawned)
            {
                Place(bones, items, view.Crouch, tuck, movement.Pitch, raising, looking,
                    distractions.IsHolding ? Array.Empty<PhotoPrint>() : photos.Prints, wheels.Chair);
            }
        }

        /// <summary>Everything that goes on top of the animation. It must run once for each update of the animator.</summary>
        /// <param name="chair">The wheelchair they sit on, or null if they stand on their feet.</param>
        public static void Place(Skeleton bones, HeldItems items, float crouch, float tuck, float pitch, float raising, float looking,
            IReadOnlyList<PhotoPrint> photos, Wheelchair chair = null)
        {
            Transform root = bones.Root;
            Quaternion body = root.rotation;
            float low = Mathf.SmoothStep(0f, 1f, crouch);
            if (chair != null)
            {
                bones.Sit(chair, low);
            }
            else
            {
                bones.Bend(low, tuck);
            }

            // The back leans a little and the head does the rest.
            float up = Mathf.SmoothStep(0f, 1f, raising);
            Vector3 side = root.right;
            bones.Chest.rotation = Quaternion.AngleAxis(pitch * 0.25f + low * 24f, side) * bones.Chest.rotation;
            bones.Head.rotation = Quaternion.AngleAxis(pitch * 0.55f - low * (chair != null ? 62f : 26f), side) * bones.Head.rotation;

            Vector3 chest = bones.Chest.position;
            Quaternion aim = body * Quaternion.Euler(pitch * 0.8f, 0f, 0f);
            float close = Mathf.SmoothStep(0f, 1f, looking);
            Vector3 cameraLow = CameraLow.position + (chair != null ? CameraBelowHead * low : Vector3.zero);
            Vector3 cameraPlace = Vector3.Lerp(chest + body * cameraLow, bones.Eyes + aim * CameraUp.position, up);
            Quaternion cameraTurn = Quaternion.Slerp(body * CameraLow.rotation, aim * CameraUp.rotation, up);
            items.PlaceCamera(cameraPlace, cameraTurn);
            // On its right side: the fingers go around the front and the thumb stays behind.
            Vector3 wrist = cameraPlace + cameraTurn * new Vector3(0.094f, -0.045f, -0.068f);
            bones.Right.Reach(wrist, cameraTurn * new Vector3(-0.12f, 0.42f, 1f), cameraTurn * new Vector3(1f, 0.1f, 0.1f),
                wrist + body * new Vector3(0.35f, -0.7f, -0.5f));
            bones.Right.Curl(38f, 44f, 18f, 12f);

            Vector3 photosPlace = chest + body * Vector3.Lerp(PhotosLow.position, PhotosClose.position, close);
            Quaternion photosTurn = body * Quaternion.Slerp(PhotosLow.rotation, PhotosClose.rotation, close);
            items.PlacePhotos(photosPlace, photosTurn, photos, 0f, -1, 0f, PhotoScale);
            if (photos.Count > 0)
            {
                // The fingers are behind the photos and the thumb is in front of them.
                wrist = photosPlace + photosTurn * new Vector3(0f, -0.085f, -0.030f);
                bones.Left.Reach(wrist, photosTurn * new Vector3(0f, 1f, 0.02f), photosTurn * new Vector3(0f, 0.05f, -1f),
                    wrist + body * new Vector3(-0.35f, -0.7f, -0.4f));
                bones.Left.Curl(10f, 14f, 26f, 20f);
            }
            else if (chair != null)
            {
                // It would hang into the wheel, so it rests on the leg.
                Quaternion seat = chair.transform.rotation;
                wrist = chair.transform.TransformPoint(Wheelchair.Lap);
                bones.Left.Reach(wrist, seat * new Vector3(0.12f, -0.22f, 1f), seat * new Vector3(0f, 1f, 0.22f),
                    wrist + body * new Vector3(-0.5f, 0.1f, -0.4f));
                bones.Left.Curl(16f, 22f, 12f, 10f);
            }
        }

        /// <summary>The bones that this moves. Make it before the animator does anything.</summary>
        public sealed class Skeleton
        {
            readonly Transform hips;
            readonly Transform[] back;
            readonly Transform[] legs;
            readonly Transform[] eyes;
            readonly Quaternion hipsRest;
            readonly Quaternion[] feetRest;

            public Skeleton(Transform root)
            {
                Root = root;
                var found = new Dictionary<string, Transform>();
                foreach (Transform one in root.GetComponentsInChildren<Transform>(true))
                {
                    found.TryAdd(one.name, one);
                }

                hips = found["Hips"];
                back = new[] { found["Spine"], found["Spine1"] };
                Chest = found["Spine2"];
                Head = found["Head"];
                eyes = new[] { found["LeftEye"], found["RightEye"] };
                legs = Array.ConvertAll(new[] { "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot" }, name => found[name]);
                hipsRest = Quaternion.Inverse(root.rotation) * hips.rotation;
                feetRest = new[] { Quaternion.Inverse(root.rotation) * legs[2].rotation, Quaternion.Inverse(root.rotation) * legs[5].rotation };
                Left = new Arm("Left", found, root.up);
                Right = new Arm("Right", found, root.up);
            }

            public Transform Root { get; }

            public Transform Chest { get; }

            public Transform Head { get; }

            public Arm Left { get; }

            public Arm Right { get; }

            public Vector3 Eyes => (eyes[0].position + eyes[1].position) / 2f;

            /// <summary>Puts them on the seat with their feet on the plate. To crouch they curve their back and lower their head.</summary>
            public void Sit(Wheelchair chair, float crouch)
            {
                Transform seat = chair.transform;
                hips.rotation = seat.rotation * hipsRest;
                hips.position += seat.TransformPoint(Wheelchair.Seat) - (legs[0].position + legs[3].position) / 2f;

                // The chair follows the ground and where they go, and they stay upright and look where they want.
                Quaternion upright = Quaternion.Slerp(Quaternion.identity, Root.rotation * Quaternion.Inverse(seat.rotation), 0.8f);
                Quaternion lean = Quaternion.AngleAxis(chair.Lean.x + crouch * 24f, Root.right) * Quaternion.AngleAxis(-chair.Lean.y, Root.forward);
                back[0].rotation = lean * upright * back[0].rotation;
                back[1].rotation = Quaternion.AngleAxis(crouch * 24f, Root.right) * back[1].rotation;

                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    Vector3 ankle = Vector3.Scale(Wheelchair.Ankle, new Vector3(side, 1f, 1f));
                    TwoBones.Reach(legs[i * 3], legs[i * 3 + 1], legs[i * 3 + 2], seat.TransformPoint(ankle),
                        seat.TransformPoint(ankle + new Vector3(side * 0.02f, 1f, 0.6f)));
                    legs[i * 3 + 2].rotation = seat.rotation * Quaternion.AngleAxis(-4f, Vector3.right) * feetRest[i];
                }
            }

            /// <summary>Lowers the hips and keeps the feet where the animation has them, or pulls the feet up in a jump.</summary>
            public void Bend(float crouch, float tuck)
            {
                if (crouch <= 0f && tuck <= 0f)
                {
                    return;
                }

                var feet = new[] { legs[2].position, legs[5].position };
                var turns = new[] { legs[2].rotation, legs[5].rotation };
                hips.position += Root.rotation * new Vector3(0f, -0.34f, -0.10f) * crouch;
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    // Wider apart when low, and one in front of the other in the air.
                    Vector3 foot = feet[i] + Root.rotation * (new Vector3(side * 0.045f, 0f, side * -0.06f) * crouch
                        + new Vector3(0f, i == 0 ? 0.20f : 0.12f, i == 0 ? 0.10f : -0.14f) * tuck);
                    Vector3 knee = foot + Root.rotation * new Vector3(side * 0.25f, 0.4f, 1.5f);
                    TwoBones.Reach(legs[i * 3], legs[i * 3 + 1], legs[i * 3 + 2], foot, knee);
                    legs[i * 3 + 2].rotation = Quaternion.AngleAxis((i == 0 ? 12f : 28f) * tuck, Root.right) * turns[i];
                }
            }
        }
    }
}
