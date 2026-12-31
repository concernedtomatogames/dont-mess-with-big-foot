using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The host makes Bigfoot walk, run, throw and celebrate in front of everyone. Every computer checks that his feet
    /// don't slide on the ground, and that he has the right face.
    /// </summary>
    public sealed class BigFootMovesScenario : Scenario
    {
        static readonly Vector3 From = new(-16f, 0f, -76f);
        /// <summary>
        /// The bone of the toes is 7 cm over the ground when he stands, and up to 12 cm when he steps on a stone.
        /// </summary>
        const float ToesOnTheGround = 0.13f;

        static readonly Vector3 To = new(-13.5f, 0f, -61f);

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            BigFoot bigFoot = BigFoot.Current;
            // The game fades in from Unity's logo.
            yield return test.Wait(2f);
            if (test.Player == 0)
            {
                bigFoot.MakePuppet(true);
                bigFoot.PutAt(From, 10f);
            }

            // Their own body keeps standing at the van. The camera goes to look at him.
            Photographer.Local.GetComponent<PhotographerView>().enabled = false;
            yield return test.WaitUntil(() => Vector3.Distance(Flat(bigFoot.transform.position), From) < 2f, 5f, "him to come");
            Watch(bigFoot, new Vector3(2.4f, 1.7f, 4.6f));
            yield return test.Wait(1f);
            yield return test.SharedShot("idle");

            float[] still = new float[1];
            if (test.Player == 0)
            {
                bigFoot.WalkTo(To, Speeds.BigFootWalk);
            }

            yield return test.WaitUntil(() => bigFoot.Speed > Speeds.BigFootWalk * 0.9f, 4f, "him to walk");
            yield return WatchFeet(test, bigFoot, 3f * BigFootMoves.WalkCycle, still);
            test.Check(still[0] > 0.35f, "feet that don't slide when he walks, but they are still only " + still[0] + " of the time");
            yield return test.SharedShot("walk");
            yield return test.WaitUntil(() => bigFoot.Speed < 0.2f, 8f, "him to stop");

            if (test.Player == 0)
            {
                // The others see him stop a bit later.
                yield return test.Wait(1f);
                bigFoot.WalkTo(From, Speeds.BigFootRun);
            }

            yield return test.WaitUntil(() => bigFoot.Speed > Speeds.BigFootRun * 0.9f, 4f, "him to run");
            yield return WatchFeet(test, bigFoot, 2f * BigFootMoves.RunCycle, still);
            test.Check(still[0] > 0.1f, "feet that don't slide when he runs, but they are still only " + still[0] + " of the time");
            yield return test.Shot("run");
            yield return test.WaitUntil(() => bigFoot.Speed < 0.2f, 6f, "him to stop");

            yield return Perform(test, bigFoot, BigFootState.Notice, 0.3f);
            yield return Perform(test, bigFoot, BigFootState.Throw, BigFootMoves.ThrowRelease - 0.15f);
            yield return Perform(test, bigFoot, BigFootState.Celebrate, 0.85f);
            yield return test.Wait(1f);
            Photographer.Local.GetComponent<PhotographerView>().enabled = true;
        }

        static IEnumerator Perform(PlaytestRunner test, BigFoot bigFoot, BigFootState state, float shotAt)
        {
            yield return test.Wait(0.5f);
            if (test.Player == 0)
            {
                bigFoot.Perform(state);
            }

            yield return test.WaitUntil(() => bigFoot.State == state, 5f, "him to " + state);
            Watch(bigFoot, new Vector3(2.2f, 1.8f, 4.4f));
            yield return test.WaitUntil(() => bigFoot.Since >= shotAt, 5f, "the middle of " + state);
            BigFootExpression expected = BigFootFace.ExpressionWhen(state);
            float share = bigFoot.GetComponent<BigFootFace>().ShareOf(expected);
            test.Check(share == 1f, "the " + expected + " face for " + state + ", but it is only " + share + " of it");
            yield return test.Shot(state.ToString().ToLowerInvariant());
            if (test.Player == 0)
            {
                yield return test.WaitUntil(() => bigFoot.Since > 3.8f, 6f, "the end of " + state);
                bigFoot.Perform(BigFootState.Wander);
            }

            yield return test.WaitUntil(() => bigFoot.State == BigFootState.Wander, 8f, "him to calm down");
        }

        static void Watch(BigFoot bigFoot, Vector3 from)
        {
            Transform eyes = Camera.main.transform;
            eyes.position = bigFoot.transform.TransformPoint(from);
            eyes.LookAt(bigFoot.transform.position + 1.45f * Vector3.up);
        }

        /// <summary>
        /// The share of the time that a foot stands still on the ground, on average. Feet that slide are never still: with
        /// steps 20% too slow for his speed, this is almost 0. Follows him with the camera.
        /// </summary>
        static IEnumerator WatchFeet(PlaytestRunner test, BigFoot bigFoot, float seconds, float[] result)
        {
            var animator = bigFoot.GetComponent<Animator>();
            Transform[] toes = { animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes) };
            Vector3[] before = null;
            float still = 0f;
            float time = 0f;
            while (time < seconds)
            {
                yield return new WaitForEndOfFrame();
                Watch(bigFoot, new Vector3(4.4f, 1.6f, 1.8f));
                Vector3[] now = toes.Select(toe => toe.position).ToArray();
                if (before != null)
                {
                    time += Time.deltaTime;
                    float slow = 0.15f * bigFoot.Speed * Time.deltaTime;
                    still += Time.deltaTime * 0.5f
                        * Enumerable.Range(0, 2).Count(side => Flat(now[side] - before[side]).magnitude < slow && IsLow(now[side]));
                }

                before = now;
            }

            result[0] = still / time;
            Debug.Log("Playtest: each foot stands still " + result[0] + " of the time at " + bigFoot.Speed + " m/s");
        }

        static bool IsLow(Vector3 toe) =>
            Physics.Raycast(toe + Vector3.up, Vector3.down, out RaycastHit hit, 3f, 1 << Layers.World, QueryTriggerInteraction.Ignore)
            && toe.y - hit.point.y < ToesOnTheGround;

        static Vector3 Flat(Vector3 one) => new(one.x, 0f, one.z);
    }
}
