using System;
using System.Collections.Generic;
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

        const string MouseKey = "mouse sensitivity";
        const string StickKey = "stick sensitivity";
        const string InvertedKey = "inverted look";
        const string CameraOnceKey = "press once to raise the camera";
        const string CrouchOnceKey = "press once to crouch";
        const string SprintOnceKey = "press once to sprint";
        const string VolumeKey = "volume";
        const string MusicKey = "music volume";
        const string EffectsKey = "effects volume";
        const string ShakeKey = "screen shake";
        const string QualityKey = "quality";
        const string WidthKey = "screen width";
        const string HeightKey = "screen height";
        const string FullscreenKey = "fullscreen";
        const string VSyncKey = "vsync";
        const string FrameLimitKey = "frame limit";
        const string MicrophoneKey = "bigfoot hears the microphone";
        const string VoiceKey = "level of a normal voice";

        // From when the mouse and the stick shared one. It is only read, so whoever had changed it keeps it.
        const string OldSensitivityKey = "sensitivity";
        const string BindingsKey = "bindings";
        const string LanguageKey = "language";

        static Dictionary<string, float> normal;
        static Dictionary<string, float> values;
        static bool saves;

        /// <summary>
        /// Everything that is a number, a yes or a no, by the name it is saved with, as a new player finds it. A size of zero is
        /// the one of the screen.
        /// </summary>
        public static Dictionary<string, float> Defaults() => new()
        {
            [MouseKey] = 1f,
            [StickKey] = 1f,
            [InvertedKey] = 0f,
            [CameraOnceKey] = 0f,
            [CrouchOnceKey] = 0f,
            [SprintOnceKey] = 0f,
            [VolumeKey] = 0.8f,
            [MusicKey] = 1f,
            [EffectsKey] = 1f,
            [ShakeKey] = 1f,
            [QualityKey] = QualitySettings.names.Length - 1,
            [WidthKey] = 0f,
            [HeightKey] = 0f,
            [FullscreenKey] = 1f,
            [VSyncKey] = 1f,
            [FrameLimitKey] = 0f,
            // Nobody expects a game to listen until they say so.
            [MicrophoneKey] = 0f,
            [VoiceKey] = VoiceLoudness.UsualLevel,
        };

        /// <summary>Multiplies how much the view turns with the mouse.</summary>
        public static float MouseSensitivity
        {
            get => Mathf.Clamp(Get(MouseKey), MinSensitivity, MaxSensitivity);
            set => Set(MouseKey, value);
        }

        /// <summary>Multiplies how much the view turns with the stick.</summary>
        public static float StickSensitivity
        {
            get => Mathf.Clamp(Get(StickKey), MinSensitivity, MaxSensitivity);
            set => Set(StickKey, value);
        }

        /// <summary>Pushing up looks down, as in a plane.</summary>
        public static bool InvertedLook
        {
            get => Is(InvertedKey);
            set => Set(InvertedKey, value);
        }

        /// <summary>One press raises the camera and another one lowers it. Otherwise it is up while the button is down.</summary>
        public static bool CameraWithOnePress
        {
            get => Is(CameraOnceKey);
            set => Set(CameraOnceKey, value);
        }

        public static bool CrouchWithOnePress
        {
            get => Is(CrouchOnceKey);
            set => Set(CrouchOnceKey, value);
        }

        public static bool SprintWithOnePress
        {
            get => Is(SprintOnceKey);
            set => Set(SprintOnceKey, value);
        }

        /// <summary>Bigfoot hears what the player says.</summary>
        public static bool Microphone
        {
            get => Is(MicrophoneKey);
            set => Set(MicrophoneKey, value);
        }

        /// <summary>How loud this player talks normally into their microphone, in decibels.</summary>
        public static float VoiceLevel
        {
            get => Mathf.Clamp(Get(VoiceKey), VoiceLoudness.LowestLevel, VoiceLoudness.HighestLevel);
            set => Set(VoiceKey, value);
        }

        /// <summary>Of everything. From 0 to 1, as the slider shows it.</summary>
        public static float Volume
        {
            get => Mathf.Clamp01(Get(VolumeKey));
            set
            {
                Set(VolumeKey, value);
                ApplyVolume();
            }
        }

        /// <summary>From 0 to 1, on top of <see cref="Volume"/>.</summary>
        public static float MusicVolume
        {
            get => Mathf.Clamp01(Get(MusicKey));
            set => Set(MusicKey, value);
        }

        /// <summary>Everything that isn't music, from 0 to 1, on top of <see cref="Volume"/>. See <see cref="Effects"/>.</summary>
        public static float EffectsVolume
        {
            get => Mathf.Clamp01(Get(EffectsKey));
            set => Set(EffectsKey, value);
        }

        /// <summary>People hear in proportions. Squared, half of the slider sounds like half.</summary>
        public static float LoudnessOf(float slider) => slider * slider;

        /// <summary>Without it, nothing moves the view but the player. It never changes the photos or their points.</summary>
        public static bool ScreenShake
        {
            get => Is(ShakeKey);
            set => Set(ShakeKey, value);
        }

        /// <summary>One of QualitySettings.names.</summary>
        public static int Quality
        {
            get => Mathf.Clamp((int)Get(QualityKey), 0, QualitySettings.names.Length - 1);
            set
            {
                Set(QualityKey, value);
                ApplyQuality();
            }
        }

        /// <summary>The size of the image, in pixels.</summary>
        public static Vector2Int Resolution
        {
            get => ScreenSizes.Fit(new Vector2Int((int)Get(WidthKey), (int)Get(HeightKey)), ScreenSizes.Native, Fullscreen);
            set
            {
                // So with another screen it is the size of that one.
                Vector2Int saved = value == ScreenSizes.Native ? Vector2Int.zero : value;
                Set(WidthKey, saved.x);
                Set(HeightKey, saved.y);
                ApplyScreen();
            }
        }

        public static bool Fullscreen
        {
            get => Is(FullscreenKey);
            set
            {
                Set(FullscreenKey, value);
                ApplyScreen();
            }
        }

        public static bool VSync
        {
            get => Is(VSyncKey);
            set
            {
                Set(VSyncKey, value);
                ApplyPace();
            }
        }

        /// <summary>Frames per second, or zero for as many as possible. With VSync, the screen decides and this does nothing.</summary>
        public static int FrameLimit
        {
            get => (int)Get(FrameLimitKey);
            set
            {
                Set(FrameLimitKey, value);
                ApplyPace();
            }
        }

        /// <summary>Of every text of the game.</summary>
        public static Language Language
        {
            get
            {
                LoadOnce();
                return GameText.Language;
            }
            set
            {
                LoadOnce();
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
            LoadOnce();
            if (saves)
            {
                PlayerPrefs.SetString(BindingsKey, KeyBindings.Map.SaveBindingOverridesAsJson());
            }
        }

        /// <summary>Reads what was saved, and changes the game to it.</summary>
        public static void Load()
        {
            LaunchOptions options = LaunchOptions.Current;
            if (options.Has("scenario"))
            {
                UseDefaults();
                return;
            }

            saves = true;
            normal = Defaults();
            values = new Dictionary<string, float>();
            float sensitivity = PlayerPrefs.GetFloat(OldSensitivityKey, normal[MouseKey]);
            foreach (string key in normal.Keys)
            {
                values[key] = PlayerPrefs.GetFloat(key, key is MouseKey or StickKey ? sensitivity : normal[key]);
            }

            // It also takes out the changes that were there, and nothing saved means that nothing changed.
            KeyBindings.Map.LoadBindingOverridesFromJson(PlayerPrefs.GetString(BindingsKey, ""));
            GameText.Language = Enum.TryParse(PlayerPrefs.GetString(LanguageKey, ""), out Language saved)
                ? saved
                : LanguageFor(Application.systemLanguage);
            ApplyVolume();
            ApplyQuality();
            // Unity already opened the window that was asked for.
            if (!options.Has("screen-width") && !options.Has("screen-height") && !options.Has("screen-fullscreen"))
            {
                ApplyScreen();
            }
        }

        /// <summary>
        /// For the bots: they always play with the same values, and don't change the ones of whoever uses the computer. The
        /// quality and the window are the ones of the command line, and there is no VSync, which would hide the frame times.
        /// </summary>
        public static void UseDefaults()
        {
            saves = false;
            normal = Defaults();
            normal[QualityKey] = QualitySettings.GetQualityLevel();
            normal[WidthKey] = Screen.width;
            normal[HeightKey] = Screen.height;
            normal[FullscreenKey] = Screen.fullScreen ? 1f : 0f;
            normal[VSyncKey] = QualitySettings.vSyncCount;
            values = new Dictionary<string, float>(normal);
            KeyBindings.Map.RemoveAllBindingOverrides();
            GameText.Language = Language.English;
            ApplyVolume();
        }

        /// <summary>Everything as the first time, also the buttons and the language.</summary>
        public static void ResetAll()
        {
            LoadOnce();
            values = new Dictionary<string, float>(normal);
            if (saves)
            {
                foreach (string key in normal.Keys)
                {
                    PlayerPrefs.DeleteKey(key);
                }

                PlayerPrefs.DeleteKey(OldSensitivityKey);
                PlayerPrefs.DeleteKey(BindingsKey);
                PlayerPrefs.DeleteKey(LanguageKey);
            }

            KeyBindings.Map.RemoveAllBindingOverrides();
            GameText.Language = saves ? LanguageFor(Application.systemLanguage) : Language.English;
            ApplyVolume();
            ApplyQuality();
            ApplyScreen();
        }

        static void ApplyVolume() => AudioListener.volume = LoudnessOf(Volume);

        // The next three do nothing in the editor, because there they would change the settings of the project.
        static void ApplyQuality()
        {
            if (Application.isEditor)
            {
                return;
            }

            if (QualitySettings.GetQualityLevel() != Quality)
            {
                QualitySettings.SetQualityLevel(Quality, true);
            }

            // Each level brings its own VSync.
            ApplyPace();
        }

        static void ApplyPace()
        {
            if (!Application.isEditor)
            {
                QualitySettings.vSyncCount = VSync ? 1 : 0;
                Application.targetFrameRate = FrameLimit > 0 ? FrameLimit : -1;
            }
        }

        static void ApplyScreen()
        {
            Vector2Int size = Resolution;
            if (!Application.isEditor && (Screen.width != size.x || Screen.height != size.y || Screen.fullScreen != Fullscreen))
            {
                Screen.SetResolution(size.x, size.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }
        }

        static void LoadOnce()
        {
            if (values == null)
            {
                Load();
            }
        }

        static float Get(string key)
        {
            LoadOnce();
            return values[key];
        }

        static bool Is(string key) => Get(key) > 0f;

        static void Set(string key, bool value) => Set(key, value ? 1f : 0f);

        static void Set(string key, float value)
        {
            LoadOnce();
            values[key] = value;
            if (saves)
            {
                PlayerPrefs.SetFloat(key, value);
            }
        }
    }
}
