using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>Raises the Polaroid, zooms, and takes photos. The photo is scored on the computer of whoever takes it.</summary>
    [DefaultExecutionOrder(10)] // After PhotographerView has put the camera in its place for this frame.
    public sealed class CameraInHand : NetworkBehaviour, IReportsFacts
    {
        const float ZoomStep = 1.25f;
        const float ZoomTime = 0.09f;
        const float RaiseTime = 0.2f;
        const float NormalView = 60f;
        const float ViewfinderView = 55f;
        const CameraKind Unknown = (CameraKind)byte.MaxValue;

        /// <summary>How long the lens takes to close and open again after each photo.</summary>
        public const float LensTime = 1f;

        [SerializeField] CameraArt art;
        [SerializeField] PhotoRules rules;

        readonly NetworkVariable<bool> raised = new(writePerm: NetworkVariableWritePermission.Owner);

        // Whoever holds it says which one it is.
        readonly NetworkVariable<CameraKind> kind = new(Unknown, writePerm: NetworkVariableWritePermission.Owner);

        PhotographerMovement movement;
        PhotographerStun stun;
        PhotoHand hand;
        Film film;
        CameraDamage damage;
        CameraFlash flash;
        float wantedZoom = 1f;
        float zoomSpeed;
        float shotAt = float.NegativeInfinity;
        bool shoot;

        /// <summary>The player wants it at the eye. Everyone knows.</summary>
        public bool IsRaised => raised.Value;

        /// <summary>The camera they brought. It doesn't change during a match.</summary>
        public CameraModel Model => CameraModel.Of(kind.Value != Unknown ? kind.Value : Packed);

        // Until their computer says it, the others know it from the studio. So nobody sees another camera first.
        CameraKind Packed => Studio.Current != null ? Studio.Current.CameraOf(OwnerClientId) : CameraKind.Standard;

        /// <summary>From 0, at the chest, to 1, at the eye. Only for the owner.</summary>
        public float Raising { get; private set; }

        /// <summary>The whole view is the viewfinder.</summary>
        public bool IsAtTheEye => Raising >= 1f;

        public float Zoom { get; private set; } = 1f;

        /// <summary>The score of the last photo, or null.</summary>
        public PhotoScore LastScore { get; private set; }

        public bool IsLensBusy => Time.time - shotAt < LensTime;

        public PhotoRules Rules => rules;

        /// <summary>The vertical angle of the view, in degrees.</summary>
        public float FieldOfView
        {
            get
            {
                float view = Mathf.Lerp(NormalView, ViewfinderView, Mathf.SmoothStep(0f, 1f, Raising));
                float zoom = Mathf.Lerp(1f, Zoom, Raising);
                return 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(view * 0.5f * Mathf.Deg2Rad) / zoom);
            }
        }

        /// <summary>How much the hands shake with the camera at the eye, in degrees.</summary>
        public Vector3 Shake
        {
            get
            {
                (float strength, float speed) = movement.Stance switch
                {
                    Stance.Sprinting => (2.6f, 7.5f),
                    Stance.Airborne => (1.6f, 5f),
                    Stance.Crouching => (0.05f, 0.5f),
                    _ => movement.Velocity.sqrMagnitude > 10f ? (0.45f, 3f) : (0.14f, 0.7f),
                };
                float time = Time.time * speed;
                return new Vector3(Wave(time, 0.3f), Wave(time, 7.7f), Wave(time, 15.1f) * 0.8f) * (strength * Raising * Model.Shaking);

                static float Wave(float time, float row) => Mathf.PerlinNoise(time, row) * 2f - 1f;
            }
        }

        /// <summary>
        /// What the player sees of <see cref="Shake"/>. Without the screen shake, nothing. But the hands still shake: the photo
        /// comes out where they really pointed, so the setting is easier on the eyes and not on the points.
        /// </summary>
        public Vector3 SeenShake => Preferences.ScreenShake ? Shake : Vector3.zero;

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            stun = GetComponent<PhotographerStun>();
            hand = GetComponent<PhotoHand>();
            film = GetComponent<Film>();
            damage = GetComponent<CameraDamage>();
            flash = GetComponent<CameraFlash>();
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["camera"] = IsRaised ? "raised" : "lowered";
            facts["model"] = Model.Kind.ToString();
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                kind.Value = CameraModel.Chosen;
                StartCoroutine(PhotoRehearsal.Run(art, rules));
            }
        }

        public override void OnNetworkDespawn()
        {
            // The match can end with the camera at the eye.
            if (IsOwner && Viewfinder.Current != null)
            {
                Viewfinder.Current.Show(0f, 1f, 1f);
            }
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            PlayerControls controls = movement.Controls;
            if (movement.IsGoingBack || stun.IsStunned)
            {
                // Raised with one press, it would come up again by itself afterwards.
                controls.RaiseCamera.LetGo();
            }

            bool wants = controls.RaiseCamera.IsPressed() && !movement.IsGoingBack && !stun.IsStunned;
            if (raised.Value != wants)
            {
                raised.Value = wants;
            }

            Raising = Mathf.MoveTowards(Raising, wants ? 1f : 0f, Time.deltaTime / RaiseTime);
            if (wants)
            {
                if (controls.Next.WasPressedThisFrame())
                {
                    wantedZoom = Mathf.Min(Model.MaxZoom, wantedZoom * ZoomStep);
                }

                if (controls.Previous.WasPressedThisFrame())
                {
                    wantedZoom = Mathf.Max(1f, wantedZoom / ZoomStep);
                }
            }
            else if (Raising <= 0f)
            {
                wantedZoom = Zoom = 1f;
            }

            Zoom = Mathf.SmoothDamp(Zoom, wantedZoom, ref zoomSpeed, ZoomTime);
            shoot = IsAtTheEye && !IsLensBusy && controls.Primary.WasPressedThisFrame();
            if (shoot && (film.IsEmpty || damage.IsBroken))
            {
                shoot = false;
                // Only a click, so they know that the button works and the camera doesn't.
                Effects.PlayAt(art.empty, Camera.main.transform.position, 0.7f);
            }
        }

        // Everything has moved, and the camera draws next. So the score is for exactly what the photo shows.
        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (shoot)
            {
                shoot = false;
                if (!Preferences.ScreenShake)
                {
                    // Only in this frame, which is the one of the photo. The lens closes right after it.
                    Camera.main.transform.rotation *= Quaternion.Euler(Shake);
                }

                Shoot(Camera.main);
            }

            if (Viewfinder.Current != null)
            {
                Viewfinder.Current.Show(Raising, Zoom, (Time.time - shotAt) / LensTime);
                if (Viewfinder.Current.IsVisible)
                {
                    Vector2? sun = PhotoLight.TryFindSun(Camera.main, out Vector2 place) ? place : null;
                    Viewfinder.Current.ShowCamera(film.Left, damage.Cracks, damage.IsBroken, damage.CanBeRepaired, flash.IsOn, sun);
                }
            }
        }

        void Shoot(Camera view)
        {
            PhotoFacts facts = BigFootBody.Current != null ? BigFootBody.Current.Look(view) : default;
            facts.Stance = movement.Stance;
            facts.Shaking = Model.Shaking;
            facts.TimesSeen = PhotoRepeats.TimesSeen(facts.Activity, OwnerClientId);
            YogurtLens yogurt = YogurtLens.Current != null && YogurtLens.Current.IsDirty ? YogurtLens.Current : null;
            facts.YogurtOnLens = yogurt != null;
            facts.Night = PhotoLight.IsNight;
            facts.TooDark = PhotoLight.IsTooDark(PhotoLight.Hour, flash.IsOn, facts.Distance, Model.FlashRange);
            facts.SunInLens = PhotoLight.TryFindSun(view, out Vector2 sun);
            facts.PointsOfTheSame = PhotoRepeats.PointsOfTheSame(facts.View, facts.Activity, facts.Night, OwnerClientId, rules);
            LastScore = PhotoScore.Of(facts, rules);

            Vector2 blur = movement.Stance switch
            {
                Stance.Sprinting => new Vector2(0.045f, 0.02f),
                Stance.Airborne => new Vector2(0.004f, 0.03f),
                _ => Vector2.zero,
            };
            RenderTexture image = PhotoCapture.Take(view, art.capture, blur * Model.Shaking, facts.SunInLens ? sun : null);
            film.Use();
            PhotoPrint print = hand.Take(LastScore, facts.View, image, yogurt);
            shotAt = Time.time;
            PlayShutter(flash.IsOn);
            ShutterRpc(flash.IsOn);
            if (ScoreFeedback.Current != null)
            {
                ScoreFeedback.Current.Show(LastScore, print, hand.LastTaken);
            }
        }

        [Rpc(SendTo.NotMe)]
        void ShutterRpc(bool withFlash) => PlayShutter(withFlash);

        void PlayShutter(bool withFlash)
        {
            Vector3 place = IsOwner ? Camera.main.transform.position : transform.position + Vector3.up * PhotographerMovement.StandingEyes;
            Effects.PlayAt(art.shutter, place, 1f);
            if (withFlash)
            {
                flash.Fire(Model.FlashRange, place, IsOwner ? Camera.main.transform.rotation : transform.rotation * Quaternion.Euler(movement.Pitch, 0f, 0f));
            }

            if (IsServer)
            {
                // Bigfoot lives on the host, so he hears it there.
                Noises.Make(transform.position, withFlash && PhotoLight.IsNight ? Model.FlashSeen : Noises.Shutter);
            }
        }
    }
}
