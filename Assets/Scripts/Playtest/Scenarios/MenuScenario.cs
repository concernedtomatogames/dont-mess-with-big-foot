using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DontMess.Playtest
{
    /// <summary>
    /// Alone: goes through every page, changes the settings, writes wrong addresses, hosts, pauses and leaves.
    /// With two: the one who joined leaves from the menu and joins again from it.
    /// </summary>
    public sealed class MenuScenario : Scenario
    {
        // Nothing listens there.
        const string EmptyAddress = "127.0.0.1:9";

        public override bool UsesMenu => true;

        public override float TimeLimit => 90f;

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
            float sensitivity = Preferences.Sensitivity;
            float loudness = AudioListener.volume;
            yield return Raise(test, "Settings/Sensitivity");
            test.Check(Preferences.Sensitivity > sensitivity, "to turn faster than " + sensitivity);
            yield return Raise(test, "Settings/Volume");
            test.Check(AudioListener.volume > loudness, "to hear more than " + loudness);
            yield return test.Shot("settings");
            yield return Press(test, "Settings/Back");
            test.Check(menu.Page == MenuPage.Main, "to go back, not to " + menu.Page);
        }

        static IEnumerator JoinNobody(PlaytestRunner test, Menu menu, Session session)
        {
            yield return Press(test, "Main/Join");
            FieldOf("Join/Address").text = "Bigfoot's house";
            yield return Press(test, "Join/Connect");
            test.Check(menu.Page == MenuPage.Join && menu.Message == GameText.BadAddress, "a complaint about the address");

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

        static InputField FieldOf(string path) => Find(path).GetComponent<InputField>();

        /// <summary>The way a person does it: with the stick and A, or with the mouse.</summary>
        static IEnumerator Press(PlaytestRunner test, string path)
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

        static IEnumerator Raise(PlaytestRunner test, string path)
        {
            yield return Choose(test, path);
            if (test.Bot.Device == BotDevice.Gamepad)
            {
                yield return Push(test, Vector2.right);
                yield return Push(test, Vector2.right);
            }
            else
            {
                yield return test.Bot.Click(MiddleOf(path + "/Track") + new Vector2(Screen.height * 0.1f, 0f));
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

            for (int i = 0; i < 8 && EventSystem.current.currentSelectedGameObject != wanted; i++)
            {
                GameObject now = EventSystem.current.currentSelectedGameObject;
                test.Check(now != null, "something to be chosen on the way to " + path);
                yield return Push(test, wanted.transform.position.y > now.transform.position.y ? Vector2.up : Vector2.down);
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
