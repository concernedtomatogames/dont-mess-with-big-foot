using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// A card with the group's best photo, for when the proof meter fills. Everyone closes their own and keeps playing.
    /// The finale and the newspaper of TO-DO 2.15 and 2.17 replace it.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(AudioSource))]
    public sealed class WinScreen : MonoBehaviour
    {
        // First everyone sees the meter fill.
        const float OpensAfter = 1.6f;
        const float SlamTime = 0.16f;
        // Whoever just banked is still pressing the same button, and nobody should close it by mistake without reading it.
        const float StaysAtLeast = 2.5f;

        /// <summary>The one in the scene, or null.</summary>
        public static WinScreen Current { get; private set; }

        [SerializeField] CameraArt art;
        [SerializeField] RectTransform card;
        [SerializeField] RawImage print;
        [SerializeField] Text summary;

        Canvas canvas;
        CanvasGroup group;
        AudioSource voice;
        ProofMeter followed;
        bool celebrated;
        float opensAt;
        float tilt;

        /// <summary>While it is, the interact button only closes it.</summary>
        public bool IsOpen => canvas.enabled;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
            voice = GetComponent<AudioSource>();
            group = card.GetComponent<CanvasGroup>();
            tilt = card.localEulerAngles.z;
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        // After PhotoHand has read the buttons, so the press that closes the card doesn't pick up a photo too.
        void LateUpdate()
        {
            ProofMeter meter = ProofMeter.Current;
            if (meter != followed)
            {
                // Whoever joins a match that is already won has nothing to celebrate.
                followed = meter;
                celebrated = meter != null && meter.IsWon;
                Close();
            }

            if (meter == null)
            {
                return;
            }

            if (!celebrated && meter.IsWon)
            {
                celebrated = true;
                opensAt = Time.time + OpensAfter;
            }

            if (!canvas.enabled && opensAt > 0f && Time.time >= opensAt)
            {
                canvas.enabled = true;
                summary.text = GameText.Proof(meter.Count, meter.Points);
                voice.PlayOneShot(art.stamp, 1f);
            }

            if (canvas.enabled)
            {
                Show(meter);
            }
        }

        void Show(ProofMeter meter)
        {
            float age = Time.time - opensAt;
            float slam = Mathf.Clamp01(age / SlamTime);
            group.alpha = slam * 3f;
            card.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, slam * slam);
            card.localRotation = Quaternion.Euler(0f, 0f, tilt + (1f - slam) * 7f);
            // Its image may still be on the way.
            print.texture = PhotoAlbum.PrintOf(art, meter.Best).Texture;

            Photographer me = Photographer.Local;
            if (age < StaysAtLeast || me == null)
            {
                return;
            }

            PlayerControls controls = me.Movement.Controls;
            if (Prompt.Current != null)
            {
                Prompt.Current.Show(controls.NameOf(controls.Interact), GameText.KeepPlaying);
            }

            if (controls.Interact.WasPressedThisFrame())
            {
                Close();
            }
        }

        void Close()
        {
            canvas.enabled = false;
            opensAt = 0f;
            print.texture = null;
        }
    }
}
