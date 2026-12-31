using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>The proof meter on a strip of paper, always on screen. Banked photos land on it one by one.</summary>
    [RequireComponent(typeof(Canvas), typeof(AudioSource))]
    public sealed class ProofBar : MonoBehaviour
    {
        const float Between = 0.38f;
        const float SlamTime = 0.11f;
        const float GainStays = 1.3f;
        const float GainFades = 0.25f;
        const float CountTime = 0.12f;

        /// <summary>The one in the scene, or null.</summary>
        public static ProofBar Current { get; private set; }

        [SerializeField] CameraArt art;
        [SerializeField] RectTransform paper;
        [Tooltip("As wide as its parent when the meter is full.")]
        [SerializeField] Image fill;
        [SerializeField] Text amount;
        [Tooltip("The points of the photo that was just banked.")]
        [SerializeField] RectTransform gain;
        [SerializeField] Text gainLabel;
        [SerializeField] Color filling = Color.cyan;
        [SerializeField] Color full = Color.yellow;

        Text title;
        Canvas canvas;
        CanvasGroup gainGroup;
        AudioSource voice;
        ProofMeter followed;
        int landed;
        int landedPoints;
        float landedAt = float.NegativeInfinity;
        float shown;
        float tilt;

        /// <summary>Every banked photo has landed and the count is complete.</summary>
        public bool IsSettled => followed != null && landed == followed.Count && Mathf.Approximately(shown, landedPoints);

        /// <summary>What it says. For the playtests.</summary>
        public string Words => amount.text;

        public string Title => title.text;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
            title = paper.Find("Title").GetComponent<Text>();
            voice = GetComponent<AudioSource>();
            gainGroup = gain.GetComponent<CanvasGroup>();
            tilt = gain.localEulerAngles.z;
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        void Update()
        {
            ProofMeter meter = ProofMeter.Current;
            canvas.enabled = meter != null;
            if (meter == null)
            {
                followed = null;
                return;
            }

            if (followed != meter)
            {
                // Whoever joins late sees the meter as it is, without the whole story.
                followed = meter;
                landed = meter.Count;
                landedPoints = meter.Points;
                shown = landedPoints;
                landedAt = float.NegativeInfinity;
            }

            if (landed < meter.Count && Time.time - landedAt >= Between)
            {
                Land(meter[landed]);
            }

            shown = Mathf.Lerp(shown, landedPoints, 1f - Mathf.Exp(-Time.deltaTime / CountTime));
            if (Mathf.Abs(shown - landedPoints) < 1f)
            {
                shown = landedPoints;
            }

            Draw(meter.Target, meter.IsFull);
        }

        void Land(PhotoInfo photo)
        {
            // Photos that come right after another one sound higher.
            voice.pitch = Time.time - landedAt < Between * 2f ? Mathf.Min(voice.pitch + 0.12f, 1.6f) : 0.95f;
            Effects.Play(voice, art.stamp, 0.8f);
            landed++;
            landedPoints += photo.Points;
            landedAt = Time.time;
            gainLabel.text = "+" + GameText.Number(photo.Points);
        }

        void Draw(int target, bool isFull)
        {
            // Once everyone has seen it fill, or the van starts, it shows how close the van is to leaving.
            MatchFlow flow = MatchFlow.Current;
            bool isSeen = shown >= target && Time.time - landedAt > GainStays;
            bool isFinale = isFull && flow != null && flow.Stage != MatchStage.Hunt && (isSeen || flow.Leaving > 0f);
            float share = isFinale ? flow.Leaving : Mathf.Clamp01(shown / target);
            title.text = isFinale ? GameText.ToTheVan : GameText.ProofMeter;
            amount.text = isFinale ? GameText.Percent(share) : GameText.Number(Mathf.RoundToInt(shown)) + " / " + GameText.Number(target);
            fill.rectTransform.anchorMax = new Vector2(share, 1f);
            fill.color = isFinale || share >= 1f ? full : filling;

            float since = Time.time - landedAt;
            float slam = Mathf.Clamp01(since / SlamTime);
            gainGroup.alpha = Mathf.Min(slam * 3f, Mathf.Clamp01((GainStays - since) / GainFades));
            gain.localScale = Vector3.one * Mathf.Lerp(2.1f, 1f, slam * slam);
            gain.localRotation = Quaternion.Euler(0f, 0f, tilt + (1f - slam) * 9f);
            paper.localScale = Vector3.one * (1f + 0.09f * Mathf.Exp(-Mathf.Max(since - SlamTime, 0f) * 12f) * slam);
        }
    }
}
