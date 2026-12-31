using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot throws a sticky yogurt at the ground. Someone runs through the puddle, and so does he, and it slows both. Then he
    /// throws an explosive one between everyone, and they all fly away from it.
    /// </summary>
    public sealed class SpecialYogurtScenario : Scenario
    {
        static readonly Vector3 Stage = new(-13f, 0f, -80f);
        static readonly Vector3 Puddle = new(-5.2f, 0f, -90.5f);
        static readonly Vector3 Blast = new(-2.5f, 0f, -94f);

        public override float TimeLimit => 100f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            BigFoot bigFoot = BigFoot.Current;
            Transform me = Photographer.Local.transform;
            // Around the place of the explosion, close enough for all to fly.
            float turn = Photographer.Local.Slot * 360f / test.Players;
            Vector3 spot = Blast + Quaternion.Euler(0f, 200f + turn, 0f) * Vector3.forward * 2f;
            yield return test.GoTo(Flat(spot));
            if (test.Player == 0)
            {
                bigFoot.PutAt(Stage, 145f);
            }

            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, Stage) < 3f, 10f, "him to come");
            yield return test.LookAt(Puddle);
            yield return test.Wait(1f);

            // Sticky.
            if (test.Player == 0)
            {
                bigFoot.ThrowAt(OnGround(Puddle), YogurtKind.Sticky);
            }

            yield return test.WaitUntil(() => Yogurt.AllPuddles.Count == 1, 5f, "a puddle");
            Vector3 middle = Yogurt.AllPuddles[0].transform.position;
            test.Check(Yogurt.IsSticky(middle) && !Yogurt.IsSticky(me.position), "the puddle to be over there");
            test.Check(Photographer.All.All(one => one.Stun.Hits == 0), "nobody hit");
            yield return test.LookAt(middle);
            yield return test.Wait(0.7f);
            yield return test.Shot("sticky");

            Photographer runner = Photographer.All.OrderBy(one => one.Slot).Last();
            Vector3 across = middle + (middle - Blast).normalized * 1f;
            if (runner == Photographer.Local)
            {
                yield return RunAcross(test, middle, across);
                yield return test.GoTo(Flat(spot));
            }
            else
            {
                yield return test.WaitUntil(() => runner != null && Yogurt.IsSticky(runner.transform.position), 20f, "someone to run into it");
                yield return test.WaitUntil(() => runner != null && !Yogurt.IsSticky(runner.transform.position), 20f, "them to come out");
            }

            if (test.Player == 0)
            {
                yield return SlowsBigFoot(test, bigFoot, middle);
                bigFoot.MakePuppet(true);
                bigFoot.PutAt(Stage, 145f);
            }

            // Explosive.
            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, Stage) < 1.5f
                && Photographer.All.All(one => Vector3.Distance(Flat3(one.transform.position), Flat3(Blast)) < 3f), 30f, "everyone in their place");
            yield return test.LookAt(bigFoot.transform.position + Vector3.up * 1.5f);
            yield return test.Wait(1.5f);
            Vector3 before = me.position;
            if (test.Player == 0)
            {
                bigFoot.ThrowAt(OnGround(Blast), YogurtKind.Explosive);
            }

            yield return test.WaitUntil(() => Object.FindObjectsByType<Yogurt>().Any(one => one.Kind == YogurtKind.Explosive), 5f, "a yogurt in the air");
            yield return test.Wait(0.3f);
            yield return test.Shot("in-the-air");
            yield return test.WaitUntil(() => Photographer.All.All(one => one.Stun.Hits == 1), 4f, "everyone to be hit");
            PhotographerStun stun = Photographer.Local.Stun;
            yield return test.WaitUntil(() => stun.Since > 0.3f, 3f, "the blast");
            yield return test.Shot("blast");
            float highest = 0f;
            while (stun.Since < 1.8f)
            {
                highest = Mathf.Max(highest, me.position.y - before.y);
                yield return null;
            }

            test.Check(highest > 1.5f, "to fly high, not " + highest + " m");
            float far = Vector3.Distance(Flat3(me.position), Flat3(Blast));
            test.Check(far > Vector3.Distance(Flat3(before), Flat3(Blast)) + 1f, "to fly away from the blast, and end further than " + far + " m");
            test.Check(Photographer.All.All(one => one.Stun.IsStunned), "everyone on the ground");
            yield return test.WaitUntil(() => stun.Since > PhotographerStun.Plain + 0.5f, 4f, "more than a plain stun");
            test.Check(stun.IsStunned, "an explosive stun to be longer than a plain one");
            yield return test.WaitUntil(() => !stun.IsStunned, 3f, "to stand up");
            test.Check(Mathf.Abs(stun.Since - 5f) < 0.3f, "a stun of 5 s, not " + stun.Since);
            test.Check(stun.IsProtected, "protection after standing up");
            // The view goes back into their head first.
            yield return test.WaitUntil(() => YogurtLens.Current.IsDirty, 2f, "yogurt in front of the eyes");
            yield return test.Wait(0.3f);
            yield return test.Bot.Tap(BotButton.WipeLens);
            yield return test.WaitUntil(() => Photographer.All.All(one => !one.Stun.HasYogurtOnLens), 5f, "clean lenses");
            yield return test.Wait(1f);
        }

        static IEnumerator RunAcross(PlaytestRunner test, Vector3 middle, Vector3 across)
        {
            PhotographerMovement movement = Photographer.Local.Movement;
            float fastestOutside = 0f;
            float fastestInside = 0f;
            float inside = 0f;
            test.Bot.Press(BotButton.Sprint);
            for (float limit = Time.realtimeSinceStartup + 15f; Vector3.Distance(Flat3(movement.transform.position), Flat3(across)) > 0.5f;)
            {
                test.Check(Time.realtimeSinceStartup < limit, "to get through the puddle, still at " + movement.transform.position);
                float turn = test.TurnTo(new Vector3(across.x, Camera.main.transform.position.y, across.z));
                test.Bot.Move(Mathf.Abs(turn) > 30f ? Vector2.zero : Vector2.up);
                float speed = new Vector2(movement.Velocity.x, movement.Velocity.z).magnitude;
                inside = Yogurt.IsSticky(movement.transform.position) ? inside + Time.deltaTime : 0f;
                if (inside == 0f)
                {
                    fastestOutside = Mathf.Max(fastestOutside, speed);
                }
                else if (inside > 0.4f)
                {
                    fastestInside = Mathf.Max(fastestInside, speed);
                }

                yield return null;
            }

            test.Bot.ReleaseEverything();
            test.Bot.Move(Vector2.zero);
            test.Check(fastestOutside > 3.5f, "to run before the puddle, not " + fastestOutside);
            test.Check(fastestInside is > 0.3f and < Speeds.PhotographerWalk * Speeds.InStickyYogurt + 0.15f, "to be slow in it, not " + fastestInside);
        }

        static IEnumerator SlowsBigFoot(PlaytestRunner test, BigFoot bigFoot, Vector3 middle)
        {
            Transform him = bigFoot.transform;
            bigFoot.WalkTo(middle + (middle - him.position).normalized * 3f, Speeds.BigFootRun);
            float inside = 0f;
            float slowest = float.PositiveInfinity;
            yield return test.WaitUntil(() => Yogurt.IsSticky(him.position), 10f, "him to run into the puddle");
            Vector3 before = him.position;
            while (Yogurt.IsSticky(him.position) && inside < 4f)
            {
                yield return null;
                inside += Time.deltaTime;
                slowest = Mathf.Min(slowest, Vector3.Distance(before, him.position) / Mathf.Max(Time.deltaTime, 0.001f));
                before = him.position;
            }

            test.Check(slowest < Speeds.BigFootRun * Speeds.InStickyYogurt + 0.5f, "the puddle to slow him, not " + slowest);
        }

        static Vector3 OnGround(Vector3 place) =>
            Physics.Raycast(place + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 30f, 1 << Layers.World, QueryTriggerInteraction.Ignore) ? hit.point : place;

        static Vector2 Flat(Vector3 place) => new(place.x, place.z);

        static Vector3 Flat3(Vector3 place) => new(place.x, 0f, place.z);
    }
}
