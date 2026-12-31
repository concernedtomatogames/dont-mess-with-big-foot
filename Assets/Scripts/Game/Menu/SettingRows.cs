using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// The rows of the settings pages: shows what <see cref="Preferences"/> has, and changes it. <see cref="Menu"/> goes from one
    /// page to another.
    /// </summary>
    public sealed class SettingRows : MonoBehaviour
    {
        // Zero is no limit.
        static readonly int[] FrameLimits = { 0, 30, 60, 90, 120, 144, 240 };

        [Header("Game")]
        [SerializeField] MenuOption language;
        [SerializeField] Slider volume;
        [SerializeField] Slider music;
        [SerializeField] Slider effects;
        [SerializeField] MenuOption shake;
        [SerializeField] MenuOption microphone;
        [Tooltip("Not a list: choosing it measures the voice of the player.")]
        [SerializeField] MenuOption calibrate;

        [Header("Screen")]
        [SerializeField] MenuOption quality;
        [SerializeField] MenuOption resolution;
        [SerializeField] MenuOption fullscreen;
        [SerializeField] MenuOption vSync;
        [SerializeField] MenuOption frameLimit;

        [Header("Controls")]
        [SerializeField] Slider mouse;
        [SerializeField] Slider stick;
        [SerializeField] MenuOption verticalLook;
        [SerializeField] MenuOption raiseCamera;
        [SerializeField] MenuOption crouch;
        [SerializeField] MenuOption sprint;

        // Long enough for a sentence.
        const float CalibrationTime = 3f;

        List<Vector2Int> sizes;
        readonly MicrophoneEar ear = new();

        void Awake()
        {
            volume.onValueChanged.AddListener(value => Preferences.Volume = value);
            music.onValueChanged.AddListener(value => Preferences.MusicVolume = value);
            effects.onValueChanged.AddListener(value => Preferences.EffectsVolume = value);
            mouse.minValue = stick.minValue = Preferences.MinSensitivity;
            mouse.maxValue = stick.maxValue = Preferences.MaxSensitivity;
            mouse.onValueChanged.AddListener(value => Preferences.MouseSensitivity = value);
            stick.onValueChanged.AddListener(value => Preferences.StickSensitivity = value);

            Follow(language, index => Preferences.Language = (Language)index);
            Follow(shake, index => Preferences.ScreenShake = index > 0);
            Follow(microphone, index => Preferences.Microphone = index > 0);
            calibrate.Chosen += _ =>
            {
                if (!ear.IsOpen)
                {
                    StartCoroutine(Calibrate());
                }
            };
            Follow(quality, index => Preferences.Quality = index);
            Follow(resolution, index => Preferences.Resolution = sizes[index]);
            Follow(fullscreen, index => Preferences.Fullscreen = index > 0);
            Follow(vSync, index => Preferences.VSync = index > 0);
            Follow(frameLimit, index => Preferences.FrameLimit = FrameLimits[index]);
            Follow(verticalLook, index => Preferences.InvertedLook = index > 0);
            Follow(raiseCamera, index => Preferences.CameraWithOnePress = index > 0);
            Follow(crouch, index => Preferences.CrouchWithOnePress = index > 0);
            Follow(sprint, index => Preferences.SprintWithOnePress = index > 0);
        }

        /// <summary>The player says something, and the loud part of it becomes their normal voice.</summary>
        IEnumerator Calibrate()
        {
            ear.Open();
            calibrate.Show(new[] { GameText.TalkNow }, 0);
            var heard = new List<float>();
            for (float until = Time.unscaledTime + CalibrationTime; Time.unscaledTime < until && ear.IsOpen;)
            {
                heard.Add(ear.Decibels());
                yield return null;
            }

            ear.Close();
            heard.Sort();
            // Most of a sentence is pauses.
            float level = heard.Count > 0 ? heard[heard.Count * 4 / 5] : float.NegativeInfinity;
            bool works = level > VoiceLoudness.LowestLevel;
            if (works)
            {
                Preferences.VoiceLevel = level;
            }

            calibrate.Show(new[] { works ? GameText.VoiceMeasured : GameText.VoiceNotHeard }, 0);
        }

        // Another page would leave it listening.
        void OnDisable() => ear.Close();

        // One setting can change what the others say: the language all of them, and a window has other sizes.
        void Follow(MenuOption row, Action<int> change) => row.Chosen += index =>
        {
            change(index);
            Write();
        };

        /// <summary>Call it when one of the pages opens.</summary>
        public void Write()
        {
            language.Show(Array.ConvertAll((Language[])Enum.GetValues(typeof(Language)), GameText.Of), (int)Preferences.Language);
            volume.SetValueWithoutNotify(Preferences.Volume);
            music.SetValueWithoutNotify(Preferences.MusicVolume);
            effects.SetValueWithoutNotify(Preferences.EffectsVolume);
            Show(shake, GameText.Off, GameText.On, Preferences.ScreenShake);
            Show(microphone, GameText.Off, GameText.On, Preferences.Microphone);
            microphone.interactable = MicrophoneEar.IsThere;
            calibrate.interactable = MicrophoneEar.IsThere && Preferences.Microphone;
            if (!ear.IsOpen)
            {
                calibrate.Show(new[] { GameText.PressToCalibrate }, 0);
            }

            quality.Show(Array.ConvertAll(QualitySettings.names, GameText.OfQuality), Preferences.Quality);
            Vector2Int size = Preferences.Resolution;
            sizes = ScreenSizes.Options(
                Screen.resolutions.Select(one => new Vector2Int(one.width, one.height)), ScreenSizes.Native, size, Preferences.Fullscreen);
            resolution.Show(sizes.ConvertAll(one => one.x + " x " + one.y), sizes.IndexOf(size));
            Show(fullscreen, GameText.Window, GameText.Fullscreen, Preferences.Fullscreen);
            Show(vSync, GameText.Off, GameText.On, Preferences.VSync);
            frameLimit.Show(
                Array.ConvertAll(FrameLimits, one => one > 0 ? GameText.FramesPerSecond(one) : GameText.NoLimit),
                Mathf.Max(0, Array.IndexOf(FrameLimits, Preferences.FrameLimit)));
            // The screen is the limit.
            frameLimit.interactable = !Preferences.VSync;

            mouse.SetValueWithoutNotify(Preferences.MouseSensitivity);
            stick.SetValueWithoutNotify(Preferences.StickSensitivity);
            Show(verticalLook, GameText.Normal, GameText.Inverted, Preferences.InvertedLook);
            Show(raiseCamera, GameText.Hold, GameText.PressOnce, Preferences.CameraWithOnePress);
            Show(crouch, GameText.Hold, GameText.PressOnce, Preferences.CrouchWithOnePress);
            Show(sprint, GameText.Hold, GameText.PressOnce, Preferences.SprintWithOnePress);
        }

        static void Show(MenuOption row, string no, string yes, bool now) => row.Show(new[] { no, yes }, now ? 1 : 0);
    }
}
