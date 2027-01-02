using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>The first match of a player: each handwritten note stays until they have done what it says.</summary>
    public sealed class FirstNotesScenario : Scenario
    {
        // On the path, in front of where the players appear.
        static readonly Vector3 Stage = new(-4f, 0f, -91.5f);

        public override bool ShowsNotes => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && ProofMeter.Current != null, 10f, "Bigfoot and the meter");
            BigFoot him = BigFoot.Current;
            Photographer me = Photographer.Local;
            var hand = me.GetComponent<PhotoHand>();
            var camera = me.GetComponent<CameraInHand>();
            PlayerControls controls = me.Movement.Controls;
            Vector3 start = me.transform.position;
            if (test.Player == 0)
            {
                him.PutAt(Stage, 190f);
            }

            yield return test.WaitUntil(() => Vector3.Distance(him.transform.position, Stage) < 2f, 5f, "him near the van");
            yield return test.LookAt(him.transform.position + 1.5f * Vector3.up);
            yield return Reads(test, GameText.PhotoNote(controls.NameOf(controls.RaiseCamera.Button), controls.NameOf(controls.Primary)));
            test.Check(Progress.Player.SawNotes, "to remember that they have seen them");
            yield return test.Shot("photo-note");

            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.WaitUntil(() => FirstNotes.Current.Text == "", 0.5f, "no note in front of the camera");
            yield return test.LookAt(him.transform.position + 1.5f * Vector3.up);
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => hand.Count == 1 && hand[0].ShowsBigFoot, 2f, "a photo of him");
            test.Bot.ReleaseEverything();
            yield return Reads(test, GameText.VanNote(controls.NameOf(controls.Interact)));
            // The new photo covers it for a while.
            yield return test.Wait(6f);
            yield return test.Shot("van-note");

            yield return test.GoTo(new Vector2(start.x, -103.6f));
            yield return test.WaitUntil(() => hand.CanBank, 2f, "the offer to bank");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return Reads(test, GameText.CrouchNote(controls.NameOf(controls.Crouch.Button)));
            test.Bot.Press(BotButton.Crouch);
            yield return test.WaitUntil(() => FirstNotes.Current.Text == "", 2f, "the last note to leave");
            test.Bot.ReleaseEverything();
            yield return test.Wait(1f);
            test.Check(FirstNotes.Current.Text == "", "no more notes");
        }

        static IEnumerator Reads(PlaytestRunner test, string words)
        {
            yield return test.WaitUntil(() => FirstNotes.Current.Text == words, 5f, "the note \"" + words + "\"");
            yield return test.Wait(0.4f);
        }
    }
}
