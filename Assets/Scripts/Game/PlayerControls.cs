using UnityEngine;
using UnityEngine.InputSystem;

namespace DontMess
{
    /// <summary>
    /// What the person at this computer wants to do, from the control table in GDD.md or with the buttons they chose instead.
    /// </summary>
    public sealed class PlayerControls
    {
        const float DegreesPerMousePixel = 0.08f;
        const float StickDegreesPerSecond = 170f;

        readonly InputActionMap map = KeyBindings.Map;
        readonly InputAction look;
        readonly InputAction lookStick;

        public PlayerControls()
        {
            Move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            lookStick = map.FindAction("LookStick", true);
            Sprint = new HeldButton(map.FindAction("Sprint", true), () => Preferences.SprintWithOnePress);
            Crouch = new HeldButton(map.FindAction("Crouch", true), () => Preferences.CrouchWithOnePress);
            Jump = map.FindAction("Jump", true);
            RaiseCamera = new HeldButton(map.FindAction("RaiseCamera", true), () => Preferences.CameraWithOnePress);
            Primary = map.FindAction("Primary", true);
            Next = map.FindAction("Next", true);
            Previous = map.FindAction("Previous", true);
            Flash = map.FindAction("Flash", true);
            Interact = map.FindAction("Interact", true);
            Photos = map.FindAction("Photos", true);
            WipeLens = map.FindAction("WipeLens", true);
            Pause = map.FindAction("Pause", true);
            Slots = new[] { map.FindAction("Slot1", true), map.FindAction("Slot2", true), map.FindAction("Slot3", true) };
        }

        public InputAction Move { get; }
        /// <summary>With one press, it ends when they stop.</summary>
        public HeldButton Sprint { get; }
        public HeldButton Crouch { get; }
        public InputAction Jump { get; }
        public HeldButton RaiseCamera { get; }
        /// <summary>Takes a photo, drops one while looking at them, or throws what is in the hand.</summary>
        public InputAction Primary { get; }
        public InputAction Next { get; }
        public InputAction Previous { get; }
        public InputAction Flash { get; }
        public InputAction Interact { get; }
        public InputAction Photos { get; }
        public InputAction WipeLens { get; }
        /// <summary>One for each distraction. A gamepad has none, and chooses with Next and Previous.</summary>
        public InputAction[] Slots { get; }
        /// <summary>Opens and closes the menu.</summary>
        public InputAction Pause { get; }

        public void Enable()
        {
            map.Enable();
            Sprint.Listen();
            Crouch.Listen();
            RaiseCamera.Listen();
            Move.canceled += OnStopped;
        }

        /// <summary>While the menu is open, every other button is for the menu. The match goes on for everyone.</summary>
        public void SetPaused(bool paused)
        {
            if (paused)
            {
                // As if they took their hands off, whichever way they press.
                Sprint.LetGo();
                Crouch.LetGo();
                RaiseCamera.LetGo();
                map.Disable();
                Pause.Enable();
            }
            else
            {
                map.Enable();
            }
        }

        public void Disable()
        {
            Sprint.StopListening();
            Crouch.StopListening();
            RaiseCamera.StopListening();
            Move.canceled -= OnStopped;
            map.Disable();
        }

        void OnStopped(InputAction.CallbackContext context) => Sprint.LetGo();

        /// <summary>What is written on the button of an action, on the device the person used last.</summary>
        public string NameOf(InputAction action)
        {
            bool gamepad = Gamepad.current != null && Gamepad.current.lastUpdateTime
                >= System.Math.Max(Keyboard.current?.lastUpdateTime ?? 0d, Mouse.current?.lastUpdateTime ?? 0d);
            foreach (InputControl control in action.controls)
            {
                if (control.device is Gamepad == gamepad)
                {
                    return KeyBindings.NameOf(control);
                }
            }

            return "";
        }

        /// <summary>How much to turn in this frame, in degrees. X is right and Y is up.</summary>
        public Vector2 LookDegrees(float deltaTime)
        {
            Vector2 stick = lookStick.ReadValue<Vector2>();
            // Small pushes aim finely and full pushes turn quickly.
            stick *= stick.magnitude;
            Vector2 turn = look.ReadValue<Vector2>() * (DegreesPerMousePixel * Preferences.MouseSensitivity)
                + stick * (StickDegreesPerSecond * Preferences.StickSensitivity * deltaTime);
            return Preferences.InvertedLook ? new Vector2(turn.x, -turn.y) : turn;
        }
    }
}
