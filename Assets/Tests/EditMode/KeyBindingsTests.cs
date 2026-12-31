using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DontMess.Tests
{
    public sealed class KeyBindingsTests
    {
        InputActionAsset asset;
        InputActionMap map;

        // A copy, so the project keeps its own buttons.
        [SetUp]
        public void Copy()
        {
            asset = InputActionAsset.FromJson(InputSystem.actions.ToJson());
            map = asset.FindActionMap("Player", true);
        }

        [TearDown]
        public void Delete() => Object.DestroyImmediate(asset);

        static PlayerAction Find(string name) => KeyBindings.Shown.Single(one => one.ToString() == name);

        string Key(string name) => KeyBindings.PathOf(map, Find(name), false);

        string Pad(string name) => KeyBindings.PathOf(map, Find(name), true);

        [Test]
        public void EveryActionCanBeChangedExceptLookingAndTheMenu()
        {
            IEnumerable<string> known = KeyBindings.Shown.Select(one => one.Action);
            Assert.That(known.Concat(new[] { "Look", "LookStick", "Pause" }).Distinct(), Is.EquivalentTo(map.actions.Select(one => one.name)));
        }

        [Test]
        public void EveryActionHasAButton()
        {
            foreach (PlayerAction one in KeyBindings.Shown)
            {
                Assert.That(KeyBindings.PathOf(map, one, false), Is.Not.Null.And.Not.Empty, one + " on the keyboard");
                Assert.That(KeyBindings.PathOf(map, one, true) != null, Is.EqualTo(one.HasGamepadButton), one + " on the gamepad");
            }
        }

        [Test]
        public void NoButtonStartsWithTwoActions([Values] bool gamepad)
        {
            Assert.That(PathsOf(gamepad), Is.Unique);
        }

        [Test]
        public void TakesAFreeButton()
        {
            Assert.That(KeyBindings.Change(map, Find("Jump"), false, "<Keyboard>/j", out PlayerAction other), Is.EqualTo(BindingResult.Changed));
            Assert.That(other, Is.Null);
            Assert.That(Key("Jump"), Is.EqualTo("<Keyboard>/j"));
            Assert.That(Pad("Jump"), Is.EqualTo("<Gamepad>/buttonSouth"), "The other device stays as it was");
        }

        [Test]
        public void SwapsWithWhoHadTheButton()
        {
            Assert.That(KeyBindings.Change(map, Find("Jump"), false, "<Keyboard>/w", out PlayerAction other), Is.EqualTo(BindingResult.Swapped));
            Assert.That(other, Is.SameAs(Find("Moveup")));
            Assert.That(Key("Jump"), Is.EqualTo("<Keyboard>/w"));
            Assert.That(Key("Moveup"), Is.EqualTo("<Keyboard>/space"));
        }

        [Test]
        public void SwapsOnTheGamepadToo()
        {
            Assert.That(KeyBindings.Change(map, Find("Jump"), true, "<Gamepad>/buttonNorth", out _), Is.EqualTo(BindingResult.Swapped));
            Assert.That(Pad("Flash"), Is.EqualTo("<Gamepad>/buttonSouth"));
        }

        [Test]
        public void TheDistractionsAreOnThePageButOnlyForTheKeyboard()
        {
            for (int slot = 1; slot <= DistractionSet.Slots; slot++)
            {
                Assert.That(Key("Slot" + slot), Is.EqualTo("<Keyboard>/" + slot));
                Assert.That(Find("Slot" + slot).HasGamepadButton, Is.False);
            }

            Assert.That(KeyBindings.Change(map, Find("Slot1"), false, "<Keyboard>/f", out PlayerAction other), Is.EqualTo(BindingResult.Swapped));
            Assert.That(other, Is.SameAs(Find("Flash")));
        }

        [Test]
        public void TheSameButtonChangesNothing()
        {
            Assert.That(KeyBindings.Change(map, Find("Jump"), false, "<Keyboard>/space", out PlayerAction other), Is.EqualTo(BindingResult.Same));
            Assert.That(other, Is.Null);
            Assert.That(map.bindings.Any(one => one.overridePath != null), Is.False);
        }

        [Test]
        public void WhatIsHeldNeverGetsTheWheel()
        {
            // Sprinting would get the wheel in exchange.
            Assert.That(KeyBindings.Change(map, Find("Next"), false, "<Keyboard>/leftShift", out PlayerAction other), Is.EqualTo(BindingResult.Refused));
            Assert.That(other, Is.SameAs(Find("Sprint")));
            Assert.That(Key("Next"), Is.EqualTo("<Mouse>/scroll/up"));
            Assert.That(Key("Sprint"), Is.EqualTo("<Keyboard>/leftShift"));
            Assert.That(() => KeyBindings.Change(map, Find("Sprint"), false, "<Mouse>/scroll/up", out _), Throws.ArgumentException);
        }

        [Test]
        public void WhatIsTappedCanTakeTheWheel()
        {
            Assert.That(KeyBindings.Change(map, Find("Jump"), false, "<Mouse>/scroll/up", out _), Is.EqualTo(BindingResult.Swapped));
            Assert.That(Key("Next"), Is.EqualTo("<Keyboard>/space"));
        }

        [Test]
        public void StaysWithoutRepeatedButtonsAfterManyChanges([Values] bool gamepad)
        {
            var random = new System.Random(7);
            PlayerAction[] all = KeyBindings.Shown.Where(one => !gamepad || one.HasGamepadButton).ToArray();
            for (int i = 0; i < 300; i++)
            {
                PlayerAction action = all[random.Next(all.Length)];
                string path = PathsOf(gamepad)[random.Next(all.Length)];
                if (!(action.IsHeld && path.Contains("scroll")))
                {
                    KeyBindings.Change(map, action, gamepad, path, out _);
                }
            }

            Assert.That(PathsOf(gamepad), Is.Unique);
            Assert.That(PathsOf(gamepad), Has.None.Null);
        }

        [Test]
        public void ComesBackAsItWasSaved()
        {
            KeyBindings.Change(map, Find("Jump"), false, "<Keyboard>/w", out _);
            KeyBindings.Change(map, Find("Crouch"), true, "<Gamepad>/dpad/left", out _);
            string saved = map.SaveBindingOverridesAsJson();
            map.RemoveAllBindingOverrides();
            Assert.That(Key("Jump"), Is.EqualTo("<Keyboard>/space"));

            map.LoadBindingOverridesFromJson(saved);
            Assert.That(Key("Jump"), Is.EqualTo("<Keyboard>/w"));
            Assert.That(Key("Moveup"), Is.EqualTo("<Keyboard>/space"));
            Assert.That(Pad("Crouch"), Is.EqualTo("<Gamepad>/dpad/left"));

            // What Preferences does when nothing was saved.
            map.LoadBindingOverridesFromJson("");
            Assert.That(Key("Jump"), Is.EqualTo("<Keyboard>/space"));
        }

        List<string> PathsOf(bool gamepad) => KeyBindings.Shown.Where(one => !gamepad || one.HasGamepadButton)
            .Select(one => KeyBindings.PathOf(map, one, gamepad)).ToList();
    }
}
