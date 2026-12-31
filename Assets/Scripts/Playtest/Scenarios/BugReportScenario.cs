using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DontMess.Playtest
{
    /// <summary>Reports a bug in a match with F8, cancels another one over the menu, and goes on playing. Needs a keyboard.</summary>
    public sealed class BugReportScenario : Scenario
    {
        const string Words = "He walks through this tree.\nSecond line: ñ";

        public override bool UsesMenu => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            test.Check(test.Bot.Device == BotDevice.KeyboardAndMouse, "to run with -Device keyboard");
            Menu menu = Menu.Current;
            var reporter = Object.FindAnyObjectByType<BugReporter>();
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && menu.Page == MenuPage.None, 5f, "Bigfoot");
            yield return test.Wait(2f);

            yield return Open(test, reporter);
            yield return test.Wait(0.5f);
            InputField field = reporter.GetComponentInChildren<InputField>();
            test.Check(field.isFocused, "to be able to write without clicking");
            Vector3 place = Photographer.Local.transform.position;
            test.Bot.Move(Vector2.up);
            yield return test.Wait(0.5f);
            test.Bot.ReleaseEverything();
            test.Check(Vector3.Distance(place, Photographer.Local.transform.position) < 0.05f, "not to walk while writing");
            field.text = Words;
            yield return null;
            yield return test.Shot("window");

            yield return test.Bot.Tap(Key.LeftCtrl, Key.Enter);
            yield return test.WaitUntil(() => !reporter.IsOpen, 1f, "Control and Enter to save");
            string report = File.ReadAllText(Path.Combine(reporter.LastSaved, "report.md"));
            test.Check(report.Contains(Words), "the words in the report");
            test.Check(report.Contains("- YOU: (") && report.Contains("- BigFoot: ("), "both positions in the report, not " + report);
            var picture = new Texture2D(2, 2);
            test.Check(picture.LoadImage(File.ReadAllBytes(Path.Combine(reporter.LastSaved, "picture.png"))), "a picture");
            test.Check(picture.width == Mathf.Min(Screen.width, 1920), "the whole screen, not " + picture.width);
            Object.Destroy(picture);

            yield return test.Wait(0.5f);
            yield return Walk(test, true);

            // Over the menu, where Escape must close only the report.
            yield return test.Bot.Tap(BotButton.Pause);
            yield return test.WaitUntil(() => menu.Page == MenuPage.Pause, 1f, "the menu");
            yield return Open(test, reporter);
            yield return test.Bot.Tap(Key.Escape);
            yield return test.WaitUntil(() => !reporter.IsOpen, 1f, "Escape to cancel");
            yield return test.Wait(0.3f);
            test.Check(menu.Page == MenuPage.Pause, "the menu still there, not " + menu.Page);
            yield return Walk(test, false);

            yield return Open(test, reporter);
            yield return test.Wait(0.2f);
            yield return test.Bot.Click(reporter.transform.Find("Window/Cancel").position);
            yield return test.WaitUntil(() => !reporter.IsOpen, 1f, "the button to cancel");
            test.Check(Directory.GetDirectories(BugReport.Folder).Length == 1, "only the first report on the disk");
            yield return test.Bot.Tap(BotButton.Pause);
            yield return test.WaitUntil(() => menu.Page == MenuPage.None, 1f, "the menu to close");
            yield return Walk(test, true);
        }

        static IEnumerator Open(PlaytestRunner test, BugReporter reporter)
        {
            yield return test.Bot.Tap(Key.F8);
            yield return test.WaitUntil(() => reporter.IsOpen && reporter.transform.Find("Window").gameObject.activeSelf, 2f, "the window of F8");
        }

        static IEnumerator Walk(PlaytestRunner test, bool expected)
        {
            Vector3 place = Photographer.Local.transform.position;
            test.Bot.Move(Vector2.up);
            yield return test.Wait(0.6f);
            test.Bot.ReleaseEverything();
            test.Check(Vector3.Distance(place, Photographer.Local.transform.position) > 0.5f == expected, expected ? "to walk again" : "not to walk behind the menu");
        }
    }
}
