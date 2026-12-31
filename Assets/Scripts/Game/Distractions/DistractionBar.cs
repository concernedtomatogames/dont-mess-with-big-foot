using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// The three slots, as strips of paper in the corner of the screen. The one in the hand sticks out, and the empty ones
    /// fade.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class DistractionBar : MonoBehaviour
    {
        const float StickOut = 46f;
        const float MoveTime = 0.12f;
        const float Empty = 0.35f;

        /// <summary>The one in the scene, or null.</summary>
        public static DistractionBar Current { get; private set; }

        [Tooltip("One for each slot, from top to bottom.")]
        [SerializeField] RectTransform[] strips;
        [SerializeField] Text[] labels;
        [SerializeField] Color keyColor = Color.red;

        readonly float[] out_ = new float[DistractionSet.Slots];
        CanvasGroup[] groups;
        Vector2[] places;
        string[] written;
        Canvas canvas;
        Photographer followed;
        DistractionHand hand;
        CameraInHand cameraInHand;

        /// <summary>What a strip says. For the playtests.</summary>
        public string Words(int slot) => labels[slot].text;

        public bool IsVisible => canvas.enabled;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
            groups = System.Array.ConvertAll(strips, one => one.GetComponent<CanvasGroup>());
            places = System.Array.ConvertAll(strips, one => one.anchoredPosition);
            written = new string[strips.Length];
        }

        void OnEnable()
        {
            Current = this;
            GameText.LanguageChanged += Forget;
        }

        void OnDisable()
        {
            GameText.LanguageChanged -= Forget;
            if (Current == this)
            {
                Current = null;
            }
        }

        void Forget() => System.Array.Clear(written, 0, written.Length);

        void Update()
        {
            Photographer me = Photographer.Local;
            if (followed != me)
            {
                followed = me;
                hand = me != null ? me.GetComponent<DistractionHand>() : null;
                cameraInHand = me != null ? me.GetComponent<CameraInHand>() : null;
            }

            // Nothing of this is on the viewfinder.
            bool shows = hand != null && hand.IsSpawned && !cameraInHand.IsAtTheEye && !MatchFlow.HidesHands;
            if (canvas.enabled != shows)
            {
                canvas.enabled = shows;
            }

            if (!shows || me.Movement.Controls == null)
            {
                return;
            }

            for (int slot = 0; slot < strips.Length; slot++)
            {
                Draw(slot, me.Movement.Controls);
            }
        }

        void Draw(int slot, PlayerControls controls)
        {
            DistractionKind kind = hand[slot];
            // With a gamepad it has no button, and the shoulders go from one to the next.
            string key = kind == DistractionKind.None ? "" : controls.NameOf(controls.Slots[slot]);
            string words = kind + key;
            if (written[slot] != words)
            {
                written[slot] = words;
                labels[slot].text = kind == DistractionKind.None ? "" : key.Length == 0
                    ? GameText.NameOf(kind)
                    : $"<color=#{ColorUtility.ToHtmlStringRGB(keyColor)}>{key}</color>  {GameText.NameOf(kind)}";
            }

            bool isChosen = hand.Chosen == slot && kind != DistractionKind.None;
            out_[slot] = Mathf.MoveTowards(out_[slot], isChosen ? 1f : 0f, Time.unscaledDeltaTime / MoveTime);
            strips[slot].anchoredPosition = places[slot] + Vector2.left * (StickOut * Mathf.SmoothStep(0f, 1f, out_[slot]));
            groups[slot].alpha = kind == DistractionKind.None ? Empty : 1f;
        }
    }
}
