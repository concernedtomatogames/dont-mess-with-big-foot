using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DontMess.Playtest
{
    /// <summary>
    /// Alone: goes through every page, changes the settings and a button, writes wrong addresses, hosts, pauses and leaves.
    /// With two: the one who joined leaves from the menu and joins again from it.
    /// </summary>
    public sealed class MenuScenario : Scenario
    {
        // Nothing listens there.
        const string EmptyAddress = "127.0.0.1:9";

        public override bool UsesMenu => true;

        public override float TimeLimit => 240f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            Menu menu = Menu.Current;
            var session = Object.FindAnyObjectByType<Session>();
            if (test.Players == 1)
            {
                yield return test.WaitUntil(() => menu.Page == MenuPage.Main, 2f, "the menu to open by itself");
                test.Check(menu.Message == "", "nothing to say at the start");
                yield return test.Wait(1f);
                yield return test.Shot("main");
                yield return ChangeSettings(test, menu);
                yield return JoinNobody(test, menu, session);
                yield return Press(test, "Main/Host");
                yield return test.WaitUntil(() => session.State == SessionStatus.Playing, 5f, "to host from the menu");
                yield return PlayWithOtherButtons(test, menu);
            }

            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => menu.Page == MenuPage.None && Photographer.Local != null, 1f, "the menu to close");
            yield return Pause(test, menu);

            if (test.Players == 1)
            {
                yield return Leave(test, menu, session);
                // The scene must be ready for another match.
                yield return Press(test, "Main/Host");
                yield return test.WaitUntil(() => Photographer.Local != null && menu.Page == MenuPage.None, 5f, "to host again");
                yield return test.Wait(1f);
            }
            else if (!NetworkManager.Singleton.IsHost)
            {
                yield return Leave(test, menu, session);
                yield return Press(test, "Main/Join");
                FieldOf("Join/Address").text = "127.0.0.1:" + LaunchOptions.Current.Get("port");
                yield return Press(test, "Join/Connect");
                yield return test.WaitUntil(() => session.State == SessionStatus.Playing, 10f, "to join from the menu");
                yield return test.WaitForEveryone();
                yield return test.Wait(2f);
            }
            else
            {
                yield return test.WaitUntil(() => Photographer.All.Count < test.Players, 30f, "the other one to leave");
                yield return test.WaitUntil(() => Photographer.All.Count == test.Players, 20f, "the other one to come back");
            }
        }

        static IEnumerator ChangeSettings(PlaytestRunner test, Menu menu)
        {
            yield return Press(test, "Main/Settings");
            test.Check(menu.Page == MenuPage.Settings, "the settings, not " + menu.Page);
            yield return test.Shot("settings");
            int quality = QualitySettings.GetQualityLevel();
            yield return ChangeGameSettings(test);
            yield return ChangeScreenSettings(test);

            yield return Press(test, "Settings/Reset");
            test.Check(menu.Message == GameText.SettingsRestored, "to know that everything was reset, not " + menu.Message);
            test.Check(Preferences.ScreenShake && Preferences.FrameLimit == 0, "the first settings again");
            test.Check(QualitySettings.GetQualityLevel() == quality && QualitySettings.vSyncCount == 0, "the quality of the start");
            yield return test.WaitUntil(IsTheRightSize, 2f, "the window of the start, " + Preferences.Resolution);
            yield return test.Wait(0.5f);

            yield return Press(test, "Settings/Controls");
            float mouse = Preferences.MouseSensitivity;
            float stick = Preferences.StickSensitivity;
            yield return Raise(test, "ControlSettings/Mouse");
            test.Check(Preferences.MouseSensitivity > mouse && Preferences.StickSensitivity == stick, "only the mouse to turn faster");
            yield return Raise(test, "ControlSettings/Stick");
            test.Check(Preferences.StickSensitivity > stick, "the stick to turn faster than " + stick);
            yield return ChangeControls(test, menu);
            yield return test.Shot("settings-controls");
            yield return Press(test, "ControlSettings/Back");
            yield return Press(test, "Settings/Back");
            test.Check(menu.Page == MenuPage.Main, "to go back, not to " + menu.Page);
        }

        /// <summary>The words that are already on the screen must change too.</summary>
        static IEnumerator ChangeGameSettings(PlaytestRunner test)
        {
            yield return Press(test, "Settings/Game");
            float loudness = AudioListener.volume;
            yield return Raise(test, "GameSettings/Volume");
            test.Check(AudioListener.volume > loudness, "to hear more than " + loudness);
            // They start at the most.
            yield return Lower(test, "GameSettings/Music");
            test.Check(Preferences.MusicVolume < 1f && Preferences.EffectsVolume == 1f, "only the music to be quieter");
            yield return Lower(test, "GameSettings/Effects");
            test.Check(Preferences.EffectsVolume < 1f, "the effects to be quieter");
            yield return ChooseNext(test, "GameSettings/Shake");
            test.Check(!Preferences.ScreenShake, "no screen shake");

            string back = LabelOf("GameSettings/Back");
            yield return ChooseNext(test, "GameSettings/Language");
            test.Check(GameText.Language == Language.Spanish && LabelOf("GameSettings/Back") != back, "the menu in Spanish");
            yield return test.Shot("settings-spanish");
            yield return ChooseNext(test, "GameSettings/Language");
            test.Check(LabelOf("GameSettings/Back") == back, "the menu in English again");
            yield return Press(test, "GameSettings/Back");
        }

        /// <summary>Fullscreen stays as it is, because it would cover what the computer's user is doing.</summary>
        static IEnumerator ChangeScreenSettings(PlaytestRunner test)
        {
            yield return Press(test, "Settings/Screen");
            yield return ChooseNext(test, "ScreenSettings/FrameLimit");
            test.Check(Preferences.FrameLimit > 0 && Application.targetFrameRate == Preferences.FrameLimit, "a limit of frames");
            yield return ChooseNext(test, "ScreenSettings/VSync");
            test.Check(QualitySettings.vSyncCount == 1, "VSync");
            test.Check(!Find("ScreenSettings/FrameLimit").GetComponent<MenuOption>().interactable, "VSync to replace the limit");

            int quality = QualitySettings.GetQualityLevel();
            yield return ChooseNext(test, "ScreenSettings/Quality");
            test.Check(QualitySettings.GetQualityLevel() != quality && QualitySettings.vSyncCount == 1, "another quality, still with VSync");
            yield return ChooseNext(test, "ScreenSettings/Resolution");
            yield return test.WaitUntil(IsTheRightSize, 2f, "a window of " + Preferences.Resolution);
            yield return test.Wait(0.5f);
            yield return test.Shot("settings-screen");
            yield return Press(test, "ScreenSettings/Back");
        }

        static bool IsTheRightSize() => new Vector2Int(Screen.width, Screen.height) == Preferences.Resolution;

        /// <summary>Jumping and picking up change places. On the gamepad, the new button also means something for the menu.</summary>
        static IEnumerator ChangeControls(PlaytestRunner test, Menu menu)
        {
            yield return Press(test, "ControlSettings/Buttons");
            test.Check(menu.Page == MenuPage.Controls, "the controls, not " + menu.Page);
            bool gamepad = test.Bot.Device == BotDevice.Gamepad;
            string side = gamepad ? "Pad" : "Key";
            var page = Find("Controls").GetComponent<ControlsPage>();
            string jump = LabelOf("Controls/Jump" + side);
            string interact = LabelOf("Controls/Interact" + side);
            test.Check(jump.Length > 0 && interact.Length > 0 && jump != interact, "a name on each button, not " + jump + " and " + interact);

            yield return Press(test, "Controls/Jump" + side);
            test.Check(page.IsBusy, "to wait for a button");
            yield return test.Bot.Tap(BotButton.Pause);
            yield return test.WaitUntil(() => !page.IsBusy, 0.5f, "to cancel");
            yield return test.Wait(0.2f);
            test.Check(menu.Page == MenuPage.Controls && LabelOf("Controls/Jump" + side) == jump, "canceling to change nothing");

            // B on the gamepad goes back, and here it must not.
            yield return Press(test, "Controls/Jump" + side);
            yield return test.Bot.Tap(BotButton.Crouch);
            yield return test.WaitUntil(() => !page.IsBusy, 0.5f, "to take the button of crouching");
            yield return test.Wait(0.2f);
            test.Check(menu.Page == MenuPage.Controls && LabelOf("Controls/Crouch" + side) == jump, "crouching to get the old button");
            yield return Press(test, "Controls/Reset");
            test.Check(LabelOf("Controls/Jump" + side) == jump, "the original button of jumping");

            yield return Press(test, "Controls/Jump" + side);
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => !page.IsBusy, 0.5f, "to take the button of picking up");
            test.Check(LabelOf("Controls/Jump" + side) == interact && LabelOf("Controls/Interact" + side) == jump, "both to change places");
            test.Check(page.Hint.Contains(GameText.Interact), "to say what happened, not " + page.Hint);
            yield return test.Shot("controls");
            yield return Press(test, "Controls/Back");
            test.Check(menu.Page == MenuPage.ControlSettings, "to go back to the settings, not to " + menu.Page);
        }

        /// <summary>
        /// The new button jumps and the old one doesn't, until they are reset from the pause. Then it plays with one press to
        /// crouch and the look upside down, and resets everything.
        /// </summary>
        static IEnumerator PlayWithOtherButtons(PlaytestRunner test, Menu menu)
        {
            yield return test.WaitUntil(() => menu.Page == MenuPage.None && Photographer.Local != null, 5f, "to be in the match");
            yield return test.Wait(1f);
            yield return Jump(test, BotButton.Interact, true);
            yield return Jump(test, BotButton.Jump, false);

            yield return test.Bot.Tap(BotButton.Pause);
            yield return Press(test, "Pause/Settings");
            yield return Press(test, "Settings/Controls");
            yield return ChooseNext(test, "ControlSettings/Crouch");
            yield return ChooseNext(test, "ControlSettings/VerticalLook");
            yield return Press(test, "ControlSettings/Buttons");
            yield return Press(test, "Controls/Reset");
            yield return Press(test, "Controls/Back");
            yield return Press(test, "ControlSettings/Back");
            yield return Press(test, "Settings/Back");
            yield return Press(test, "Pause/Resume");
            yield return test.Wait(0.5f);
            yield return Jump(test, BotButton.Interact, false);
            yield return Jump(test, BotButton.Jump, true);
            yield return Crouch(test, true);
            yield return Crouch(test, false);
            yield return LookUp(test, true);

            yield return test.Bot.Tap(BotButton.Pause);
            yield return Press(test, "Pause/Settings");
            yield return Press(test, "Settings/Reset");
            yield return Press(test, "Settings/Back");
            yield return Press(test, "Pause/Resume");
            yield return test.Wait(0.5f);
            yield return LookUp(test, false);
            yield return Crouch(test, false);
        }

        /// <summary>One press and nothing else.</summary>
        static IEnumerator Crouch(PlaytestRunner test, bool stays)
        {
            yield return test.Bot.Tap(BotButton.Crouch);
            yield return test.Wait(0.4f);
            bool crouches = Photographer.Local.Movement.Stance == Stance.Crouching;
            test.Check(crouches == stays, stays ? "one press to be enough to crouch" : "to stand after a press");
        }

        static IEnumerator LookUp(PlaytestRunner test, bool inverted)
        {
            float before = Photographer.Local.Movement.Pitch;
            if (test.Bot.Device == BotDevice.Gamepad)
            {
                test.Bot.LookStick(Vector2.up);
                yield return test.Wait(0.1f);
                test.Bot.LookStick(Vector2.zero);
            }
            else
            {
                test.Bot.MoveMouse(new Vector2(0f, 100f));
            }

            yield return test.Wait(0.2f);
            // Positive is down.
            float turned = Photographer.Local.Movement.Pitch - before;
            test.Check(inverted ? turned > 1f : turned < -1f, "to look " + (inverted ? "down" : "up") + ", not to turn " + turned);
        }

        static IEnumerator Jump(PlaytestRunner test, BotButton button, bool expected)
        {
            Transform me = Photographer.Local.transform;
            float ground = me.position.y;
            float highest = ground;
            yield return test.Bot.Tap(button);
            for (float until = Time.time + 1.2f; Time.time < until;)
            {
                highest = Mathf.Max(highest, me.position.y);
                yield return null;
            }

            test.Check(highest > ground + 0.3f == expected, button + (expected ? " to jump" : " not to jump"));
        }

        static IEnumerator JoinNobody(PlaytestRunner test, Menu menu, Session session)
        {
            yield return Press(test, "Main/Join");
            FieldOf("Join/Address").text = "Bigfoot's house";
            yield return Press(test, "Join/Connect");
            test.Check(menu.Page == MenuPage.Join && (menu.Message == GameText.BadAddress || menu.Message == GameText.BadCode), "a complaint about the address");

            FieldOf("Join/Address").text = EmptyAddress;
            yield return Press(test, "Join/Connect");
            yield return test.WaitUntil(() => menu.Page == MenuPage.Connecting, 1f, "to look for the match");
            yield return Press(test, "Connecting/Cancel");
            yield return test.WaitUntil(() => menu.Page == MenuPage.Main, 2f, "to cancel");

            test.ExpectError("Failed to connect to server");
            yield return Press(test, "Main/Join");
            yield return Press(test, "Join/Connect");
            yield return test.WaitUntil(() => session.End == SessionEnd.CouldNotConnect, 15f, "to give up");
            yield return test.WaitUntil(() => menu.Page == MenuPage.Join, 1f, "to be able to correct the address");
            test.Check(menu.Message == GameText.Of(SessionEnd.CouldNotConnect), "to know that nobody answers");
            yield return test.Shot("join");
            yield return Press(test, "Join/Back");
        }

        static IEnumerator Pause(PlaytestRunner test, Menu menu)
        {
            Transform me = Photographer.Local.transform;
            yield return test.Wait(0.5f);
            yield return test.Bot.Tap(BotButton.Pause);
            yield return test.WaitUntil(() => menu.Page == MenuPage.Pause, 0.5f, "the menu over the match");
            Vector3 place = me.position;
            test.Bot.Move(Vector2.right);
            yield return test.Wait(0.5f);
            test.Bot.ReleaseEverything();
            test.Check(Vector3.Distance(place, me.position) < 0.05f, "to stay in place while the menu is open");
            yield return test.Shot("pause");

            // The same button closes it.
            yield return test.Bot.Tap(BotButton.Pause);
            yield return test.WaitUntil(() => menu.Page == MenuPage.None, 0.5f, "the menu to close");
            yield return test.Bot.Tap(BotButton.Pause);
            yield return test.WaitUntil(() => menu.Page == MenuPage.Pause, 0.5f, "the menu again");
            yield return Press(test, "Pause/Resume");
            test.Check(menu.Page == MenuPage.None, "to go on with the match");
            float ground = me.position.y;
            for (float until = Time.time + 0.4f; Time.time < until;)
            {
                test.Check(me.position.y < ground + 0.1f, "the button that closes the menu not to jump too");
                yield return null;
            }

            place = me.position;
            test.Bot.Move(Vector2.up);
            yield return test.Wait(0.6f);
            test.Bot.ReleaseEverything();
            test.Check(Vector3.Distance(place, me.position) > 0.5f, "to walk again");
        }

        static IEnumerator Leave(PlaytestRunner test, Menu menu, Session session)
        {
            yield return test.Bot.Tap(BotButton.Pause);
            yield return test.WaitUntil(() => menu.Page == MenuPage.Pause, 0.5f, "the menu to leave");
            yield return Press(test, "Pause/Leave");
            yield return test.WaitUntil(() => session.State == SessionStatus.Offline && menu.Page == MenuPage.Main, 5f, "to be out");
            test.Check(menu.Message == "" && Photographer.All.Count == 0, "nothing left of the match");
        }

        static GameObject Find(string path) => Menu.Current.transform.Find(path).gameObject;

        static string LabelOf(string path) => Find(path).GetComponentInChildren<Text>().text;

        static InputField FieldOf(string path) => Find(path).GetComponent<InputField>();

        /// <summary>The way a person does it: with the stick and A, or with the mouse.</summary>
        internal static IEnumerator Press(PlaytestRunner test, string path)
        {
            yield return Choose(test, path);
            if (test.Bot.Device == BotDevice.Gamepad)
            {
                yield return test.Bot.Tap(BotButton.Jump);
            }
            else
            {
                yield return test.Bot.Click(MiddleOf(path));
            }

            yield return null;
        }

        static IEnumerator Raise(PlaytestRunner test, string path) => Slide(test, path, Vector2.right);

        static IEnumerator Lower(PlaytestRunner test, string path) => Slide(test, path, Vector2.left);

        static IEnumerator Slide(PlaytestRunner test, string path, Vector2 way)
        {
            yield return Choose(test, path);
            if (test.Bot.Device == BotDevice.Gamepad)
            {
                yield return Push(test, way);
                yield return Push(test, way);
            }
            else
            {
                yield return test.Bot.Click(MiddleOf(path + "/Track") + Screen.height * 0.1f * way);
            }
        }

        /// <summary>The next value of a setting: to the right, or with a click on its arrow.</summary>
        internal static IEnumerator ChooseNext(PlaytestRunner test, string path)
        {
            yield return Choose(test, path);
            if (test.Bot.Device == BotDevice.Gamepad)
            {
                yield return Push(test, Vector2.right);
            }
            else
            {
                yield return test.Bot.Click(MiddleOf(path + "/Right"));
                yield return null;
            }
        }

        static IEnumerator Choose(PlaytestRunner test, string path)
        {
            GameObject wanted = Find(path);
            test.Check(wanted.activeInHierarchy, path + " to be on screen");
            if (test.Bot.Device != BotDevice.Gamepad)
            {
                yield break;
            }

            for (int i = 0; i < 40 && EventSystem.current.currentSelectedGameObject != wanted; i++)
            {
                GameObject now = EventSystem.current.currentSelectedGameObject;
                test.Check(now != null, "something to be chosen on the way to " + path);
                Vector3 way = wanted.transform.position - now.transform.position;
                // In a table, first to the row and then along it.
                yield return Push(test, Mathf.Abs(way.y) > 2f ? new Vector2(0f, Mathf.Sign(way.y)) : new Vector2(Mathf.Sign(way.x), 0f));
            }

            test.Check(EventSystem.current.currentSelectedGameObject == wanted, "to get to " + path + " with the stick");
        }

        static IEnumerator Push(PlaytestRunner test, Vector2 direction)
        {
            test.Bot.Move(direction);
            yield return null;
            yield return null;
            test.Bot.Move(Vector2.zero);
            yield return null;
            yield return null;
        }

        static Vector2 MiddleOf(string path)
        {
            var corners = new Vector3[4];
            ((RectTransform)Find(path).transform).GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2f;
        }
    }
}
