using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>The van brings everyone. Meanwhile nobody can walk or be seen, and then the match begins as always.</summary>
    public sealed class ArrivalScenario : Scenario
    {
        public override bool ShowsArrival => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            // Before the match, when the van is in its place.
            Transform van = Van.Current.transform;
            Vector3 parked = van.position;
            Quaternion turn = van.rotation;
            if (test.Players == 1)
            {
                yield return test.WaitForEveryone();
            }

            yield return test.WaitUntil(() => MatchFlow.Current != null && Photographer.Local != null, 20f, "the match");
            MatchFlow flow = MatchFlow.Current;
            if (test.Players == 1 || flow.IsServer)
            {
                test.Check(flow.UntilArrival > MatchFlow.ArrivalTime - 1.5f, "to see the van arrive, but there are only " + flow.UntilArrival + " s left");
            }

            Photographer me = Photographer.Local;
            Vector3 start = me.transform.position;
            float furthest = 0f;
            var wheels = van.GetComponent<VanWheels>();
            float driven = 0f;
            float rolled = 0f;
            bool isShot = false;
            Vector3 before = van.position;
            float backwards = 0f;
            test.Bot.Move(Vector2.up);
            while (flow.UntilArrival > 0f)
            {
                yield return null;
                furthest = Mathf.Max(furthest, Vector3.Distance(van.position, parked));
                if (Vector3.Distance(van.position, before) < 10f) // Not the jump to the beginning of its trip.
                {
                    float step = Vector3.Dot(van.position - before, van.forward);
                    backwards = Mathf.Max(backwards, -step);
                    driven += step;
                }
                else
                {
                    (driven, rolled) = (0f, wheels.Rolled);
                }

                before = van.position;
                if (!isShot && flow.UntilArrival is > 0f and < 1.8f)
                {
                    isShot = true;
                    test.Check(Photographer.All.All(one => one.GetComponentsInChildren<Renderer>().All(part => part.forceRenderingOff)), "nobody outside yet");
                    yield return test.Shot("arriving");
                }
            }

            test.Check(!flow.IsServer || furthest > 20f, "the van to come from far away, not from " + furthest + " m");
            test.Check(backwards < 0.05f, "the van to drive forwards, not " + backwards + " m backwards in a frame");
            // 0.39 m from the axle to the road.
            float onWheels = (wheels.Rolled - rolled) * Mathf.Deg2Rad * 0.39f;
            test.Check(driven > 5f && Mathf.Abs(onWheels - driven) < 0.15f * driven, "the wheels to roll " + driven + " m, not " + onWheels);
            test.Check(Flat(me.transform.position - start) < 0.3f, "nobody to walk while they arrive");
            yield return null;
            yield return null;
            test.Check(Vector3.Distance(van.position, parked) < 0.05f && Quaternion.Angle(van.rotation, turn) < 2f, "the van in its place");
            test.Check(Photographer.All.All(one => one.GetComponentsInChildren<Renderer>().All(part => !part.forceRenderingOff)), "everyone out of the van");
            yield return test.Wait(1f);
            test.Bot.ReleaseEverything();
            test.Check(Flat(me.transform.position - start) > 0.8f, "to walk now, but only " + Flat(me.transform.position - start) + " m");
            yield return test.WaitForEveryone();
            yield return test.SharedShot("arrived");
            yield return test.CloseUp("van", van.TransformPoint(new Vector3(3.9f, 1.8f, 4.9f)), van.TransformPoint(new Vector3(0f, 1.1f, 0.2f)));
        }

        static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;
    }
}
