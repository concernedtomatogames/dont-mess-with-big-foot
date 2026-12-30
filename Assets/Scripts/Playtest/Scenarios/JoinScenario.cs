using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Everyone joins and sees everyone. Then the last player leaves and the others notice. Then the host leaves and
    /// the match ends for whoever is still there. Needs 3 players to test all of it.
    /// </summary>
    public sealed class JoinScenario : Scenario
    {
        public override IEnumerator Run(PlaytestRunner test)
        {
            var session = Object.FindAnyObjectByType<Session>();
            int players = test.Players;
            bool lastPlayer = test.Player == players - 1;

            yield return test.WaitUntil(() => session.State == SessionStatus.Playing, 20f, "to be in the match");
            yield return test.WaitUntil(() => Photographer.All.Count == players, 20f, "to see " + players + " photographers");
            yield return test.WaitUntil(() => Photographer.All.All(one => one.Slot >= 0), 2f, "every photographer to have a place");
            test.Check(Photographer.Local != null && Photographer.Local.IsOwner, "to have a photographer of my own");
            test.Check(Photographer.All.Select(one => one.Slot).Distinct().Count() == players, "everyone to have a different place");
            test.Check(
                Photographer.All.All(one => Photographer.All.All(other =>
                    one == other || Vector3.Distance(one.transform.position, other.transform.position) > 1f)),
                "nobody to appear inside someone else");
            yield return test.Wait(1f);
            yield return test.Shot("everyone");

            if (players > 2)
            {
                if (lastPlayer)
                {
                    // Long enough for the sync test to have something to compare.
                    yield return test.Wait(2f);
                    session.Leave();
                    yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 5f, "to be out after leaving");
                    test.Check(session.End == SessionEnd.Left, "to know I left, not " + session.End);
                    test.Check(Photographer.All.Count == 0, "no photographers to remain after leaving");
                    yield break;
                }

                yield return test.WaitUntil(() => Photographer.All.Count == players - 1, 15f, "the player who left to disappear");
            }

            if (NetworkManager.Singleton.IsHost)
            {
                yield return test.Wait(2f);
                session.Leave();
                yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 5f, "to stop hosting");
                yield break;
            }

            yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 15f, "the match to end when the host leaves");
            test.Check(session.End == SessionEnd.HostLeft, "to know the host left, not " + session.End);
            test.Check(Photographer.All.Count == 0, "no photographers to remain after the match");
        }
    }
}
