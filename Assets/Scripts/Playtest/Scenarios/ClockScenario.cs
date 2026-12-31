using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>The clock starts at 6 a.m. and goes at its speed. Then a whole day goes by in seconds, while everyone walks.</summary>
    public sealed class ClockScenario : Scenario
    {
        const float WholeDay = 24f;

        static readonly string[] Expected = { "it is Afternoon", "it is Night", "it is 3 a.m." };

        public override float TimeLimit => 110f;

        public override bool ClockRuns => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => MatchClock.Current != null, 10f, "the clock");
            MatchClock clock = MatchClock.Current;
            test.Check(clock.Hour < 7f && clock.Phase == DayPhase.Morning, "to start at 6 a.m., not at " + clock.Hour);
            yield return test.WaitUntilSmooth();

            float hour = clock.Hour;
            double time = NetworkManager.Singleton.ServerTime.Time;
            yield return test.Wait(5f);
            float expected = hour + (float)(NetworkManager.Singleton.ServerTime.Time - time) * 21f / 720f;
            test.Check(Mathf.Abs(clock.Hour - expected) < 0.01f, $"{expected:0.000}, so the day lasts 12 minutes, not {clock.Hour:0.000}");
            test.Check(Mathf.Abs(DayLight.Current.Hour - clock.Hour) < 0.01f, "the light to follow the clock");
            var paper = clock.GetComponentInChildren<ClockPaper>();
            test.Check(paper != null && paper.Words == DayTime.Label(clock.Hour), "the clock on the screen to say " + DayTime.Label(clock.Hour));

            // Everyone hears of each part of the day once.
            var heard = new List<string>();
            void Hear(string what)
            {
                if (what.StartsWith("it is "))
                {
                    heard.Add(what);
                }
            }

            SyncEvents.Raised += Hear;
            if (test.Player == 0)
            {
                // Time for the others to get here too.
                yield return test.Wait(1.5f);
                clock.Set(DayTime.Start, (DayTime.End - DayTime.Start) / WholeDay);
            }

            yield return test.WaitUntil(() => clock.HoursPerSecond > 0.5f, 10f, "the fast day");
            Vector3 start = Photographer.Local.transform.position;
            for (int walk = 0; !heard.Contains(Expected[^1]); walk++)
            {
                test.Check(walk < 40, "the day to end");
                yield return test.GoTo(new Vector2(start.x, start.z + (walk % 2 == 0 ? 6f : 0f)));
            }

            SyncEvents.Raised -= Hear;
            test.Check(heard.SequenceEqual(Expected), "noon, nightfall and 3 a.m. once, not " + string.Join(", ", heard));

            if (test.Player == 0)
            {
                // The others may still be on their way.
                yield return test.Wait(4f);
                test.Check(clock.Hour == DayTime.End, "the clock to stop at 3 a.m., not at " + clock.Hour);
                test.Check(paper.Words == "3:00 AM", "the screen to say 3:00 AM, not " + paper.Words);
                yield return test.Shot("last-hour");
                clock.Set(18.7f, 0f);
            }

            yield return test.WaitUntil(() => clock.HoursPerSecond == 0f, 10f, "the sunset");
            yield return test.LookAt(Photographer.Local.transform.position + new Vector3(-20f, 6f, 22f));
            yield return test.Wait(0.5f);
            yield return test.SharedShot("sunset");
            yield return test.Wait(1f);
        }
    }
}
