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

        public override float TimeLimit => 190f;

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
            bool played = false;
            while (Time.time - start < Seconds)
            {
                played |= him.State is BigFootState.WashFeet or BigFootState.SkipStone;
                furthest = Mathf.Max(furthest, Flat(him.transform.position - lake));
                test.Check(furthest < Around, "him to stay around the lake, but he is " + furthest + " m from its middle");
                yield return null;
            }

            yield return test.LookAt(him.transform.position + 1.5f * Vector3.up);
            yield return test.Shot("him-at-the-lake");
            yield return test.WaitUntil(() => played |= him.State is BigFootState.WashFeet or BigFootState.SkipStone, 60f, "him to play at the water in one of his first walks");

            // Each thing once more, to look at it from near.
            var lakeside = him.GetComponent<BigFootAtTheLake>();
            foreach (BigFootState what in new[] { BigFootState.WashFeet, BigFootState.SkipStone })
            {
                if (him.IsServer && him.State != what)
                {
                    him.Life.PlayAtTheLake(what);
                }

                int touches = lakeside.Touches;
                yield return test.WaitUntil(() => him.State == what, 45f, "him to go and do it: " + what);
                float moment = what == BigFootState.WashFeet ? 1.1f : BigFootMoves.SkipRelease + 0.3f;
                yield return test.WaitUntil(() => Mathf.Repeat(him.Since, what == BigFootState.WashFeet ? BigFootMoves.WashFeet : BigFootMoves.SkipStone) is var now
                    && now > moment && now < moment + 0.15f, 8f, "the right moment");
                Transform he = him.transform;
                bool washes = what == BigFootState.WashFeet;
                // From the lake to see his feet, and over his shoulder to see the stone.
                Vector3 from = washes ? he.forward * 5.5f - he.right * 3f + 1.9f * Vector3.up : he.right * -2.6f - he.forward * 2.2f + 2.3f * Vector3.up;
                Vector3 at = washes ? he.forward * 1.5f + 1.1f * Vector3.up : he.forward * 3.4f + he.right * 0.4f + 0.5f * Vector3.up;
                test.Check(Flat(he.position - lake) < 24f && Vector3.Angle(he.forward, Level(lake - he.position)) < 12f, "him at the edge, looking at the lake");
                yield return test.CloseUp(washes ? "washes-his-feet" : "skips-a-stone", he.position + from, he.position + at);
                if (what == BigFootState.SkipStone)
                {
                    yield return test.WaitUntil(() => lakeside.Touches >= touches + 3, 5f, "the stone to skip");
                }
            }

            Debug.Log("Playtest: at the lake after " + arrived + " s, and he was " + furthest + " m from its middle at most");
        }

        static Vector3 Level(Vector3 way) => new(way.x, 0f, way.z);

        static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;
    }
}
