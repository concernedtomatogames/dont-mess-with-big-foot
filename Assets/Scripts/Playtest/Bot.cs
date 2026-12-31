using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace DontMess.Playtest
{
    public enum BotDevice
    {
        Gamepad,
        KeyboardAndMouse,
    }

    /// <summary>The buttons of the control table in GDD.md.</summary>
    public enum BotButton
    {
        Sprint,
        Crouch,
        Jump,
        RaiseCamera,
        Primary,
        Next,
        Previous,
        Flash,
        Interact,
        Slot1,
        Slot2,
        Slot3,
        Photos,
        WipeLens,
        Pause,
    }

    /// <summary>
    /// Plays through a virtual gamepad, or keyboard and mouse, so the game can't tell it from a person.
    /// It follows the GDD's control table instead of the input asset, so a wrong binding makes a playtest fail.
    /// </summary>
    public sealed class Bot : IDisposable
    {
        readonly Gamepad gamepad;
        readonly Keyboard keyboard;
        readonly Mouse mouse;

        GamepadState pad;
        KeyboardState keys;
        MouseState pointer;

        public BotDevice Device { get; }

        public Bot(BotDevice device)
        {
            Device = device;
            // The bot plays in a window without focus, next to other instances and to whatever the computer's user does.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice real in InputSystem.devices)
            {
                InputSystem.DisableDevice(real);
            }

            InputSystem.onDeviceChange += IgnoreNewDevices;

            if (device == BotDevice.Gamepad)
            {
                gamepad = InputSystem.AddDevice<Gamepad>("Bot Gamepad");
            }
            else
            {
                keyboard = InputSystem.AddDevice<Keyboard>("Bot Keyboard");
                mouse = InputSystem.AddDevice<Mouse>("Bot Mouse");
            }
        }

        public void Dispose()
        {
            InputSystem.onDeviceChange -= IgnoreNewDevices;
        }

        static void IgnoreNewDevices(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added && !device.name.StartsWith("Bot "))
            {
                InputSystem.DisableDevice(device);
            }
        }

        public bool Supports(BotButton button) =>
            Device == BotDevice.KeyboardAndMouse || button is not (BotButton.Slot1 or BotButton.Slot2 or BotButton.Slot3);

        /// <summary>X is right and Y is forward. The keyboard can only go in eight directions.</summary>
        public void Move(Vector2 direction)
        {
            if (Device == BotDevice.Gamepad)
            {
                pad.leftStick = Vector2.ClampMagnitude(direction, 1f);
            }
            else
            {
                keys.Set(Key.W, direction.y > 0.38f);
                keys.Set(Key.S, direction.y < -0.38f);
                keys.Set(Key.D, direction.x > 0.38f);
                keys.Set(Key.A, direction.x < -0.38f);
            }

            Send();
        }

        /// <summary>Right stick, from -1 to 1. It stays there until it changes. Only for the gamepad.</summary>
        public void LookStick(Vector2 direction)
        {
            pad.rightStick = Vector2.ClampMagnitude(direction, 1f);
            Send();
        }

        /// <summary>Moves the mouse once, in pixels. Only for keyboard and mouse.</summary>
        public void MoveMouse(Vector2 pixels)
        {
            pointer.delta = pixels;
            Send();
            pointer.delta = Vector2.zero;
        }

        /// <summary>Clicks on a point of the screen, in pixels from the bottom left. Only for keyboard and mouse.</summary>
        public IEnumerator Click(Vector2 point)
        {
            pointer.position = point;
            Send();
            yield return null;
            yield return null;
            yield return Tap(BotButton.Primary);
        }

        public void Press(BotButton button) => Set(button, true);

        public void Release(BotButton button) => Set(button, false);

        /// <summary>Presses for a few frames and lets go.</summary>
        public IEnumerator Tap(BotButton button)
        {
            Press(button);
            yield return null;
            yield return null;
            Release(button);
            yield return null;
        }

        /// <summary>Presses keys that are not in the control table, one after the other, and lets go of all. Only for the keyboard.</summary>
        public IEnumerator Tap(params Key[] together)
        {
            foreach (Key key in together)
            {
                keys.Set(key, true);
                Send();
                yield return null;
            }

            yield return null;
            foreach (Key key in together)
            {
                keys.Set(key, false);
            }

            Send();
            yield return null;
        }

        public void ReleaseEverything()
        {
            pad = default;
            keys = default;
            pointer = default;
            Send();
        }

        public void Set(BotButton button, bool down)
        {
            if (Device == BotDevice.Gamepad)
            {
                SetGamepad(button, down);
            }
            else
            {
                SetKeyboardOrMouse(button, down);
            }

            Send();
            pointer.scroll = Vector2.zero;
        }

        void SetGamepad(BotButton button, bool down)
        {
            switch (button)
            {
                case BotButton.RaiseCamera:
                    pad.leftTrigger = down ? 1f : 0f;
                    break;
                case BotButton.Primary:
                    pad.rightTrigger = down ? 1f : 0f;
                    break;
                default:
                    pad = pad.WithButton(
                        button switch
                        {
                            BotButton.Sprint => GamepadButton.LeftStick,
                            BotButton.Crouch => GamepadButton.B,
                            BotButton.Jump => GamepadButton.A,
                            BotButton.Next => GamepadButton.RightShoulder,
                            BotButton.Previous => GamepadButton.LeftShoulder,
                            BotButton.Flash => GamepadButton.Y,
                            BotButton.Interact => GamepadButton.X,
                            BotButton.Photos => GamepadButton.DpadUp,
                            BotButton.WipeLens => GamepadButton.DpadDown,
                            BotButton.Pause => GamepadButton.Start,
                            _ => throw new ArgumentException(button + " is not on the gamepad"),
                        },
                        down);
                    break;
            }
        }

        void SetKeyboardOrMouse(BotButton button, bool down)
        {
            switch (button)
            {
                case BotButton.RaiseCamera:
                    pointer = pointer.WithButton(MouseButton.Right, down);
                    break;
                case BotButton.Primary:
                    pointer = pointer.WithButton(MouseButton.Left, down);
                    break;
                // The wheel has no "held" state: one press is one notch.
                case BotButton.Next:
                    pointer.scroll = down ? Vector2.up : Vector2.zero;
                    break;
                case BotButton.Previous:
                    pointer.scroll = down ? Vector2.down : Vector2.zero;
                    break;
                default:
                    keys.Set(
                        button switch
                        {
                            BotButton.Sprint => Key.LeftShift,
                            BotButton.Crouch => Key.LeftCtrl,
                            BotButton.Jump => Key.Space,
                            BotButton.Flash => Key.F,
                            BotButton.Interact => Key.E,
                            BotButton.Slot1 => Key.Digit1,
                            BotButton.Slot2 => Key.Digit2,
                            BotButton.Slot3 => Key.Digit3,
                            BotButton.Photos => Key.Tab,
                            BotButton.WipeLens => Key.R,
                            BotButton.Pause => Key.Escape,
                            _ => throw new ArgumentOutOfRangeException(nameof(button)),
                        },
                        down);
                    break;
            }
        }

        void Send()
        {
            if (Device == BotDevice.Gamepad)
            {
                InputSystem.QueueStateEvent(gamepad, pad);
            }
            else
            {
                InputSystem.QueueStateEvent(keyboard, keys);
                InputSystem.QueueStateEvent(mouse, pointer);
            }
        }
    }
}
