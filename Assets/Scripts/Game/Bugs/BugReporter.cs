using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// F8 notes what the game is doing, takes a picture of it and asks what is wrong. Only in the editor, in development builds and
    /// in the build for playtests. Nothing leaves the computer. The match goes on while the player writes. The window only shows the
    /// picture: where everything was is in the saved report, for whoever fixes the bug.
    /// </summary>
    public sealed class BugReporter : MonoBehaviour
    {
        const int Remembered = 40;
        const int MaxPictureWidth = 1920;

        [SerializeField] CameraArt art;
        [SerializeField] AudioSource voice;
        [SerializeField] GameObject window;
        [Tooltip("Reads the mouse and the keyboard while the window is open. The menu's own one is off then.")]
        [SerializeField] GameObject events;
        [SerializeField] Text title;
        [SerializeField] RawImage pictureImage;
        [SerializeField] AspectRatioFitter pictureShape;
        [SerializeField] InputField wordsField;
        [SerializeField] Button saveButton;
        [SerializeField] Button cancelButton;

        readonly Queue<string> log = new();
        string lastMessage;
        DateTime when;
        List<string> entities;
        List<string> situation;
        Texture2D picture;

        /// <summary>From the key until the window is gone.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>The folder of the last report, or null.</summary>
        public string LastSaved { get; private set; }

        void Awake()
        {
            window.SetActive(false);
            events.SetActive(false);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PLAYTEST
            saveButton.onClick.AddListener(Save);
            cancelButton.onClick.AddListener(Close);
#else
            Destroy(gameObject);
#endif
        }

        void OnEnable() => Application.logMessageReceived += Remember;

        void OnDisable() => Application.logMessageReceived -= Remember;

        void Update()
        {
            if (Keyboard.current is not { } keyboard)
            {
                return;
            }

            if (!IsOpen)
            {
                if (keyboard.f8Key.wasPressedThisFrame && (Menu.Current == null || !Menu.Current.IsWaitingForAButton))
                {
                    IsOpen = true;
                    StartCoroutine(Open());
                }
            }
            else if (window.activeSelf)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    Close();
                }
                else if (keyboard.ctrlKey.isPressed && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    Save();
                }
            }
        }

        // Everything is noted in the moment of the key, because Bigfoot doesn't wait for the player to write.
        IEnumerator Open()
        {
            when = DateTime.Now;
            entities = BugReport.Entities();
            situation = BugReport.Situation();
            yield return new WaitForEndOfFrame();
            picture = ScreenPicture.Take(MaxPictureWidth);

            pictureImage.texture = picture;
            pictureShape.aspectRatio = (float)picture.width / picture.height;
            title.text = GameText.BugTitle;
            wordsField.text = "";
            if (Menu.Current != null)
            {
                Menu.Current.Suspend(true);
            }

            window.SetActive(true);
            MenuEvents.Set(events, true);
            // The field can only take the keyboard once its events are running.
            yield return null;
            wordsField.Select();
            wordsField.ActivateInputField();
        }

        void Save()
        {
            try
            {
                LastSaved = BugReport.Save(BugReport.Folder, when, wordsField.text, entities, situation, log, picture.EncodeToPNG());
            }
            catch (Exception problem) when (problem is System.IO.IOException or UnauthorizedAccessException)
            {
                // The words stay in the window.
                Debug.LogWarning("The bug report could not be saved: " + problem.Message);
                title.text = GameText.BugNotSaved;
                return;
            }

            Debug.Log("Bug report saved in " + LastSaved);
            Effects.Play(voice, art.paperSlide, 0.5f);
            if (Caption.Current != null)
            {
                Caption.Current.Show(GameText.BugSaved, 3f);
            }

            Close();
        }

        void Close()
        {
            wordsField.DeactivateInputField();
            window.SetActive(false);
            MenuEvents.Set(events, false);
            StartCoroutine(GiveBack());
        }

        // In the next frame, because Escape or Enter would also do something in the menu or in the match.
        IEnumerator GiveBack()
        {
            yield return null;
            if (Menu.Current != null)
            {
                Menu.Current.Suspend(false);
            }

            pictureImage.texture = null;
            Destroy(picture);
            IsOpen = false;
        }

        void Remember(string message, string stack, LogType type)
        {
            // The same error in every frame would push out everything before it.
            if (message == lastMessage)
            {
                return;
            }

            lastMessage = message;
            string where = type is LogType.Log or LogType.Warning ? "" : "\n" + stack.TrimEnd();
            log.Enqueue($"{DateTime.Now:HH:mm:ss} {type}: {message}{where}");
            if (log.Count > Remembered)
            {
                log.Dequeue();
            }
        }
    }
}
