using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>What time it is in the match, on a strip of paper in the corner. The last hour is in red.</summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class ClockPaper : MonoBehaviour
    {
        /// <summary>From 2 a.m. there is little time left.</summary>
        public const float LastHour = DayTime.End - 1f;
        const float JumpTime = 0.6f;
        const float Jump = 0.22f;

        [SerializeField] RectTransform paper;
        [SerializeField] RectTransform hourHand;
        [SerializeField] RectTransform minuteHand;
        [SerializeField] Text label;
        [SerializeField] Color ink = Color.black;
        [SerializeField] Color hurry = Color.red;

        MatchClock clock;
        Canvas canvas;
        DayPhase phase;
        bool wasLate;
        int written = -1;
        float jumpedAt = float.NegativeInfinity;

        /// <summary>What it says. For the playtests.</summary>
        public string Words => label.text;

        void Awake()
        {
            clock = GetComponentInParent<MatchClock>();
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
        }

        void Update()
        {
            canvas.enabled = clock.IsSpawned;
            if (!clock.IsSpawned)
            {
                return;
            }

            float hour = clock.Hour;
            hourHand.localRotation = Quaternion.Euler(0f, 0f, -hour * 30f);
            minuteHand.localRotation = Quaternion.Euler(0f, 0f, -hour * 360f);
            int now = DayTime.TenMinutes(hour);
            if (now != written)
            {
                // It jumps when the afternoon, the night and the last hour start, but not when someone joins.
                bool late = hour >= LastHour;
                if (written >= 0 && (clock.Phase != phase || late != wasLate))
                {
                    jumpedAt = Time.time;
                }

                (written, phase, wasLate) = (now, clock.Phase, late);
                label.text = DayTime.Label(hour);
                label.color = late ? hurry : ink;
            }

            float since = Mathf.Clamp01((Time.time - jumpedAt) / JumpTime);
            paper.localScale = Vector3.one * (1f + Jump * Mathf.Sin(since * Mathf.PI) * (1f - since * 0.5f));
        }
    }
}
