using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// The list that lands right after a photo: what he was doing, then every bonus and penalty like a stamp on a strip of
    /// paper, while the total counts up. The print comes out on the other side.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(AudioSource))]
    public sealed class ScoreFeedback : MonoBehaviour
    {
        const float FirstAfter = 0.12f;
        const float Between = 0.17f;
        const float SlamTime = 0.11f;
        const float StayTime = 2.6f;
        const float LeaveTime = 0.22f;
        const float PrintTime = 0.55f;

        /// <summary>The one in the scene, or null.</summary>
        public static ScoreFeedback Current { get; private set; }

        [SerializeField] CameraArt art;
        [Tooltip("From top to bottom. The first one is for the activity.")]
        [SerializeField] RectTransform[] strips;
        [SerializeField] RectTransform total;
        [SerializeField] Text totalLabel;
        [SerializeField] Image[] stars;
        [SerializeField] Sprite fullStar;
        [SerializeField] Sprite emptyStar;
        [SerializeField] RawImage printImage;
        [SerializeField] Color ink = Color.black;
        [SerializeField] Color bonus = Color.yellow;
        [SerializeField] Color penalty = Color.red;

        readonly List<float> totals = new();
        Canvas canvas;
        AudioSource voice;
        CanvasGroup[] groups;
        CanvasGroup totalGroup;
        Vector2[] places;
        float[] tilts;
        Vector2 printPlace;
        float age = float.PositiveInfinity;
        float endsAt;
        int used;
        int landed;
        int starCount;
        int starsShown;

        /// <summary>The number of the photo on screen, or zero.</summary>
        public ulong Photo { get; private set; }

        public bool IsVisible => canvas.enabled;

        /// <summary>Everything has landed and the total is complete.</summary>
        public bool IsComplete => canvas.enabled && landed == used && age > TotalAt(used - 1) + 0.4f;

        /// <summary>What the lines say, one per row. For the playtests.</summary>
        public string Words
        {
            get
            {
                var words = new List<string>();
                for (int i = 0; i < used; i++)
                {
                    words.Add(NameOf(i).text + " " + ValueOf(i).text);
                }

                return string.Join("\n", words);
            }
        }

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
            voice = GetComponent<AudioSource>();
            groups = new CanvasGroup[strips.Length];
            places = new Vector2[strips.Length];
            tilts = new float[strips.Length];
            for (int i = 0; i < strips.Length; i++)
            {
                groups[i] = strips[i].GetComponent<CanvasGroup>();
                places[i] = strips[i].anchoredPosition;
                tilts[i] = strips[i].localEulerAngles.z;
            }

            totalGroup = total.GetComponent<CanvasGroup>();
            printPlace = printImage.rectTransform.anchoredPosition;
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        Text NameOf(int strip) => strips[strip].GetChild(0).GetComponent<Text>();

        Text ValueOf(int strip) => strips[strip].GetChild(1).GetComponent<Text>();

        static float TotalAt(int line) => FirstAfter + line * Between + SlamTime;

        public void Show(PhotoScore score, PhotoPrint print, ulong photo)
        {
            Photo = photo;
            canvas.enabled = true;
            age = 0f;
            landed = 0;
            starsShown = 0;
            totals.Clear();
            used = 0;

            // The strip of the activity is for what he does. Without him, there is only one line.
            float sum = score.Base;
            if (score.Base > 0)
            {
                Write(GameText.Of(score.Activity), score.Base.ToString(CultureInfo.InvariantCulture), ink, ink);
                totals.Add(sum);
            }

            foreach (ScoreLine line in score.Lines)
            {
                if (used == strips.Length)
                {
                    break;
                }

                sum *= line.Multiplier;
                Color color = line.IsPenalty ? penalty : bonus;
                string value = score.Base > 0 ? GameText.Times(line.Multiplier) : "";
                Write(GameText.Of(line.Reason), value, line.IsPenalty ? penalty : ink, color);
                totals.Add(sum);
            }

            totals[^1] = score.Points;
            for (int i = 0; i < strips.Length; i++)
            {
                groups[i].alpha = 0f;
            }

            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].enabled = false;
            }

            starCount = score.Stars;
            // Right under the last line.
            total.anchoredPosition = new Vector2(places[0].x, places[used - 1].y - 142f);
            totalLabel.text = "0";
            totalLabel.color = score.Points > 0 ? ink : penalty;
            printImage.texture = print.Texture;
            endsAt = TotalAt(used - 1) + starCount * 0.07f + StayTime;
            Effects.Play(voice, art.print, 0.45f);
            Animate();
        }

        /// <summary>Gets everything ready for the first photo. Nothing can be seen or heard, because nothing has landed yet.</summary>
        public System.Collections.IEnumerator Rehearse(PhotoScore score, PhotoPrint print)
        {
            voice.mute = true;
            Show(score, print, 0);
            yield return new WaitForEndOfFrame();
            Hide();
            voice.Stop();
            voice.mute = false;
        }

        void Hide()
        {
            canvas.enabled = false;
            Photo = 0;
            printImage.texture = null;
        }

        void Write(string words, string value, Color wordsColor, Color valueColor)
        {
            Text name = NameOf(used);
            name.text = words;
            name.color = wordsColor;
            Text number = ValueOf(used);
            number.text = value;
            number.color = valueColor;
            used++;
        }

        void Update()
        {
            if (canvas.enabled)
            {
                age += Time.deltaTime;
                Animate();
            }
        }

        void Animate()
        {
            float leaving = Mathf.Clamp01((age - endsAt) / LeaveTime);
            if (leaving >= 1f)
            {
                Hide();
                return;
            }

            float slide = leaving * leaving * 560f;
            for (int i = 0; i < used; i++)
            {
                float since = (age - FirstAfter - i * Between) / SlamTime;
                groups[i].alpha = Mathf.Clamp01(since * 3f);
                // It falls on the paper from close to the eye, and bounces a little.
                float size = since < 1f ? Mathf.Lerp(2.1f, 1f, since * since) : 1f + 0.09f * Bounce(since - 1f);
                strips[i].localScale = Vector3.one * size;
                strips[i].localRotation = Quaternion.Euler(0f, 0f, tilts[i] + (since < 1f ? (1f - since) * 9f : 0f));
                strips[i].anchoredPosition = places[i] + new Vector2(slide, 0f);
                if (since >= 1f && landed == i)
                {
                    landed++;
                    voice.pitch = 0.92f + 0.07f * i;
                    Effects.Play(voice, art.stamp, 0.8f);
                }
            }

            ShowTotal(slide);

            // Out of the camera, from below.
            float outside = Mathf.Clamp01((age - 0.1f) / PrintTime);
            float eased = 1f - (1f - outside) * (1f - outside) * (1f - outside);
            RectTransform paper = printImage.rectTransform;
            paper.anchoredPosition = printPlace + new Vector2(-slide, (1f - eased) * -760f);
            paper.localRotation = Quaternion.Euler(0f, 0f, 5f + (1f - eased) * -13f);
        }

        void ShowTotal(float slide)
        {
            totalGroup.alpha = Mathf.Clamp01((age - FirstAfter) / 0.1f);
            total.anchoredPosition = new Vector2(places[0].x + slide, total.anchoredPosition.y);
            float value = 0f;
            for (int i = 0; i < used; i++)
            {
                float counted = Mathf.Clamp01((age - TotalAt(i)) / (Between * 0.9f));
                value = Mathf.Lerp(value, totals[i], counted);
            }

            totalLabel.text = Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
            float lastHit = age - TotalAt(Mathf.Max(0, landed - 1));
            totalLabel.rectTransform.localScale = Vector3.one * (1f + 0.16f * Mathf.Exp(-lastHit * 14f) * (landed > 0 ? 1f : 0f));

            float starsFrom = TotalAt(used - 1) + 0.12f;
            for (int i = 0; i < stars.Length; i++)
            {
                float since = (age - starsFrom - i * 0.07f) / SlamTime;
                stars[i].enabled = since > 0f;
                stars[i].sprite = i < starCount ? fullStar : emptyStar;
                stars[i].rectTransform.localScale = Vector3.one * (since < 1f ? Mathf.Lerp(1.9f, 1f, Mathf.Clamp01(since)) : 1f + 0.12f * Bounce(since - 1f));
                if (since >= 1f && i < starCount && starsShown == i)
                {
                    starsShown++;
                    voice.pitch = 1.25f + 0.12f * i;
                    Effects.Play(voice, art.stamp, 0.35f);
                }
            }
        }

        static float Bounce(float time) => Mathf.Exp(-time * 2.2f) * Mathf.Sin(time * 5.5f);
    }
}
