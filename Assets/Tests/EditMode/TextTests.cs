using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace DontMess.Tests
{
    public sealed class TextTests
    {
        static readonly Language[] Languages = (Language[])Enum.GetValues(typeof(Language));

        // The ones that can be chosen on the controls page.
        static readonly string[] GamepadButtons =
        {
            "buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "leftShoulder", "rightShoulder", "leftTrigger", "rightTrigger",
            "leftStickPress", "rightStickPress", "dpad/up", "dpad/down", "dpad/left", "dpad/right", "select",
        };

        /// <summary>Everything that the code can ask for.</summary>
        static IEnumerable<string> KeysOfTheCode()
        {
            const BindingFlags all = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            return typeof(GameText).GetProperties(all).Where(one => one.PropertyType == typeof(string)).Select(one => one.Name)
                .Concat(KeysOf(SessionEnd.None, SessionEnd.Left))
                .Concat(KeysOf(ScoreReason.Activity))
                .Concat(KeysOf<BigFootActivity>())
                .Concat(KeysOf(DistractionKind.None))
                .Concat(KeysOf(DistractionKind.None).Select(one => one.Replace("DistractionKind.", "AboutDistraction.")))
                .Concat(KeysOf(LossReason.None))
                .Concat(Enumerable.Range(0, Session.MaxPlayers).Select(one => "Photographer." + one))
                .Concat(Albums.All.Select(one => "Album." + one.Id))
                .Concat(Unlocks.All.Select(one => "Unlock." + one.Id))
                .Concat(ClothesColor.All.Select(one => "Color." + one.Id))
                .Concat(KeysOf<CharacterKind>().Select(one => one.Replace("CharacterKind", "AboutCharacter")))
                .Concat(Albums.All.Select(one => "AlbumNeeds." + one.Id))
                .Concat(CameraModel.All.Select(one => "Camera." + one.Kind))
                .Concat(Enumerable.Range(1, GroupProgress.LevelCount).SelectMany(one => new[] { "Level." + one, "AboutLevel." + one }))
                .Concat(KeysOf<Language>())
                .Concat(QualitySettings.names.Select(one => "Quality." + one))
                .Concat(GamepadButtons.Select(one => "Gamepad." + one));
        }

        static IEnumerable<string> KeysOf<T>(params T[] silent) where T : Enum =>
            Enum.GetValues(typeof(T)).Cast<T>().Except(silent).Select(one => typeof(T).Name + "." + one);

        [TearDown]
        public void SpeakEnglishAgain() => GameText.Language = Language.English;

        [Test]
        public void EveryLanguageHasTheTextsThatTheGameUsesAndNoOthers([ValueSource(nameof(Languages))] Language language)
        {
            Assert.That(TextTable.Load(language).Keys, Is.EquivalentTo(KeysOfTheCode()));
        }

        [Test]
        public void NoTextIsEmpty([ValueSource(nameof(Languages))] Language language)
        {
            Assert.That(TextTable.Load(language).Where(one => one.Value.Length == 0).Select(one => one.Key), Is.Empty);
        }

        [Test]
        public void EveryLanguageFillsInTheSame([ValueSource(nameof(Languages))] Language language)
        {
            Dictionary<string, string> english = TextTable.Load(Language.English);
            foreach (KeyValuePair<string, string> one in TextTable.Load(language))
            {
                Assert.That(Holes(one.Value), Is.EquivalentTo(Holes(english[one.Key])), one.Key);
                Assert.DoesNotThrow(() => string.Format(one.Value, "a", "b", "c"), one.Key);
            }
        }

        static IEnumerable<string> Holes(string text) => Regex.Matches(text, @"\{\d+\}").Cast<Match>().Select(one => one.Value).Distinct();

        /// <summary>A letter that is missing would come from another font of the computer, or not at all.</summary>
        [Test]
        public void TheFontsHaveEveryLetter(
            [ValueSource(nameof(Languages))] Language language, [Values("LilitaOne-Regular", "PatrickHand-Regular")] string name)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/" + name + ".ttf");
            FontEngine.InitializeFontEngine();
            Assert.That(FontEngine.LoadFontFace(font), Is.EqualTo(FontEngineError.Success));
            IEnumerable<char> missing = TextTable.Load(language).Values.SelectMany(one => one).Distinct()
                .Where(one => !FontEngine.TryGetGlyphIndex(one, out uint glyph) || glyph == 0);
            Assert.That(string.Concat(missing), Is.Empty);
        }

        [Test]
        public void ChangingTheLanguageTellsTheScreen()
        {
            int times = 0;
            void Count() => times++;
            GameText.LanguageChanged += Count;
            GameText.Language = Language.Spanish;
            GameText.Language = Language.Spanish;
            GameText.LanguageChanged -= Count;
            Assert.That(times, Is.EqualTo(1));
            Assert.That(GameText.Win, Is.EqualTo("¡BIGFOOT EXISTE!"));
            Assert.That(GameText.Number(3120), Is.EqualTo("3.120"));
            Assert.That(GameText.Times(1.5f), Is.EqualTo("x1,5"));
        }

        [Test]
        public void TheButtonsOfTheControlsPageFollowTheLanguage()
        {
            string[] english = KeyBindings.Shown.Select(one => one.Name).ToArray();
            GameText.Language = Language.Spanish;
            Assert.That(KeyBindings.Shown.Select(one => one.Name).Intersect(english), Is.Empty);
        }

        [TestCase(SystemLanguage.Spanish, Language.Spanish)]
        [TestCase(SystemLanguage.English, Language.English)]
        [TestCase(SystemLanguage.Portuguese, Language.English)]
        [TestCase(SystemLanguage.Unknown, Language.English)]
        public void TheFirstTimeItSpeaksLikeTheComputer(SystemLanguage computer, Language expected)
        {
            Assert.That(Preferences.LanguageFor(computer), Is.EqualTo(expected));
        }

        [Test]
        public void ATableIsEasyToWrite()
        {
            Dictionary<string, string> table = TextTable.Parse("# A note = nothing\r\n\r\n  One =  a = b \r\nTwo=c\n");
            Assert.That(table, Is.EquivalentTo(new Dictionary<string, string> { ["One"] = "a = b", ["Two"] = "c" }));
            Assert.That(() => TextTable.Parse("One = a\nOne = b"), Throws.ArgumentException);
            Assert.That(() => TextTable.Parse("One"), Throws.TypeOf<FormatException>());
        }

        /// <summary>If it finds none, the menu of the scene is older than its code: Tools > Big Foot > Rebuild Menu In Scene.</summary>
        [Test]
        public void EveryLabelOfTheSceneHasAText()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            string[] keys = Object.FindObjectsByType<GameLabel>(FindObjectsInactive.Include).Select(one => one.Key).Distinct().ToArray();
            Assert.That(keys, Is.Not.Empty);
            Assert.That(keys, Is.SubsetOf(TextTable.Load(Language.English).Keys));
        }
    }
}
