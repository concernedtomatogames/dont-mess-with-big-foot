using System;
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

        List<Vector2Int> sizes;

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
