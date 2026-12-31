using System.Collections;
using System.IO;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Alone: what happens without Unity's servers, or when the player doesn't wait for them. With more players and
    /// "Tools/playtest.ps1 -Online": they meet with a code through the internet and walk a little.
    /// </summary>
    public sealed class OnlineScenario : Scenario
    {
        public override float TimeLimit => 90f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            var session = Object.FindAnyObjectByType<Session>();
            if (test.Players == 1)
            {
                yield return GiveUp(test, session);
                yield break;
            }

            string file = LaunchOptions.Current.Get("codeFile");
            test.Check(file.Length > 0, "to run with -Online");
            test.Check(OnlineMatch.IsAvailable, "the project to be linked to Unity Cloud");
            if (test.Player == 0)
            {
                test.Check(session.HostOnline(), "to open a match");
                yield return test.WaitUntil(() => session.State == SessionStatus.Playing && OnlineMatch.IsCode(session.Code), 30f, "a code");
                // In one step, so nobody reads half of it.
                File.WriteAllText(file + ".part", session.Code);
                File.Move(file + ".part", file);
            }
            else
            {
                yield return test.WaitUntil(() => File.Exists(file), 40f, "the code of the host");
                test.Check(session.JoinByCode(File.ReadAllText(file)), "to use the code");
                yield return test.WaitUntil(() => session.State == SessionStatus.Playing, 30f, "to be in the match");
            }

            yield return test.WaitForEveryone();
            test.Bot.Move(Vector2.up);
            yield return test.Wait(2f);
            test.Bot.ReleaseEverything();
            yield return test.Wait(2f);
            yield return test.SharedShot("online");
        }

        static IEnumerator GiveUp(PlaytestRunner test, Session session)
        {
            test.Check(session.HostOnline() && session.State == SessionStatus.Connecting, "to start opening a match");
            session.Leave();
            test.Check(session.State == SessionStatus.Offline && session.End == SessionEnd.Left, "to be able to cancel");
            yield return test.Wait(3f);
            test.Check(session.State == SessionStatus.Offline && session.Code == "", "the cancelled match not to open later");

            if (OnlineMatch.IsAvailable)
            {
                yield break;
            }

            test.Check(session.HostOnline(), "to try to open a match");
            yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 15f, "to give up");
            test.Check(session.End == SessionEnd.NoInternet, "to know that there are no servers, not " + session.End);
            yield return test.WaitForEveryone();
            test.Check(Photographer.Local != null, "to be able to play without them");
        }
    }
}
