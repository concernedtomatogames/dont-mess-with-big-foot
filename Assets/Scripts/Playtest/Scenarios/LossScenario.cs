using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The two ways to lose. "loss": 3 a.m. comes and the meter isn't full. "no-cameras": with a limit of one repair, every
    /// camera breaks again after it. The front page shows the worst fall.
    /// </summary>
    public sealed class LossScenario : Scenario
    {
        readonly bool byTime;

        public LossScenario(bool byTime) => this.byTime = byTime;

        public override float TimeLimit => 190f;

        // The scenario sets the hour itself.
        public override bool ClockRuns => byTime;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => MatchFlow.Current != null, 10f, "the match");
            yield return test.WaitUntilSmooth();
            MatchFlow flow = MatchFlow.Current;
            if (!byTime)
            {
                // Without a limit nobody can lose like this.
                CameraDamage.RepairsPerMatch = 1;
            }

            float start = Photographer.Local.transform.position.x;
            yield return Fall(test, 1);
            if (byTime)
            {
                if (test.Player == 0)
                {
                    MatchClock.Current.Set(DayTime.End - 0.2f, 0.05f);
                }

                yield return test.WaitUntil(() => flow.Stage == MatchStage.Lost, 10f, "3 a.m.");
                test.Check(flow.Why == LossReason.OutOfTime, "to lose because of the time, not " + flow.Why);
            }
            else
            {
                yield return BreakCameras(test, start);
                yield return test.WaitUntil(() => flow.Stage == MatchStage.Lost, 10f, "to lose without cameras");
                test.Check(flow.Why == LossReason.NoCameras, "to lose because of the cameras, not " + flow.Why);
            }

            yield return EndOfMatch.ReadNewspaper(test, MatchStage.Lost, "front-page");
            yield return EndOfMatch.GoBackToMenu(test);
        }

        /// <param name="start">Where they arrived, in front of the van. The yogurts throw them away from it.</param>
        static IEnumerator BreakCameras(PlaytestRunner test, float start)
        {
            Photographer me = Photographer.Local;
            var damage = me.GetComponent<CameraDamage>();
            int limit = damage.Limit;
            for (int hits = 2; hits <= limit; hits++)
            {
                yield return Fall(test, hits);
            }

            test.Check(damage.IsBroken && MatchFlow.Current.Stage == MatchStage.Hunt, "a broken camera that can be repaired");
            yield return test.GoTo(new Vector2(start, -103.6f));
            yield return test.WaitUntil(() => Prompt.Current.Action == GameText.Repair, 2f, "the offer to repair, not " + Prompt.Current.Action);
            test.Bot.Press(BotButton.Interact);
            yield return test.WaitUntil(() => damage.Cracks == 0, VanStop.RepairTime + 2f, "a repaired camera");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => Photographer.All.All(one => one.GetComponent<CameraDamage>().Cracks == 0), 20f, "every camera repaired");
            for (int hits = 1; hits <= limit; hits++)
            {
                yield return Fall(test, limit + hits);
            }
        }

        /// <summary>The host hits everyone at once.</summary>
        /// <param name="hits">How many times everyone was hit after this one.</param>
        static IEnumerator Fall(PlaytestRunner test, int hits)
        {
            yield return test.WaitUntil(() => Photographer.All.All(one => !one.Stun.IsStunned), 10f, "everyone on their feet");
            yield return test.Wait(0.5f);
            if (test.Player == 0)
            {
                foreach (Photographer one in Photographer.All)
                {
                    one.Stun.Hit(hits % 2 == 0 ? Vector3.left : Vector3.right);
                }
            }

            yield return test.WaitUntil(() => Photographer.All.All(one => one.Stun.Hits == hits), 5f, "hit number " + hits);
            PhotographerStun mine = Photographer.Local.Stun;
            yield return test.WaitUntil(() => !mine.IsStunned && !mine.IsSeenFromOutside, 6f, "to stand up");
        }
    }
}
