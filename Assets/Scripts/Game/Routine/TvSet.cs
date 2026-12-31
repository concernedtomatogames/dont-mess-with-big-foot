using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The TV in the cabin on this computer: its picture, its light and its sound while <see cref="Television"/> is on, and the
    /// button that turns it on. The editor's RoutinePlaces adds it.
    /// </summary>
    [DefaultExecutionOrder(5)] // After PhotoHand has found out what is in reach.
    public sealed class TvSet : MonoBehaviour
    {
        public const float Reach = 2.4f;
        const float ReachAngle = 32f;
        // The light only matters inside of the cabin and through its windows.
        const float LightDistance = 35f;
        const float Loudness = 0.55f;
        const float ClickLoudness = 0.7f;

        [SerializeField] Renderer[] models;
        [Tooltip("The material with the screen, while it shows a picture and while it doesn't.")]
        [SerializeField] Material on;
        [SerializeField] Material off;
        [SerializeField] Light glow;
        [SerializeField] AudioSource voice;
        [SerializeField] AudioClip click;
        [Tooltip("The middle of the screen. It looks at the room.")]
        [SerializeField] Transform screen;

        Photographer me;
        PhotographerMovement movement;
        CameraInHand cameraInHand;
        PhotoHand hand;
        float brightness;

        /// <summary>The one of the scene, or null.</summary>
        public static TvSet Current { get; private set; }

        /// <summary>What this computer shows.</summary>
        public bool IsOn { get; private set; }

        /// <summary>The player on this computer could turn it on now.</summary>
        public bool IsOffered { get; private set; }

        public Vector3 Screen => screen.position;

        void Awake() => brightness = glow.intensity;

        void OnEnable()
        {
            Current = this;
            Show(false);
        }

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        public bool IsNear(Vector3 place, float reach)
        {
            Vector3 way = screen.position - place;
            way.y = 0f;
            return way.sqrMagnitude <= reach * reach;
        }

        void Update()
        {
            bool isOn = Television.Current != null && Television.Current.IsOn;
            if (isOn != IsOn)
            {
                Show(isOn);
                Effects.PlayAt(click, screen.position, ClickLoudness);
            }

            if (IsOn)
            {
                Play();
            }

            IsOffered = !IsOn && Television.Current != null && IsInReach();
            if (IsOffered)
            {
                Offer(movement.Controls);
            }
        }

        void Show(bool isOn)
        {
            IsOn = isOn;
            glow.enabled = isOn;
            foreach (Renderer model in models)
            {
                // It also has the one of the log it stands on.
                Material[] parts = model.sharedMaterials;
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i] = parts[i] == on || parts[i] == off ? isOn ? on : off : parts[i];
                }

                model.sharedMaterials = parts;
            }

            if (isOn)
            {
                voice.volume = 0f;
                voice.Play();
            }
            else
            {
                voice.Stop();
            }
        }

        void Play()
        {
            voice.volume = Loudness * Effects.Loudness;
            Camera view = Camera.main;
            glow.enabled = view != null && (view.transform.position - screen.position).sqrMagnitude < LightDistance * LightDistance;
            // Like the picture, it changes with each scene of the show. The shader has the same rhythm.
            float time = Time.time;
            glow.intensity = brightness * (0.8f + 0.12f * Mathf.Sin(time * 9f) * Mathf.Sin(time * 3.7f) + 0.2f * Mathf.Repeat(Mathf.Floor(time / 3f) * 0.618f, 1f));
        }

        bool IsInReach()
        {
            if (Photographer.Local != me)
            {
                me = Photographer.Local;
                movement = me != null ? me.Movement : null;
                cameraInHand = me != null ? me.GetComponent<CameraInHand>() : null;
                hand = me != null ? me.GetComponent<PhotoHand>() : null;
            }

            Camera view = Camera.main;
            // A photo on the ground comes first.
            return me != null && view != null && IsNear(me.transform.position, Reach) && !me.Stun.IsStunned && !cameraInHand.IsRaised
                && hand.InReach == null && !hand.IsLooking && !(Newspaper.Current != null && Newspaper.Current.IsOpen)
                && Vector3.Angle(view.transform.forward, screen.position - view.transform.position) < ReachAngle
                && movement.Controls != null;
        }

        static void Offer(PlayerControls controls)
        {
            if (controls.Interact.WasPressedThisFrame())
            {
                Television.Current.Lure();
            }

            if (Prompt.Current != null)
            {
                Prompt.Current.Show(controls.NameOf(controls.Interact), GameText.TurnOnTv);
            }
        }
    }
}
