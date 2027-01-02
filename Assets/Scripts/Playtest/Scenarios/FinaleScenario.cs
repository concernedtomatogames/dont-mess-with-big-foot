using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The meter fills, somebody starts the van, everybody walks away from it and it stops, they come back and it leaves.
    /// The front page shows the best photo.
    /// </summary>
    public sealed class FinaleScenario : Scenario
    {
        // On the path, in front of where the players appear.
        static readonly Vector3 Stage = new(-4f, 0f, -91.5f);

        public override float TimeLimit => 170f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && MatchFlow.Current != null, 10f, "Bigfoot and the match");
            MatchFlow flow = MatchFlow.Current;
            ProofMeter meter = ProofMeter.Current;
            Photographer me = Photographer.Local;
            var hand = me.GetComponent<PhotoHand>();
            var camera = me.GetComponent<CameraInHand>();
            Vector3 start = me.transform.position;
            yield return test.WaitUntil(() => meter.Target == ProofMeter.TargetFor(test.Players, MatchLevel.Current.Settings.proof), 2f, "a target for everyone");
            test.Check(flow.Stage == MatchStage.Hunt && !flow.IsEngineRunning && flow.Leaving == 0f, "a match that has just begun");
            if (test.Player == 0)
            {
                BigFoot.Current.PutAt(Stage, 190f);
                BigFoot.Current.Perform(BigFootState.Celebrate);
            }

            yield return test.WaitUntil(() => BigFoot.Current.State == BigFootState.Celebrate
                && Vector3.Distance(BigFoot.Current.transform.position, Stage) < 2f, 5f, "him to celebrate near the van");
            yield return test.Wait(1.5f);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.LookAt(BigFoot.Current.transform.position + 1.5f * Vector3.up);
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => hand.Count == 1, 2f, "a photo");
            test.Bot.ReleaseEverything();

            // The van doesn't start before the meter is full.
            var atVan = new Vector2(start.x, -103.6f);
            yield return test.GoTo(atVan);
            yield return test.WaitUntil(() => hand.CanBank, 2f, "the offer to bank");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => meter.Count == test.Players, 10f, "every photo in the van");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.Wait(0.5f);
            test.Check(flow.Stage == MatchStage.Hunt && !flow.IsEngineRunning, "a van that doesn't start yet");
            yield return test.Wait(1f);
            if (test.Player == 0)
            {
                EndOfMatch.FillMeter();
            }

            yield return test.WaitUntil(() => flow.Stage == MatchStage.Finale, 5f, "the finale");
            yield return test.WaitUntil(() => Prompt.Current.Action == GameText.StartTheVan, 3f, "the offer to start the van, not " + Prompt.Current.Action);
            test.Check(!flow.IsEngineRunning, "a van that waits for somebody");
            yield return test.Wait(1f);
            if (test.Player == 0)
            {
                yield return test.Bot.Tap(BotButton.Interact);
            }

            yield return test.WaitUntil(() => flow.IsEngineRunning, 3f, "the van to start");
            yield return test.WaitUntil(() => flow.Leaving > 0.25f, 0.25f * MatchFlow.EngineTime + 3f, "a quarter of the time");
            yield return test.WaitUntil(() => ProofBar.Current.Title == GameText.ToTheVan, 25f, "the bar to show the van");
            yield return test.SharedShot("engine");

            // Nobody there: it stops, but remembers.
            yield return test.GoTo(new Vector2(start.x, -95f));
            yield return test.WaitUntil(() => !flow.IsEngineRunning, 10f, "the van to stop when nobody is there");
            float before = flow.Leaving;
            yield return test.Wait(2f);
            test.Check(before > 0.25f && before < 1f && Mathf.Abs(flow.Leaving - before) < 0.02f, "a van that waits at " + before + ", not " + flow.Leaving);
            yield return test.WaitUntil(() => Photographer.All.All(one => !MatchFlow.IsAboard(one)), 5f, "everyone away from the van");

            yield return test.GoTo(atVan);
            yield return test.WaitUntil(() => flow.IsEngineRunning, 5f, "the van to go on by itself");

            // A yogurt on the roof stops it, and it doesn't go on by itself.
            yield return test.Wait(0.5f);
            if (test.Player == 0)
            {
                BigFoot.Current.ThrowAt(Roof(), YogurtKind.Plain);
            }

            yield return test.WaitUntil(() => !flow.IsEngineRunning, 4f, "the yogurt to stop the van");
            before = flow.Leaving;
            yield return test.WaitUntil(() => Caption.Current.Text == GameText.VanStalled, 1f, "to be told that it stalled, not " + Caption.Current.Text);
            yield return test.WaitUntil(() => Prompt.Current.Action == GameText.StartTheVan, 2f, "the offer to start it again");
            yield return test.Wait(1f);
            test.Check(!flow.IsEngineRunning && flow.Leaving > 0.25f && Mathf.Abs(flow.Leaving - before) < 0.02f, "a van that waits for somebody at " + before);
            yield return test.SharedShot("stalled");
            if (test.Player == 0)
            {
                yield return test.Bot.Tap(BotButton.Interact);
            }

            yield return test.WaitUntil(() => flow.IsEngineRunning, 3f, "the van to start again");
            yield return test.WaitUntil(() => flow.Stage == MatchStage.Won, MatchFlow.EngineTime, "the van to leave");
            yield return test.WaitUntil(() => flow.IsPassenger(me.Slot), 1f, "to be in the van");
            yield return test.Wait(1.8f);
            yield return test.Shot("leaving");
            if (test.Player == 0)
            {
                // The progress of a run is always new.
                int unlocked = MatchLevel.Current.Number == 1 ? 2 : 1;
                test.Check(Progress.Group.Levels == unlocked, unlocked + " levels after the match, not " + Progress.Group.Levels);
            }

            yield return EndOfMatch.ReadNewspaper(test, MatchStage.Won, "front-page");
            yield return EndOfMatch.GoBackToMenu(test);
        }

        static Vector3 Roof()
        {
            Vector3 van = Van.Current.transform.position;
            return Physics.Raycast(van + 6f * Vector3.up, Vector3.down, out RaycastHit hit, 8f, 1 << Layers.World, QueryTriggerInteraction.Ignore) ? hit.point : van;
        }
    }
}
