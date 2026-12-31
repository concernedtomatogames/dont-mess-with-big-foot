using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DontMess.Tests
{
    public sealed class PreferencesTests
    {
        const string OldSensitivity = "sensitivity";

        Dictionary<string, float> before;

        static IEnumerable<string> Keys => Preferences.Defaults().Keys.Append(OldSensitivity);

        // Whoever runs the tests keeps what they chose in the editor.
        [SetUp]
        public void Forget()
        {
            before = Keys.Where(PlayerPrefs.HasKey).ToDictionary(key => key, key => PlayerPrefs.GetFloat(key));
            foreach (string key in Keys)
            {
                PlayerPrefs.DeleteKey(key);
            }
        }

        [TearDown]
        public void Remember()
        {
            foreach (string key in Keys)
            {
                PlayerPrefs.DeleteKey(key);
                if (before.TryGetValue(key, out float value))
                {
                    PlayerPrefs.SetFloat(key, value);
                }
            }

            Preferences.UseDefaults();
        }

        [Test]
        public void ANewPlayerHasTheBestImageAndHoldsTheButtons()
        {
            Preferences.Load();
            Assert.That(QualitySettings.names[Preferences.Quality], Is.EqualTo("Ultra"));
            Assert.That(Preferences.Fullscreen && Preferences.VSync && Preferences.ScreenShake);
            Assert.That(Preferences.Resolution, Is.EqualTo(ScreenSizes.Native));
            Assert.That(Preferences.FrameLimit, Is.Zero);
            Assert.That(Preferences.CameraWithOnePress || Preferences.CrouchWithOnePress || Preferences.SprintWithOnePress, Is.False);
            Assert.That(Preferences.InvertedLook, Is.False);
        }

        [Test]
        public void WhatThePlayerChoseIsThereTheNextTime()
        {
            Preferences.Load();
            Preferences.FrameLimit = 60;
            Preferences.InvertedLook = true;
            Preferences.ScreenShake = false;
            Preferences.MusicVolume = 0.25f;
            Preferences.Load();
            Assert.That(Preferences.FrameLimit, Is.EqualTo(60));
            Assert.That(Preferences.InvertedLook, Is.True);
            Assert.That(Preferences.ScreenShake, Is.False);
            Assert.That(Preferences.MusicVolume, Is.EqualTo(0.25f));
            Assert.That(Preferences.EffectsVolume, Is.EqualTo(1f), "only one of them changed");
        }

        [Test]
        public void TheOldSensitivityIsForBothUntilOneChanges()
        {
            PlayerPrefs.SetFloat(OldSensitivity, 1.7f);
            Preferences.Load();
            Assert.That(Preferences.MouseSensitivity, Is.EqualTo(1.7f));
            Assert.That(Preferences.StickSensitivity, Is.EqualTo(1.7f));

            Preferences.MouseSensitivity = 0.5f;
            Preferences.Load();
            Assert.That(Preferences.MouseSensitivity, Is.EqualTo(0.5f));
            Assert.That(Preferences.StickSensitivity, Is.EqualTo(1.7f));
        }

        [Test]
        public void TheBotsNeitherReadNorSaveAnything()
        {
            PlayerPrefs.SetFloat(OldSensitivity, 1.7f);
            Preferences.UseDefaults();
            Assert.That(Preferences.StickSensitivity, Is.EqualTo(1f));
            Assert.That(Preferences.Quality, Is.EqualTo(QualitySettings.GetQualityLevel()), "the one of the command line");

            Preferences.CrouchWithOnePress = true;
            Preferences.ResetAll();
            Assert.That(Preferences.CrouchWithOnePress, Is.False);
            Assert.That(Keys.Where(PlayerPrefs.HasKey), Is.EquivalentTo(new[] { OldSensitivity }));
        }

        [Test]
        public void WithOnePressItLastsUntilTheNextOne()
        {
            using var action = new InputAction();
            bool onePress = true;
            var button = new HeldButton(action, () => onePress);
            button.Press();
            Assert.That(button.IsPressed(), Is.True);
            button.Press();
            Assert.That(button.IsPressed(), Is.False);
            button.Press();
            button.LetGo();
            Assert.That(button.IsPressed(), Is.False);

            // Nobody holds it down now.
            onePress = false;
            button.Press();
            Assert.That(button.IsPressed(), Is.False);
            onePress = true;
            Assert.That(button.IsPressed(), Is.False, "What happened while it was held doesn't count");
        }

        static readonly Vector2Int FullHd = new(1920, 1080);

        [Test]
        public void TheListOfSizesIsShortAndInOrder()
        {
            Vector2Int[] known = { new(640, 480), new(1280, 720), new(1280, 720), new(1920, 1080), new(1600, 900) };
            var strange = new Vector2Int(1000, 600);
            Assert.That(ScreenSizes.Options(known, FullHd, FullHd, true),
                Is.EqualTo(new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), FullHd }));
            Assert.That(ScreenSizes.Options(known, FullHd, strange, false),
                Is.EqualTo(new[] { strange, new Vector2Int(1280, 720), new Vector2Int(1600, 900) }), "A window doesn't cover the screen");
        }

        [Test]
        public void TheSizeAlwaysFitsInTheScreen()
        {
            Assert.That(ScreenSizes.Fit(Vector2Int.zero, FullHd, true), Is.EqualTo(FullHd));
            Assert.That(ScreenSizes.Fit(new Vector2Int(2560, 1440), FullHd, true), Is.EqualTo(FullHd), "It was for a bigger screen");
            Assert.That(ScreenSizes.Fit(FullHd, FullHd, false), Is.EqualTo(new Vector2Int(1440, 810)));
            Assert.That(ScreenSizes.Fit(new Vector2Int(1280, 720), FullHd, false), Is.EqualTo(new Vector2Int(1280, 720)));
        }
    }
}
