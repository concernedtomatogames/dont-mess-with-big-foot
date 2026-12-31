using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace DontMess
{
    /// <summary>Something that the player does with a button, and that they can move to another one.</summary>
    public sealed class PlayerAction
    {
        /// <param name="action">Its name in the input asset.</param>
        /// <param name="part">Which direction, if it is only one of an action with four.</param>
        /// <param name="held">It lasts while the button is down, so it can't be on the mouse wheel.</param>
        /// <param name="nameKey">What the controls page calls it, as a key of the texts, or null if it isn't there.</param>
        internal PlayerAction(string action, string part, bool held, string nameKey)
        {
            Action = action;
            Part = part;
            IsHeld = held;
            NameKey = nameKey;
        }

        public string Action { get; }
        public string Part { get; }
        public bool IsHeld { get; }
        public string NameKey { get; }

        /// <summary>What the controls page calls it, in the language of the player, or null if it isn't there.</summary>
        public string Name => NameKey == null ? null : GameText.Get(NameKey);

        /// <summary>With a gamepad, moving is always for the stick.</summary>
        public bool HasGamepadButton => Part == null;

        public override string ToString() => Action + Part;
    }

    public enum BindingResult
    {
        /// <summary>It already was that button.</summary>
        Same,
        Changed,
        /// <summary>Another action had that button, and got the old one of this action.</summary>
        Swapped,
        /// <summary>Another action has that button and can't take the old one of this action, which is the wheel.</summary>
        Refused,
    }

    /// <summary>
    /// Changes which button does what. Two actions never share a button, and none is left without one.
    /// The menu's own buttons and the one that opens it always stay the same, so nobody can lock themselves out.
    /// </summary>
    public static class KeyBindings
    {
        const string Wheel = "<Mouse>/scroll/";
        const string WheelUp = Wheel + "up";
        const string WheelDown = Wheel + "down";
        const string AnyGamepad = "<Gamepad>";

        /// <summary>The ones on the controls page, from top to bottom.</summary>
        public static readonly IReadOnlyList<PlayerAction> Shown = new[]
        {
            new PlayerAction("Move", "up", true, nameof(GameText.MoveForward)),
            new PlayerAction("Move", "down", true, nameof(GameText.MoveBack)),
            new PlayerAction("Move", "left", true, nameof(GameText.MoveLeft)),
            new PlayerAction("Move", "right", true, nameof(GameText.MoveRight)),
            new PlayerAction("Sprint", null, true, nameof(GameText.Sprint)),
            new PlayerAction("Crouch", null, true, nameof(GameText.Crouch)),
            new PlayerAction("Jump", null, false, nameof(GameText.Jump)),
            new PlayerAction("RaiseCamera", null, true, nameof(GameText.RaiseCamera)),
            new PlayerAction("Primary", null, false, nameof(GameText.Primary)),
            new PlayerAction("Next", null, false, nameof(GameText.Next)),
            new PlayerAction("Previous", null, false, nameof(GameText.Previous)),
            new PlayerAction("Flash", null, false, nameof(GameText.Flash)),
            new PlayerAction("Interact", null, false, nameof(GameText.Interact)),
            new PlayerAction("Photos", null, false, nameof(GameText.Photos)),
            new PlayerAction("WipeLens", null, false, nameof(GameText.WipeTheLens)),
        };

        /// <summary>
        /// The distractions do nothing until TO-DO 3.8, which moves them to the page. They swap like the others already, so they
        /// don't end up on a button that somebody chose for something else.
        /// </summary>
        public static readonly IReadOnlyList<PlayerAction> NotYet = new[]
        {
            new PlayerAction("Slot1", null, false, null),
            new PlayerAction("Slot2", null, false, null),
            new PlayerAction("Slot3", null, false, null),
        };

        /// <summary>The buttons that the game listens to.</summary>
        public static InputActionMap Map => InputSystem.actions.FindActionMap("Player", true);

        /// <summary>The button of an action, for example "&lt;Keyboard&gt;/space", or null if it has none on that device.</summary>
        public static string PathOf(InputActionMap map, PlayerAction action, bool gamepad)
        {
            int index = IndexOf(map, action, gamepad);
            return index < 0 ? null : map.bindings[index].effectivePath;
        }

        /// <param name="other">Who had that button, or null if it was free.</param>
        public static BindingResult Change(InputActionMap map, PlayerAction action, bool gamepad, string path, out PlayerAction other)
        {
            if (action.IsHeld && IsWheel(path))
            {
                throw new ArgumentException(action + " can't be on the wheel", nameof(path));
            }

            string before = PathOf(map, action, gamepad)
                ?? throw new ArgumentException(action + " has no button on that device", nameof(action));
            other = WhoUses(map, gamepad, path);
            if (other == action)
            {
                other = null;
                return BindingResult.Same;
            }

            if (other != null && other.IsHeld && IsWheel(before))
            {
                return BindingResult.Refused;
            }

            Put(map, action, gamepad, path);
            if (other == null)
            {
                return BindingResult.Changed;
            }

            Put(map, other, gamepad, before);
            return BindingResult.Swapped;
        }

        /// <summary>
        /// What was pressed in this frame and can be used for an action, or null. The sticks are for moving and looking, and
        /// Escape and Start for the menu.
        /// </summary>
        /// <param name="button">What to wait for until it is released. Null for the wheel, which can't be held.</param>
        public static string FindPressed(PlayerAction action, bool gamepad, out ButtonControl button)
        {
            button = null;
            if (gamepad)
            {
                if (Gamepad.current is { } pad)
                {
                    button = FirstPressed(
                        pad.buttonSouth, pad.buttonEast, pad.buttonWest, pad.buttonNorth, pad.leftShoulder, pad.rightShoulder,
                        pad.leftTrigger, pad.rightTrigger, pad.leftStickButton, pad.rightStickButton, pad.dpad.up, pad.dpad.down,
                        pad.dpad.left, pad.dpad.right, pad.selectButton);
                }

                return button == null ? null : PathOf(AnyGamepad, button);
            }

            if (Keyboard.current is { } keyboard)
            {
                foreach (KeyControl key in keyboard.allKeys)
                {
                    // The Windows keys take the person out of the game, and F8 reports a bug.
                    if (key != null && key.wasPressedThisFrame
                        && key.keyCode is not (Key.None or Key.Escape or Key.F8 or Key.LeftMeta or Key.RightMeta))
                    {
                        button = key;
                        return PathOf("<Keyboard>", key);
                    }
                }
            }

            if (Mouse.current is { } mouse)
            {
                button = FirstPressed(mouse.leftButton, mouse.rightButton, mouse.middleButton, mouse.backButton, mouse.forwardButton);
                if (button != null)
                {
                    return PathOf("<Mouse>", button);
                }

                float wheel = mouse.scroll.y.ReadValue();
                if (wheel != 0f && !action.IsHeld)
                {
                    return wheel > 0f ? WheelUp : WheelDown;
                }
            }

            return null;
        }

        /// <summary>What is written on a button, in the keyboard's own language.</summary>
        public static string NameOf(string path)
        {
            InputControl control = InputSystem.FindControl(path);
            if (control != null)
            {
                return NameOf(control);
            }

            return path.StartsWith(AnyGamepad, StringComparison.Ordinal)
                ? GameText.OfGamepad(path[(AnyGamepad.Length + 1)..])
                : InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();
        }

        public static string NameOf(InputControl control)
        {
            if (control.device is Mouse mouse)
            {
                // Unity calls them LMB, RMB, UP and DOWN.
                if (control == mouse.leftButton)
                {
                    return GameText.LeftClick;
                }

                if (control == mouse.rightButton)
                {
                    return GameText.RightClick;
                }

                if (control == mouse.middleButton)
                {
                    return GameText.MiddleClick;
                }

                if (control == mouse.scroll.up)
                {
                    return GameText.WheelUp;
                }

                if (control == mouse.scroll.down)
                {
                    return GameText.WheelDown;
                }
            }

            // These have no letter on them, so Unity describes them in English.
            if (control.device is Gamepad pad
                && (control.parent == pad.dpad || control == pad.leftStickButton || control == pad.rightStickButton))
            {
                return GameText.OfGamepad(control.path[(pad.path.Length + 1)..]);
            }

            return (control.shortDisplayName ?? control.displayName).ToUpperInvariant();
        }

        static bool IsWheel(string path) => path.StartsWith(Wheel, StringComparison.OrdinalIgnoreCase);

        static ButtonControl FirstPressed(params ButtonControl[] buttons) => Array.Find(buttons, one => one != null && one.wasPressedThisFrame);

        // Without the name of this one device, so it also works with another gamepad.
        static string PathOf(string layout, InputControl control) => layout + control.path[control.device.path.Length..];

        static PlayerAction WhoUses(InputActionMap map, bool gamepad, string path)
        {
            foreach (IReadOnlyList<PlayerAction> group in new[] { Shown, NotYet })
            {
                foreach (PlayerAction one in group)
                {
                    if (string.Equals(PathOf(map, one, gamepad), path, StringComparison.OrdinalIgnoreCase))
                    {
                        return one;
                    }
                }
            }

            return null;
        }

        static void Put(InputActionMap map, PlayerAction action, bool gamepad, string path) =>
            map.ApplyBindingOverride(IndexOf(map, action, gamepad), new InputBinding { overridePath = path });

        // The original path says the device, because a button only changes for another one of the same device.
        static int IndexOf(InputActionMap map, PlayerAction action, bool gamepad)
        {
            for (int i = 0; i < map.bindings.Count; i++)
            {
                InputBinding binding = map.bindings[i];
                if (binding.action == action.Action && !binding.isComposite
                    && (action.Part == null ? !binding.isPartOfComposite : binding.isPartOfComposite && binding.name == action.Part)
                    && binding.path.StartsWith(AnyGamepad, StringComparison.Ordinal) == gamepad)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
