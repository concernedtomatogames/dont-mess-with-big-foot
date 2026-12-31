using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>A label that always says the same, in the language of the player.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class GameLabel : MonoBehaviour
    {
        [Tooltip("Which line of the files in Assets/Resources/Texts.")]
        [SerializeField] string key;

        public string Key => key;

        void OnEnable()
        {
            GameText.LanguageChanged += Write;
            Write();
        }

        void OnDisable() => GameText.LanguageChanged -= Write;

        void Write() => GetComponent<Text>().text = GameText.Get(key);
    }
}
