using System;
using UnityEngine.InputSystem;

namespace DontMess
{
    /// <summary>
    /// Something that lasts while its button is down or, if the player prefers it, from one press to the next one. Whoever asks
    /// doesn't need to know which.
    /// </summary>
    public sealed class HeldButton
    {
        readonly InputAction action;
        readonly Func<bool> withOnePress;
        bool on;

        /// <param name="withOnePress">What the player prefers now.</param>
        public HeldButton(InputAction action, Func<bool> withOnePress)
        {
            this.action = action;
            this.withOnePress = withOnePress;
        }

        /// <summary>To show its name.</summary>
        public InputAction Button => action;

        public bool IsPressed() => withOnePress() ? on : action.IsPressed();

        /// <summary>The button went down.</summary>
        public void Press() => on = withOnePress() && !on;

        /// <summary>It ends, as with another press.</summary>
        public void LetGo() => on = false;

        // The action belongs to the project and lives longer than the match.
        internal void Listen() => action.performed += OnPerformed;

        internal void StopListening() => action.performed -= OnPerformed;

        void OnPerformed(InputAction.CallbackContext context) => Press();
    }
}
