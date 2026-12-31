using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The whole match, with a Bigfoot who lives his own life: everyone finds him, photographs him, gets hit, picks up the
    /// photos and banks them until the group wins. Nothing is arranged, so every run is different.
    /// </summary>
    public sealed class CoreLoopScenario : Scenario
    {
        const float LongestMatch = 540f;

        public override float TimeLimit => LongestMatch + 60f;

        public override bool BigFootIsFree => true;

        public override bool ClockRuns => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && ProofMeter.Current != null, 10f, "Bigfoot and the meter");
            ProofMeter meter = ProofMeter.Current;
            yield return test.WaitUntil(() => meter.Target == ProofMeter.TargetFor(test.Players), 2f, "a target for everyone");
            yield return test.WaitUntilSmooth();

            var hunter = new Hunter(test);
            while (!meter.IsWon)
            {
                if (hunter.Seconds > LongestMatch)
                {
                    test.Check(false, $"to win in {LongestMatch} s, but the meter has {meter.Points} and this player did: {hunter.Story}");
                }

                yield return hunter.Next();
            }

            test.Bot.ReleaseEverything();
            Debug.Log($"Playtest: won in {hunter.Seconds:0} s with {meter.Count} photos and {meter.Points} points. {hunter.Story}");
            test.Check(meter.Points >= meter.Target, "a full meter");
            test.Check(Hunter.SomeoneWasHit, "someone to be hit on the way");
            test.Check(Hunter.BankedFromTheGround, "a photo from the ground in the van");

            // The end. He may still be after them.
            yield return test.WaitUntil(() => WinScreen.Current.IsOpen, 4f, "the win screen");
            PhotoInfo best = meter.Best;
            yield return test.WaitUntil(() => PhotoAlbum.Images.ContainsKey(best.Id), 5f, "the image of the best photo");
            test.Check(PictureCheck.ShowsSomething(PhotoAlbum.Images[best.Id]), "something in the best photo");
            yield return test.WaitUntil(() => PhotoAlbum.PrintOf(null, best).IsDeveloped, 4f, "the best photo to develop");
            yield return test.WaitUntil(() => ProofBar.Current.IsSettled, 5f, "the bar to fill");
            yield return test.SharedShot("win");
            for (float limit = Time.time + 8f; WinScreen.Current.IsOpen && Time.time < limit;)
            {
                yield return test.Bot.Tap(BotButton.Interact);
                yield return test.Wait(0.2f);
            }

            test.Check(!WinScreen.Current.IsOpen, "the win screen to close");
            yield return test.Wait(1f);
        }
    }
}
