using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Walks, sprints, crouches and jumps on the path, and measures each one. With more players, everyone does it side
    /// by side and then they look at each other.
    /// </summary>
    public sealed class MoveScenario : Scenario
    {
        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            var movement = Photographer.Local.GetComponent<PhotographerMovement>();
            Transform me = movement.transform;
            Transform eyes = Camera.main.transform;
            yield return test.WaitUntil(() => movement.Stance == Stance.Standing && Mathf.Abs(movement.Velocity.y) < 4f, 3f, "to stand");

            // Everyone has their own lane.
            var start = new Vector2(-4.6f, -91.2f);
            Vector2 ahead = (new Vector2(-16f, -76f) - start).normalized;
            Vector2 lane = start + new Vector2(ahead.y, -ahead.x) * (0.55f - test.Player * 1.1f);
            // The one with the furthest lane goes first.
            yield return test.Wait((test.Players - 1 - test.Player) * 1.5f);
            yield return test.GoTo(new Vector2(-1f, -95f));
            yield return test.GoTo(lane);
            Vector2 end = lane + ahead * 60f;
            yield return test.LookAt(new Vector3(end.x, eyes.position.y, end.y));

            var measured = new float[1];
            test.Bot.Move(Vector2.up);
            yield return Speed(test, me, 1f, measured);
            Near(test, measured[0], Speeds.PhotographerWalk, "walking speed");

            test.Bot.Press(BotButton.Sprint);
            yield return Speed(test, me, 1f, measured);
            Near(test, measured[0], Speeds.PhotographerSprint, "sprinting speed");
            test.Check(movement.Stance == Stance.Sprinting, "to be sprinting");
            test.Check(measured[0] < Speeds.BigFootRun * 0.8f, "to be much slower than Bigfoot");
            test.Bot.Release(BotButton.Sprint);

            test.Bot.Press(BotButton.Crouch);
            yield return Speed(test, me, 1f, measured);
            Near(test, measured[0], Speeds.PhotographerCrouch, "crouching speed");
            test.Check(eyes.position.y - me.position.y < 1f, "the eyes to go down when crouching");
            test.Bot.Release(BotButton.Crouch);
            test.Bot.Move(Vector2.zero);
            yield return test.Wait(0.5f);
            test.Check(eyes.position.y - me.position.y > 1.5f, "to stand up again");

            float floor = me.position.y;
            float highest = floor;
            yield return test.Bot.Tap(BotButton.Jump);
            for (float limit = Time.time + 1.2f; Time.time < limit;)
            {
                highest = Mathf.Max(highest, me.position.y);
                yield return null;
            }

            test.Check(highest - floor is > 0.7f and < 1.1f, "to jump about 0.95 m, not " + (highest - floor));
            test.Check(movement.Stance == Stance.Standing, "to land");

            if (test.Players > 1)
            {
                // Meet, look at each other, and one crouches.
                yield return test.GoTo(lane + ahead * (15f + test.Player * 2.5f));
                yield return test.WaitUntil(
                    () => Photographer.All.All(one => one == Photographer.Local
                        || Vector3.Distance(one.transform.position, me.position) < 5f), 15f, "the others to come");
                // They may still be walking the last steps.
                yield return test.Wait(2f);
                Photographer other = Photographer.All.First(one => one != Photographer.Local);
                yield return test.LookAt(other.transform.position + Vector3.up);
                if (test.Player == 1)
                {
                    test.Bot.Press(BotButton.Crouch);
                }

                yield return test.SharedShot("together");
                yield return test.Wait(0.5f);
                test.Bot.ReleaseEverything();
                yield return test.Wait(1f);
            }
            else
            {
                yield return test.Shot("path");
            }
        }

        static void Near(PlaytestRunner test, float actual, float expected, string what) =>
            test.Check(Mathf.Abs(actual - expected) < expected * 0.08f, what + " to be " + expected + ", not " + actual);

        // Lets the speed settle first.
        static IEnumerator Speed(PlaytestRunner test, Transform me, float seconds, float[] result)
        {
            yield return test.Wait(0.4f);
            Vector3 from = me.position;
            float startedAt = Time.time;
            yield return test.Wait(seconds);
            Vector3 moved = me.position - from;
            moved.y = 0f;
            result[0] = moved.magnitude / (Time.time - startedAt);
        }
    }
}
