using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The start of a match: everyone walks up the path from the van and finds the lake, with Bigfoot around it, long before his
    /// cabin.
    /// </summary>
    public sealed class FirstWalksScenario : Scenario
    {
        /// <summary>How long he must stay around the lake at least, from the start.</summary>
        const float Seconds = 45f;
        /// <summary>From its middle, which is 19 m from its furthest shore.</summary>
        const float Around = 42f;

        static readonly Vector2[] Path = { new(-5f, -91f), new(-15.5f, -76f), new(-13f, -60f), new(1f, -47.5f) };

        public override float TimeLimit => 110f;

        public override bool BigFootIsFree => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            BigFoot him = BigFoot.Current;
            if (him.IsServer)
            {
                // He may not run after the bots, or every run would be different.
                him.Life.MindsNobody = true;
            }

            float start = Time.time;
            Vector3 lake = Lake.Current.transform.position;
            Vector3 cabin = GameObject.Find("/World/Cabin").transform.position;
            Vector3 me = Photographer.Local.transform.position;
            test.Check(Flat(him.transform.position - lake) < 25f, "him at the lake at the start, not " + Flat(him.transform.position - lake) + " m away");
            test.Check(Flat(cabin - me) > 2f * Flat(lake - me), "the cabin much further from the van than the lake");

            // Side by side.
            Vector2 lane = new Vector2(0.6f, 0.4f) * (test.Player - (test.Players - 1) * 0.5f);
            foreach (Vector2 place in Path)
            {
                yield return test.GoTo(place + lane);
            }

            float arrived = Time.time - start;
            test.Check(Flat(him.transform.position - lake) < Around, "him around the lake when they come");
            yield return test.LookAt(lake + 2f * Vector3.up);
            yield return test.Shot("lake-first");
            float furthest = 0f;
            while (Time.time - start < Seconds)
            {
                furthest = Mathf.Max(furthest, Flat(him.transform.position - lake));
                test.Check(furthest < Around, "him to stay around the lake, but he is " + furthest + " m from its middle");
                yield return null;
            }

            yield return test.LookAt(him.transform.position + 1.5f * Vector3.up);
            yield return test.Shot("him-at-the-lake");
            Debug.Log("Playtest: at the lake after " + arrived + " s, and he was " + furthest + " m from its middle at most");
        }

        static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;
    }
}
