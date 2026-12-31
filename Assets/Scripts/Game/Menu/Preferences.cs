using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DontMess
{
    /// <summary>What the person at this computer likes. It is saved on the computer, not in the match.</summary>
    [AutoStaticsCleanup]
    public static partial class Preferences
    {
        public const float MinSensitivity = 0.2f;
        public const float MaxSensitivity = 3f;

        const string SensitivityKey = "sensitivity";
        const string VolumeKey = "volume";
        const string BindingsKey = "bindings";
        const string LanguageKey = "language";
        const float DefaultSensitivity = 1f;
        const float DefaultVolume = 0.8f;

        static float sensitivity;
        static float volume;
        static bool loaded;
        static bool saves;

        /// <summary>Multiplies how much the view turns, with the mouse and with the stick.</summary>
        public static float Sensitivity
        {
            get
            {
                Load();
                return sensitivity;
            }
            set
            {
                Load();
                sensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
                Save(SensitivityKey, sensitivity);
            }
        }

        /// <summary>From 0 to 1, as the slider shows it.</summary>
        public static float Volume
        {
            get
            {
                Load();
                return volume;
            }
            set
            {
                Load();
                volume = Mathf.Clamp01(value);
                Save(VolumeKey, volume);
                Apply();
            }
        }

        /// <summary>Of every text of the game.</summary>
        public static Language Language
        {
            get
            {
                Load();
                return GameText.Language;
            }
            set
            {
                Load();
                GameText.Language = value;
                if (saves)
                {
                    PlayerPrefs.SetString(LanguageKey, value.ToString());
                }
            }
        }

        /// <summary>The first time, the game speaks like the computer.</summary>
        public static Language LanguageFor(SystemLanguage computer) =>
            computer == SystemLanguage.Spanish ? Language.Spanish : Language.English;

        /// <summary>Saves the buttons that the player changed with <see cref="KeyBindings"/>.</summary>
        public static void SaveBindings()
        {
            Load();
            if (saves)
            {
                PlayerPrefs.SetString(BindingsKey, KeyBindings.Map.SaveBindingOverridesAsJson());
            }
        }

        /// <summary>Reads what was saved, the first time.</summary>
        public static void Load()
        {
            if (loaded)
            {
                return;
            }

            loaded = saves = true;
            sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity), MinSensitivity, MaxSensitivity);
            volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, DefaultVolume));
            // It also takes out the changes that were there, and nothing saved means that nothing changed.
            KeyBindings.Map.LoadBindingOverridesFromJson(PlayerPrefs.GetString(BindingsKey, ""));
            GameText.Language = Enum.TryParse(PlayerPrefs.GetString(LanguageKey, ""), out Language saved)
                ? saved
                : LanguageFor(Application.systemLanguage);
            Apply();
        }

        /// <summary>
        /// For the bots: they always play with the same values, and don't change the ones of whoever uses the computer.
        /// </summary>
        public static void UseDefaults()
        {
            loaded = true;
            saves = false;
            sensitivity = DefaultSensitivity;
            volume = DefaultVolume;
            KeyBindings.Map.RemoveAllBindingOverrides();
            GameText.Language = Language.English;
            Apply();
        }

        // People hear in proportions. Squared, half of the slider sounds like half.
        static void Apply() => AudioListener.volume = volume * volume;

        static void Save(string key, float value)
        {
            if (saves)
            {
                PlayerPrefs.SetFloat(key, value);
            }
        }
    }
}
