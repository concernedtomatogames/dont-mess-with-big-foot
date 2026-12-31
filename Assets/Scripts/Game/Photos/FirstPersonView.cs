using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// The camera and the photos as the player who carries them sees them, on their computer only. There are no hands, on
    /// purpose. Everything is small and very close to the eye, so it never sinks into a tree.
    /// </summary>
    [DefaultExecutionOrder(20)] // After the camera is in its place.
    public sealed class FirstPersonView : NetworkBehaviour
    {
        const float Scale = 0.5f;

        // From the eye, before making it small. Rotations in degrees.
        static readonly Pose Lowered = At(0.185f, -0.150f, 0.350f, 8f, -24f, 7f);
        static readonly Pose AtTheEye = At(0.055f, -0.026f, 0.130f, 0f, 0f, 0f);
        static readonly Pose Aside = At(0.270f, -0.230f, 0.350f, 14f, -30f, 10f);
        // The photos look at the player, so they are turned around.
        static readonly Pose Photos = At(-0.205f, -0.150f, 0.330f, 14f, 190f, 7f);
        static readonly Pose PhotosUp = At(0f, -0.108f, 0.300f, 8f, 180f, 0f);
        static readonly Pose PhotosAway = At(-0.260f, -0.420f, 0.250f, 0f, 190f, 7f);

        [SerializeField] HeldItems itemsPrefab;

        PhotographerMovement movement;
        PhotographerView body;
        CameraInHand cameraInHand;
        PhotoHand photos;
        DistractionHand distractions;
        PhotographerStun stun;
        Film film;
        CameraDamage damage;
        CameraFlash flash;
        HeldItems items;
        Renderer[] parts;
        bool visible = true;
        float looking;
        float holding;
        float standOut;
        int chosen = -1;
        Vector2 sway;
        Vector2 swaySpeed;
        Quaternion lastView;
        readonly List<PhotoPrint> shown = new();

        /// <summary>For the playtests.</summary>
        public bool IsVisible => items != null && visible;

        static Pose At(float x, float y, float z, float pitch, float yaw, float roll) =>
            new(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, roll));

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            body = GetComponent<PhotographerView>();
            cameraInHand = GetComponent<CameraInHand>();
            photos = GetComponent<PhotoHand>();
            distractions = GetComponent<DistractionHand>();
            stun = GetComponent<PhotographerStun>();
            film = GetComponent<Film>();
            damage = GetComponent<CameraDamage>();
            flash = GetComponent<CameraFlash>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner)
            {
                return;
            }

            items = Instantiate(itemsPrefab, Camera.main.transform);
            SetUp(items);
            GetComponent<PhotographerLook>().Dress(items);
            parts = items.GetComponentsInChildren<Renderer>(true);
            lastView = Camera.main.transform.rotation;
        }

        public override void OnNetworkDespawn()
        {
            if (items != null)
            {
                Destroy(items.gameObject);
            }
        }

        /// <summary>For things that are a child of the eye.</summary>
        public static void SetUp(HeldItems items)
        {
            items.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            items.transform.localScale = Vector3.one * Scale;
            foreach (Renderer part in items.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        void LateUpdate()
        {
            if (items == null)
            {
                return;
            }

            // With the camera at the eye, only the viewfinder shows. While they tumble, they see
            // themselves from outside, and before and after the match, the van.
            SetVisible(!cameraInHand.IsAtTheEye && !stun.IsSeenFromOutside && !MatchFlow.HidesHands);
            float time = Time.deltaTime;
            looking = Mathf.MoveTowards(looking, photos.IsLooking ? 1f : 0f, time / 0.18f);
            holding = Mathf.MoveTowards(holding, photos.Count > 0 && !distractions.IsHolding ? 1f : 0f, time / 0.25f);
            if (photos.IsLooking && chosen != photos.Chosen)
            {
                chosen = photos.Chosen;
                standOut = 0f;
            }

            standOut = Mathf.MoveTowards(standOut, photos.IsLooking ? 1f : 0f, time / 0.12f);
            Swing(time);
            if (!visible)
            {
                return;
            }

            items.Display.Show(film.Left, damage.Cracks, flash.IsOn);
            // While the last photo goes away, it still shows.
            if (photos.Count > 0)
            {
                shown.Clear();
                shown.AddRange(photos.Prints);
            }
            else
            {
                // Once it is in the van, nobody needs its print and the album throws it away.
                shown.RemoveAll(one => one.Texture == null);
            }

            float step = body.Walked * PhotographerView.Steps * Mathf.PI;
            float speed = Mathf.Clamp01(new Vector2(movement.Velocity.x, movement.Velocity.z).magnitude / Speeds.PhotographerSprint);
            var bob = new Vector3(Mathf.Sin(step) * 0.012f, -Mathf.Abs(Mathf.Cos(step)) * 0.014f, 0f) * speed;
            bob.y += Mathf.Sin(Time.time * 1.6f) * 0.0022f;
            Place(items, cameraInHand.Raising, looking, holding, shown, chosen, Mathf.SmoothStep(0f, 1f, standOut), bob, sway);
        }

        /// <summary>The whole pose of what they carry. Everything goes from 0 to 1.</summary>
        public static void Place(HeldItems items, float raising, float looking, float holding, IReadOnlyList<PhotoPrint> photos,
            int chosen, float standOut, Vector3 bob, Vector2 sway)
        {
            float up = Mathf.SmoothStep(0f, 1f, raising);
            float close = Mathf.SmoothStep(0f, 1f, looking);
            Quaternion late = Quaternion.Euler(sway.y, sway.x, sway.x * 0.6f);

            Pose camera = Blend(Blend(Lowered, Aside, close), AtTheEye, up);
            Pose print = Blend(Blend(PhotosAway, Photos, Mathf.SmoothStep(0f, 1f, holding)), PhotosUp, close);
            print = Blend(print, PhotosAway, up);
            Transform eye = items.transform.parent;
            Vector3 cameraPlace = late * (camera.position + bob * (1f - up)) * Scale;
            Vector3 printPlace = late * (print.position + new Vector3(-bob.x, bob.y, 0f)) * Scale;

            items.PlaceCamera(eye.TransformPoint(cameraPlace), eye.rotation * late * camera.rotation);
            items.PlacePhotos(eye.TransformPoint(printPlace), eye.rotation * late * print.rotation, photos, close, chosen,
                standOut, Mathf.Lerp(1.1f, 1.2f, close));
        }

        static Pose Blend(Pose from, Pose to, float share) =>
            new(Vector3.Lerp(from.position, to.position, share), Quaternion.Slerp(from.rotation, to.rotation, share));

        // Whatever they carry arrives a little later than the eyes.
        void Swing(float time)
        {
            Quaternion now = Camera.main.transform.rotation;
            Vector3 turned = (Quaternion.Inverse(lastView) * now).eulerAngles;
            lastView = now;
            var turn = new Vector2(Mathf.DeltaAngle(0f, turned.y), Mathf.DeltaAngle(0f, turned.x));
            sway = Vector2.ClampMagnitude(sway - turn * 0.35f, 7f);
            sway = Vector2.SmoothDamp(sway, Vector2.zero, ref swaySpeed, 0.11f, float.PositiveInfinity, Mathf.Max(time, 0.0001f));
        }

        void SetVisible(bool wanted)
        {
            if (visible == wanted)
            {
                return;
            }

            visible = wanted;
            foreach (Renderer part in parts)
            {
                part.enabled = wanted;
            }
        }
    }
}
