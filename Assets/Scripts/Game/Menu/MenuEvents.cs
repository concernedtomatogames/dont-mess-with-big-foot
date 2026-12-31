using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace DontMess
{
    /// <summary>Turns on and off what reads the mouse, the keyboard and the gamepad for a menu.</summary>
    public static class MenuEvents
    {
        public static void Set(GameObject events, bool on)
        {
            if (events.activeSelf == on)
            {
                return;
            }

            events.SetActive(on);
            if (on)
            {
                // It only hears about the mouse when it moves, and a click without moving it first would land in a corner. The
                // project's actions are always on, and one only says where it is when it goes from off to on.
                InputAction point = events.GetComponent<InputSystemUIInputModule>().point.action;
                point.Disable();
                point.Enable();
            }
        }
    }
}
