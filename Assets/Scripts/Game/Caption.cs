using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>One line of text at the bottom of the screen, for what the player thinks. TO-DO 3.19 gives it its final look.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class Caption : MonoBehaviour
    {
        const float FadeTime = 0.25f;

        /// <summary>The one in the scene, or null.</summary>
        public static Caption Current { get; private set; }

        [SerializeField] Text label;

        CanvasGroup group;
        float hideAt;

        /// <summary>What it says now, or nothing.</summary>
        public string Text => Time.time < hideAt ? label.text : "";

        /// <summary>False if some of the words don't fit on the paper, or the paper doesn't fit on the screen.</summary>
        public bool ShowsEverything
        {
            get
            {
                var paper = (RectTransform)label.transform.parent;
                Rect space = label.rectTransform.rect;
                return label.preferredWidth <= space.width + 1f && label.preferredHeight <= space.height + 1f
                    && paper.rect.width <= ((RectTransform)transform).rect.width;
            }
        }

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        public void Show(string text, float seconds)
        {
            label.text = text;
            hideAt = Time.time + seconds;
        }

        void Update()
        {
            float wanted = Time.time < hideAt ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, wanted, Time.deltaTime / FadeTime);
        }
    }
}
