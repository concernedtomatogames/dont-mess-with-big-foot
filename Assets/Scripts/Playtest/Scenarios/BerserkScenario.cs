using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The meter fills while Bigfoot is far from the van. He has a tantrum, hears the engine, runs there and throws a giant yogurt
    /// that sends everyone near it flying. Then they come back and leave, if he lets them.
    /// </summary>
    public sealed class BerserkScenario : Scenario
    {
        // On the way from the van to the lake.
        static readonly Vector3 HisPlace = new(3f, 0f, -46f);

        public override float TimeLimit => 180f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && MatchFlow.Current != null, 10f, "Bigfoot and the match");
            BigFoot him = BigFoot.Current;
            MatchFlow flow = MatchFlow.Current;
            Photographer me = Photographer.Local;
            var vanSide = new Vector2(me.transform.position.x, -103.6f);
            yield return test.GoTo(vanSide);
            yield return test.WaitUntil(() => Photographer.All.All(MatchFlow.IsAboard), 10f, "everyone at the van");
            if (test.Player == 0)
            {
                test.Check(!him.IsBerserk, "a calm Bigfoot");
                him.PutAt(HisPlace, 200f);
                him.MakePuppet(false);
                EndOfMatch.FillMeter();
            }

            yield return test.WaitUntil(() => him.State == BigFootState.Rage, 5f, "his tantrum");
            test.Check(him.IsBerserk, "him to be berserk");
            if (test.Player == 0)
            {
                yield return test.Bot.Tap(BotButton.Interact);
            }

            yield return test.WaitUntil(() => flow.IsEngineRunning, 5f, "the van to start");
            float start = Time.time;
            while (him.State != BigFootState.Throw || him.Since < 0.5f)
            {
                test.Check(!flow.IsOver && Time.time - start < 25f, "him to come and throw in time");
                test.TurnTo(him.transform.position + Vector3.up * 1.8f);
                yield return null;
            }

            test.Bot.ReleaseEverything();
            Debug.Log(System.FormattableString.Invariant($"Playtest: berserk, he throws after {Time.time - start:0.0} s of engine"));
            yield return test.Shot("giant-in-hand");
            yield return test.WaitUntil(() => Object.FindObjectsByType<Yogurt>().Length > 0, 3f, "a yogurt in the air");
            test.Check(Object.FindObjectsByType<Yogurt>().All(one => one.Kind == YogurtKind.Giant), "only giant yogurts");
            yield return test.WaitUntil(() => Photographer.All.Any(one => one.Stun.Hits > 0) || flow.IsOver, 25f, "somebody to be hit");
            yield return test.Wait(0.35f);
            yield return test.Shot("blast");

            // From here on it is a race. Whoever is on their feet goes back to the van.
            while (!flow.IsOver)
            {
                if (me.Stun.IsStunned)
                {
                    test.Bot.ReleaseEverything();
                    yield return null;
                }
                else if (flow.Stage == MatchStage.Finale && !flow.IsEngineRunning && Van.Current.IsInReach(me.transform.position))
                {
                    // He hit the van.
                    test.Bot.ReleaseEverything();
                    yield return test.Bot.Tap(BotButton.Interact);
                    yield return test.Wait(0.3f);
                }
                else if (!(flow.IsEngineRunning ? MatchFlow.IsAboard(me) : Van.Current.IsInReach(me.transform.position)))
                {
                    float turn = test.TurnTo(new Vector3(vanSide.x, Camera.main.transform.position.y, vanSide.y));
                    test.Bot.Press(BotButton.Sprint);
                    test.Bot.Move(Mathf.Abs(turn) > 60f ? Vector2.zero : Vector2.up);
                    yield return null;
                }
                else
                {
                    test.Bot.ReleaseEverything();
                    yield return null;
                }
            }

            Debug.Log(System.FormattableString.Invariant(
                $"Playtest: berserk, the van left after {Time.time - start:0.0} s and {string.Join(", ", Photographer.All.Select(one => one.Stun.Hits))} hits"));
            test.Check(flow.Stage == MatchStage.Won, "to win, not " + flow.Stage);
        }
    }
}
