using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The whole match, with a Bigfoot who lives his own life: everyone finds him, photographs him, gets hit, picks up the
    /// photos, banks them until the meter is full and escapes in the van. Nothing is arranged, so every run is different.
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
            yield return test.WaitUntil(() => meter.Target == ProofMeter.TargetFor(test.Players, MatchLevel.Current.Settings.proof), 2f, "a target for everyone");
            yield return test.WaitUntilSmooth();

            MatchFlow flow = MatchFlow.Current;
            var hunter = new Hunter(test);
            while (!flow.IsOver)
            {
                if (hunter.Seconds > LongestMatch)
                {
                    test.Check(false, $"to win in {LongestMatch} s, but it is {flow.Stage}, the meter has {meter.Points} and this player did: {hunter.Story}");
                }

                yield return hunter.Next();
            }

            test.Bot.ReleaseEverything();
            Debug.Log($"Playtest: {flow.Stage} {flow.Why} in {hunter.Seconds:0} s with {meter.Count} photos and {meter.Points} points. {hunter.Story}");
            test.Check(meter.Points >= meter.Target, "a full meter");
            test.Check(Hunter.SomeoneWasHit, "someone to be hit on the way");
            test.Check(Hunter.BankedFromTheGround, "a photo from the ground in the van");

            // The end.
            yield return EndOfMatch.ReadNewspaper(test, MatchStage.Won, "win");
            yield return EndOfMatch.GoBackToMenu(test);
        }
    }
}
