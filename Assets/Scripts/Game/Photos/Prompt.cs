using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>A small paper tag that says which button does what. It hides by itself when nobody asks for it.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class Prompt : MonoBehaviour
    {
        const float FadeTime = 0.1f;

        /// <summary>The one in the scene, or null.</summary>
        public static Prompt Current { get; private set; }

        const float Margin = 52f;

        [SerializeField] RectTransform paper;
        [SerializeField] Text label;
        [SerializeField] Color keyColor;

        CanvasGroup group;
        int askedIn = -10;
        string shownKey;
        string shownAction = "";

        /// <summary>What it says now, or nothing.</summary>
        public string Action => Time.frameCount - askedIn <= 1 ? shownAction : "";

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

        /// <summary>Call it every frame while it should be there.</summary>
        public void Show(string key, string action)
        {
            askedIn = Time.frameCount;
            if (key == shownKey && action == shownAction)
            {
                return;
            }

            shownKey = key;
            shownAction = action;
            label.text = $"<color=#{ColorUtility.ToHtmlStringRGB(keyColor)}>{key}</color>   {action}";
            // The paper is as wide as the words.
            paper.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, label.preferredWidth + 2f * Margin);
        }

        void LateUpdate()
        {
            float wanted = Time.frameCount - askedIn <= 1 ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, wanted, Time.unscaledDeltaTime / FadeTime);
        }
    }
}
