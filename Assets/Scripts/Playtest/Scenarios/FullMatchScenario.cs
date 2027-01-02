using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// A whole match from the van to the newspaper. "full-match": the bots win, if he doesn't break every camera before. With three or
    /// more players the last one goes away and comes back in the middle of it, and the second one's computer freezes until the host
    /// loses them. "full-match-loss": the day is so short that nobody can win. In the scenario "core-loop" nobody has distractions
    /// and there is no dog.
    /// </summary>
    public sealed class FullMatchScenario : Scenario
    {
        const float LongestMatch = 780f;
        // A day of 12 minutes lasts 80 seconds if they have to lose. In 2 minutes they sometimes won.
        const float ShortDay = 9f;
        // In hours. The news that the time is up can be a moment faster than the clock of the others.
        const float ClocksDiffer = 0.05f;
        // Two bots can win this one, but not always before the clock says 3 a.m.
        const int HardestLevel = 5;
        const float LeavesAt = 15f;
        const float AwayFor = 30f;
        const float FreezesAt = 60f;
        // The host gives up on someone after ten seconds of silence.
        const int FrozenFor = 16;

        readonly bool win;

        public FullMatchScenario(bool win) => this.win = win;

        public override float TimeLimit => (win ? LongestMatch : 150f) + 90f;

        public override bool BigFootIsFree => true;

        public override bool DogIsFree => true;

        public override bool ClockRuns => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && MatchFlow.Current != null, 10f, "the match");
            yield return test.WaitUntilSmooth();
            if (test.Player == 0)
            {
                MatchClock.Current.Set(MatchClock.Current.Hour, MatchClock.Current.HoursPerSecond * (win ? 1f : ShortDay));
            }

            bool someoneMisses = win && test.Players > 2;
            bool isLate = someoneMisses && test.Player == test.Players - 1;
            bool isDropped = someoneMisses && test.Player == 1;
            var hunter = new Hunter(test) { UsesDistractions = true };
            string before = "";
            while (!MatchFlow.Current.IsOver)
            {
                test.Check(MatchClock.Current != null && ProofMeter.Current != null, "the match to go on, but the host is gone");
                test.Check(hunter.Seconds < LongestMatch, $"the end of the match, but it is {MatchFlow.Current.Stage} at {MatchClock.Current.Hour:0.0}, "
                    + $"the meter has {ProofMeter.Current.Points} and this player did: {before}{hunter.Story}");
                if (isDropped && hunter.Seconds > FreezesAt)
                {
                    yield return Freeze(test);
                    yield break;
                }

                if (isLate && hunter.Seconds > LeavesAt)
                {
                    isLate = false;
                    yield return GoAndComeBack(test);
                    before = hunter.Story + "; left and came back; ";
                    // Their body is another one now.
                    hunter = new Hunter(test) { UsesDistractions = true };
                }

                if (!win && test.Player == 0 && MatchClock.Current.Hour > DayTime.End - 1f && !Hunter.SomeoneWasHit)
                {
                    // A lucky day. The front page needs a fall.
                    Photographer.Local.Stun.Hit(Vector3.left);
                }

                yield return hunter.Next();
                test.Check(MatchFlow.Current != null, "the match to go on, but the host is gone");
            }

            test.Bot.ReleaseEverything();
            MatchFlow flow = MatchFlow.Current;
            ProofMeter meter = ProofMeter.Current;
            Debug.Log($"Playtest: {flow.Stage} {flow.Why} at {MatchClock.Current.Hour:0.0} with {meter.Count} photos and {meter.Points} points. {before}{hunter.Story}");
            if (win && flow.Why != LossReason.NoCameras && !(flow.Why == LossReason.OutOfTime && MatchLevel.Current.Number == HardestLevel))
            {
                test.Check(meter.Points >= meter.Target, "a full meter");
                test.Check(!someoneMisses || Photographer.All.Count == test.Players - 1, "everyone but the one who was lost, not " + Photographer.All.Count);
                yield return EndOfMatch.ReadNewspaper(test, MatchStage.Won, "win");
            }
            else
            {
                test.Check(flow.Why != LossReason.OutOfTime || MatchClock.Current.Hour > DayTime.End - ClocksDiffer, "to lose because of the time only at 3 a.m.");
                yield return EndOfMatch.ReadNewspaper(test, MatchStage.Lost, "loss");
            }

            yield return EndOfMatch.GoBackToMenu(test);
        }

        static IEnumerator GoAndComeBack(PlaytestRunner test)
        {
            var session = Object.FindAnyObjectByType<Session>();
            test.Bot.ReleaseEverything();
            session.Leave();
            yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 5f, "to be out");
            yield return test.Wait(AwayFor);
            LaunchOptions options = LaunchOptions.Current;
            test.Check(session.Join(options.Get("join", Session.LocalAddress), (ushort)options.GetInt("port", Session.DefaultPort)), "to join again");
            yield return test.WaitUntil(() => session.State == SessionStatus.Playing && Photographer.Local != null
                && MatchFlow.Current != null && BigFoot.Current != null, 15f, "to be back in the match");
            // Of the banked ones only the best is still in use: it may end up on the front page.
            ulong best = ProofMeter.Current.Best.Id;
            yield return test.WaitUntil(() => best == 0 || PhotoAlbum.Images.ContainsKey(best), 20f, "the image of the best photo that they banked meanwhile");
        }

        static IEnumerator Freeze(PlaytestRunner test)
        {
            var session = Object.FindAnyObjectByType<Session>();
            test.Bot.ReleaseEverything();
            // Where they stand has to reach everyone, also if a packet gets lost. Nobody could send it again later.
            yield return test.Wait(1.5f);
            Object.FindAnyObjectByType<SyncRecorder>().Finish();
            // Not even a goodbye: the whole game stops, as when a computer goes to sleep.
            System.Threading.Thread.Sleep(FrozenFor * 1000);
            yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 15f, "to notice that the match went on without them");
            test.Check(session.End != SessionEnd.None && session.End != SessionEnd.Left, "to know that the connection was lost, not " + session.End);
            test.Check(Photographer.All.Count == 0, "no photographers to remain");
        }
    }
}
