using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot celebrates near the van. Everyone takes a photo and banks it, then fills their hands and banks again, until
    /// the meter is full and the finale begins.
    /// </summary>
    public sealed class PhotoAndBankScenario : Scenario
    {
        const int MaxRounds = 5;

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
            yield return TakePhotos(test, bigFoot, 1, false);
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

            for (int round = 0; !meter.IsFull; round++)
            {
                test.Check(round < MaxRounds, "to fill it in " + MaxRounds + " rounds, but the meter has " + meter.Points);
                yield return test.GoTo(new Vector2(start.x, start.z));
                yield return TakePhotos(test, bigFoot, PhotoHand.MaxPhotos, true);
                // Together, so nobody misses the end while they take photos.
                int before = meter.Count;
                yield return test.WaitUntil(() => meter.Count > before || Hands().All(one => one.Count == PhotoHand.MaxPhotos), 20f, "full hands");
                yield return test.GoTo(atVan);
                yield return test.WaitUntil(() => hand.CanBank || meter.IsFull, 1f, "the offer to bank");
                if (hand.CanBank)
                {
                    yield return test.Bot.Tap(BotButton.Interact);
                }

                yield return test.WaitUntil(() => meter.IsFull || Hands().All(one => one.Count == 0), 10f, "every photo in the van");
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

        /// <param name="seen">If a photo of the same thing is already in the van.</param>
        static IEnumerator TakePhotos(PlaytestRunner test, BigFoot bigFoot, int count, bool seen)
        {
            var camera = Photographer.Local.GetComponent<CameraInHand>();
            test.Bot.Press(BotButton.Crouch);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye, 1f, "the camera at the eye");
            for (int i = 0; i < count; i++)
            {
                yield return test.WaitUntil(() => !camera.IsLensBusy, 2f, "the lens to open");
                yield return test.LookAt(bigFoot.transform.position + 1.5f * Vector3.up);
                PhotoScore before = camera.LastScore;
                yield return test.Bot.Tap(BotButton.Primary);
                yield return test.WaitUntil(() => camera.LastScore != before, 0.5f, "a photo");
                PhotoScore score = camera.LastScore;
                test.Check(score.Points > 0 && score.Activity == BigFootActivity.Celebrating, "a photo of him celebrating, not " + score.Activity);
                test.Check(score.Lines.Any(one => one.Reason == ScoreReason.SeenIt) == seen, seen ? "SEEN IT on the photo" : "a new photo");
            }

            test.Bot.ReleaseEverything();
            yield return null;
        }

        static PhotoHand[] Hands() => Photographer.All.Select(one => one.GetComponent<PhotoHand>()).ToArray();
    }
}
