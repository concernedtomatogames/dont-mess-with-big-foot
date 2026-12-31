using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot goes after the second player. Everyone sees the fear on their face, and the first player stays calm because
    /// they are only watching.
    /// </summary>
    public sealed class ScaredScenario : Scenario
    {
        static readonly Vector3 Stage = new(-16f, 0f, -76f);

        public override IEnumerator Run(PlaytestRunner test)
        {
            test.Check(test.Players > 1, "two players or more");
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            yield return test.WaitUntilSmooth();
            BigFoot bigFoot = BigFoot.Current;
            Photographer me = Photographer.Local;
            Photographer victim = Photographer.All.First(one => one.Slot == 1);
            // Face to face on the path, and he comes from behind the one who watches.
            Place(me, Stage + new Vector3(me.Slot > 1 ? 1.5f * me.Slot : 0f, 0f, me.Slot == 0 ? -1.6f : 0f));
            if (test.Player == 0)
            {
                bigFoot.PutAt(Stage + new Vector3(3f, 0f, -7f), 0f);
            }

            // Each one goes there on their own, and not everyone is ready at the same time.
            yield return test.WaitUntil(() => Photographer.All.All(one => Flat(one.transform.position - Stage) < 9f), 20f, "everyone on the path");
            yield return test.Wait(1f);
            Photographer other = me == victim ? Photographer.All.First(one => one.Slot == 0) : victim;
            yield return test.LookAt(other.transform.position + 1.45f * Vector3.up);
            yield return test.WaitUntil(() => Fear(victim) == 0f, 5f, "a calm face at first");
            if (test.Player == 0)
            {
                // The others may still be turning to them.
                yield return test.Wait(3f);
                bigFoot.Perform(BigFootState.Chase, victim);
            }

            yield return test.WaitUntil(() => bigFoot.Target == victim && Fear(victim) == 1f, 10f, "a scared face");
            test.Check(Photographer.All.All(one => one == victim || Fear(one) == 0f), "everyone else to stay calm");
            yield return test.SharedShot("scared");
            yield return test.Wait(1f);
            if (test.Player == 0)
            {
                bigFoot.Perform(BigFootState.Wander);
            }

            yield return test.WaitUntil(() => Fear(victim) == 0f, 5f, "a calm face again");
            yield return test.Wait(1f);
        }

        static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;

        static float Fear(Photographer who) => who.GetComponent<PhotographerFace>().Fear;

        static void Place(Photographer who, Vector3 place)
        {
            Physics.Raycast(place + 60f * Vector3.up, Vector3.down, out RaycastHit hit, 100f, 1 << Layers.World);
            var controller = who.GetComponent<CharacterController>();
            controller.enabled = false;
            who.GetComponent<NetworkTransform>().Teleport(hit.point + 0.05f * Vector3.up, who.transform.rotation, Vector3.one);
            controller.enabled = true;
        }
    }
}
