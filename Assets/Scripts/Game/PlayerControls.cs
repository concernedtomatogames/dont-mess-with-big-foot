using UnityEngine;
using UnityEngine.InputSystem;

namespace DontMess
{
    /// <summary>What the person at this computer wants to do, from the control table in GDD.md.</summary>
    public sealed class PlayerControls
    {
        const float DegreesPerMousePixel = 0.08f;
        const float StickDegreesPerSecond = 170f;

        readonly InputActionMap map = InputSystem.actions.FindActionMap("Player", true);
        readonly InputAction look;
        readonly InputAction lookStick;

        public PlayerControls()
        {
            Move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            lookStick = map.FindAction("LookStick", true);
            Sprint = map.FindAction("Sprint", true);
            Crouch = map.FindAction("Crouch", true);
            Jump = map.FindAction("Jump", true);
        }

        public InputAction Move { get; }
        public InputAction Sprint { get; }
        public InputAction Crouch { get; }
        public InputAction Jump { get; }

        /// <summary>Multiplies how much the view turns. 1 is the default.</summary>
        public float Sensitivity { get; set; } = 1f;

        public void Enable() => map.Enable();

        public void Disable() => map.Disable();

        /// <summary>How much to turn in this frame, in degrees. X is right and Y is up.</summary>
        public Vector2 LookDegrees(float deltaTime)
        {
            Vector2 stick = lookStick.ReadValue<Vector2>();
            // Small pushes aim finely and full pushes turn quickly.
            stick *= stick.magnitude;
            return (look.ReadValue<Vector2>() * DegreesPerMousePixel + stick * (StickDegreesPerSecond * deltaTime)) * Sensitivity;
        }
    }
}
