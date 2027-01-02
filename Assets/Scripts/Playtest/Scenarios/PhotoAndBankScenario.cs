using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot celebrates near the van. Everyone takes a photo and banks it. The same photo again is worth nothing, and one with
    /// more zoom is, but less. They bank both, and when the meter is full the finale begins.
    /// </summary>
    public sealed class PhotoAndBankScenario : Scenario
    {
        // On the path, in front of where the players appear.
        static readonly Vector3 Stage = new(-4f, 0f, -91.5f);

        public override float TimeLimit => 110f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && ProofMeter.Current != null, 10f, "Bigfoot and the meter");
            BigFoot bigFoot = BigFoot.Current;
            ProofMeter meter = ProofMeter.Current;
            var hand = Photographer.Local.GetComponent<PhotoHand>();
            yield return test.WaitUntil(() => meter.Target == ProofMeter.TargetFor(test.Players, MatchLevel.Current.Settings.proof), 2f, "a target for everyone");
            test.Check(meter.Count == 0 && !meter.IsFull, "an empty meter");
            yield return test.WaitUntil(() => ProofBar.Current.Words == "0 / " + GameText.Number(meter.Target), 1f, "an empty bar");
            if (test.Player == 0)
            {
                bigFoot.PutAt(Stage, 190f);
                bigFoot.Perform(BigFootState.Celebrate);
            }

            yield return test.WaitUntil(() => bigFoot.State == BigFootState.Celebrate
                && Vector3.Distance(bigFoot.transform.position, Stage) < 2f, 5f, "him to celebrate near the van");
            yield return test.Wait(1.5f);

            // The first photo. Away from the van, the button does nothing.
            Vector3 start = Photographer.Local.transform.position;
            yield return TakePhoto(test, bigFoot, 0, null);
            yield return test.WaitUntil(() => Hands().All(one => one.Count == 1), 15f, "a photo in every hand");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.Wait(0.5f);
            test.Check(!hand.CanBank && meter.Count == 0 && Hands().All(one => one.Count == 1), "nothing banked away from the van");
            int points = Hands().Sum(one => one[0].Points);

            // In front of its side, one next to the other.
            var atVan = new Vector2(start.x, -103.6f);
            yield return test.GoTo(atVan);
            yield return test.LookAt(Van.Current.transform.position + 1.3f * Vector3.up);
            yield return test.WaitUntil(() => hand.CanBank && Prompt.Current.Action == GameText.Bank, 1f, "the offer to bank");
            yield return test.WaitUntil(() => !ScoreFeedback.Current.IsVisible, 5f, "the score to go away");
            yield return test.SharedShot("van");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => meter.Count == test.Players && Hands().All(one => one.Count == 0), 5f, "every photo in the van");
            test.Check(meter.Points == points, points + " points in the meter, not " + meter.Points);
            yield return test.Wait(0.35f);
            yield return test.Shot("banked");
            test.Check(!meter.IsFull && MatchFlow.Current.Stage == MatchStage.Hunt, "to need more photos");
            yield return test.WaitUntil(() => Prompt.Current.Action == "", 1f, "nothing left to bank");
            yield return test.WaitUntil(() => ProofBar.Current.IsSettled, 5f, "the bar to fill");
            string words = GameText.Number(points) + " / " + GameText.Number(meter.Target);
            test.Check(ProofBar.Current.Words == words, "the bar to say " + words + ", not " + ProofBar.Current.Words);

            yield return test.GoTo(new Vector2(start.x, start.z));
            yield return TakePhoto(test, bigFoot, 0, ScoreReason.SamePhoto);
            yield return test.WaitUntil(() => ScoreFeedback.Current.IsComplete, 4f, "the whole score");
            yield return test.Wait(0.4f);
            yield return test.Shot("same-photo");
            yield return TakePhoto(test, bigFoot, 2, ScoreReason.SeenIt);
            yield return test.WaitUntil(() => Hands().All(one => one.Count == 2), 20f, "two photos in every hand");
            points += Hands().Sum(one => one[0].Points + one[1].Points);
            test.Check(Hands().All(one => one[0].Points == 0 && one[1].Points > 0), "one that is worth nothing and a new one in every hand");
            yield return test.GoTo(atVan);
            yield return test.WaitUntil(() => hand.CanBank, 1f, "the offer to bank");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => meter.Count == 3 * test.Players, 10f, "every photo in the van");
            test.Check(meter.Points == points && !meter.IsFull, points + " points in the meter, not " + meter.Points);
            yield return test.Wait(1f);
            if (test.Player == 0)
            {
                EndOfMatch.FillMeter();
            }

            // The end of the hunt. The scenario "finale" goes on from here.
            yield return test.WaitUntil(() => MatchFlow.Current.Stage == MatchStage.Finale, 4f, "the finale");
            PhotoInfo best = meter.Best;
            test.Check(meter.Points >= meter.Target && best.ShowsBigFoot, "a full meter with a photo of him");
            yield return test.WaitUntil(() => PhotoAlbum.Images.ContainsKey(best.Id), 5f, "the image of the best photo");
            test.Check(PictureCheck.ShowsSomething(PhotoAlbum.Images[best.Id]), "something in the best photo");
            yield return test.WaitUntil(() => ProofBar.Current.IsSettled, 5f, "the bar to fill");
            yield return test.WaitUntil(() => ProofBar.Current.Title == GameText.ToTheVan, 5f, "the bar to show the van, not " + ProofBar.Current.Title);
            yield return test.SharedShot("full");
            yield return test.Wait(1f);
        }

        /// <param name="zoom">How many steps.</param>
        /// <param name="expected">The reason why it is worth less, or null if it is a new one.</param>
        static IEnumerator TakePhoto(PlaytestRunner test, BigFoot bigFoot, int zoom, ScoreReason? expected)
        {
            var camera = Photographer.Local.GetComponent<CameraInHand>();
            test.Bot.Press(BotButton.Crouch);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the lens to open");
            for (int i = 0; i < zoom; i++)
            {
                yield return test.Bot.Tap(BotButton.Next);
            }

            yield return test.LookAt(bigFoot.transform.position + 1.5f * Vector3.up);
            yield return test.Wait(0.3f);
            PhotoScore before = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != before, 0.5f, "a photo");
            PhotoScore score = camera.LastScore;
            string lines = string.Join(", ", score.Lines.Select(one => one.Reason));
            test.Check(score.Activity == BigFootActivity.Celebrating && score.Base > 0, "a photo of him celebrating, not " + score.Activity);
            test.Check(score.Has(ScoreReason.SamePhoto) == (expected == ScoreReason.SamePhoto)
                && score.Has(ScoreReason.SeenIt) == (expected == ScoreReason.SeenIt), (expected?.ToString() ?? "a new photo") + ", not " + lines);
            test.Check(score.Points > 0 != (expected == ScoreReason.SamePhoto), "the right points, not " + score.Points);
            test.Bot.ReleaseEverything();
            yield return null;
        }

        static PhotoHand[] Hands() => Photographer.All.Select(one => one.GetComponent<PhotoHand>()).ToArray();
    }
}
