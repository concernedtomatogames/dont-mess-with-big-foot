using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>Shows which button does what, and changes them: choose one and press the new one.</summary>
    public sealed class ControlsPage : MonoBehaviour
    {
        const string Waiting = "...";

        [SerializeField] CameraArt art;
        [Tooltip("What reads the devices for the menu. It is off while this waits for a button, which may be one of the menu's.")]
        [SerializeField] GameObject events;
        [SerializeField] AudioSource voice;
        [SerializeField] Text hint;
        [Tooltip("One for each action of KeyBindings.Shown, in the same order.")]
        [SerializeField] Button[] keys;
        [Tooltip("The same for the gamepad. Empty where the action has no button.")]
        [SerializeField] Button[] gamepadButtons;
        [SerializeField] Button resetButton;

        PlayerAction changing;
        bool onGamepad;
        int listenFrom;
        ButtonControl toRelease;
        bool closing;

        /// <summary>It is waiting for a button, so none of them is for the menu.</summary>
        public bool IsBusy => changing != null || closing;

        /// <summary>What it says at the top.</summary>
        public string Hint => hint.text;

        /// <summary>The first one, for the gamepad to start from.</summary>
        public GameObject First => keys[0].gameObject;

        void Awake()
        {
            for (int i = 0; i < KeyBindings.Shown.Count; i++)
            {
                PlayerAction action = KeyBindings.Shown[i];
                keys[i].onClick.AddListener(() => Listen(action, false));
                if (action.HasGamepadButton)
                {
                    gamepadButtons[i].onClick.AddListener(() => Listen(action, true));
                }
            }

            resetButton.onClick.AddListener(Restore);
        }

        void OnEnable()
        {
            hint.text = GameText.ChangeControls;
            Write();
        }

        // The match can end while it waits. Then the menu already opened another page.
        void OnDisable()
        {
            changing = null;
            toRelease = null;
            closing = false;
        }

        void Update()
        {
            if (closing)
            {
                // Until then, the same press would also choose something in the menu, or close the page.
                if (toRelease == null || !toRelease.device.added || !toRelease.isPressed)
                {
                    Close();
                }
            }
            else if (changing != null && Time.frameCount >= listenFrom)
            {
                ButtonControl cancel = PressedCancel();
                if (cancel != null)
                {
                    toRelease = cancel;
                    closing = true;
                    hint.text = GameText.ChangeControls;
                    Write();
                }
                else if (KeyBindings.FindPressed(changing, onGamepad, out toRelease) is { } path)
                {
                    Change(path);
                }
            }
        }

        void Listen(PlayerAction action, bool gamepad)
        {
            changing = action;
            onGamepad = gamepad;
            // The press that chose it is still this frame's.
            listenFrom = Time.frameCount + 1;
            MenuEvents.Set(events, false);
            hint.text = GameText.PressFor(action, gamepad);
            LabelOf(Chosen).text = Waiting;
        }

        void Change(string path)
        {
            InputActionMap map = KeyBindings.Map;
            BindingResult result = KeyBindings.Change(map, changing, onGamepad, path, out PlayerAction other);
            Preferences.SaveBindings();
            hint.text = result switch
            {
                BindingResult.Refused => GameText.CanNotSwap(KeyBindings.NameOf(path), other),
                // The others have nothing to say to the player until they do something.
                BindingResult.Swapped when other.Name != null =>
                    GameText.Swapped(changing, other, KeyBindings.NameOf(KeyBindings.PathOf(map, other, onGamepad))),
                _ => GameText.ChangeControls,
            };
            Effects.Play(voice, art.paperSlide, 0.5f);
            Write();
            closing = true;
        }

        void Close()
        {
            GameObject chosen = Chosen.gameObject;
            changing = null;
            toRelease = null;
            closing = false;
            MenuEvents.Set(events, true);
            events.GetComponent<EventSystem>().SetSelectedGameObject(chosen);
        }

        void Restore()
        {
            KeyBindings.Map.RemoveAllBindingOverrides();
            Preferences.SaveBindings();
            hint.text = GameText.ControlsRestored;
            Write();
        }

        Button Chosen
        {
            get
            {
                for (int i = 0; i < KeyBindings.Shown.Count; i++)
                {
                    if (KeyBindings.Shown[i] == changing)
                    {
                        return onGamepad ? gamepadButtons[i] : keys[i];
                    }
                }

                return keys[0];
            }
        }

        void Write()
        {
            InputActionMap map = KeyBindings.Map;
            for (int i = 0; i < KeyBindings.Shown.Count; i++)
            {
                PlayerAction action = KeyBindings.Shown[i];
                LabelOf(keys[i]).text = KeyBindings.NameOf(KeyBindings.PathOf(map, action, false));
                if (action.HasGamepadButton)
                {
                    LabelOf(gamepadButtons[i]).text = KeyBindings.NameOf(KeyBindings.PathOf(map, action, true));
                }
            }
        }

        static Text LabelOf(Button button) => button.GetComponentInChildren<Text>(true);

        // Any of the two, because someone may choose the gamepad's side without having one.
        static ButtonControl PressedCancel()
        {
            if (Keyboard.current is { } keyboard && keyboard.escapeKey.wasPressedThisFrame)
            {
                return keyboard.escapeKey;
            }

            return Gamepad.current is { } pad && pad.startButton.wasPressedThisFrame ? pad.startButton : null;
        }
    }
}
