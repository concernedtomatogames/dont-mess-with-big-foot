using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// One player goes in a wheelchair and the others watch: they sprint, crouch, and fall over with it after a yogurt. It needs
    /// "-Players 2 -InWheelchair 1", or 0. "-BreakSync moves" needs 0, because it only stops players of other computers. That
    /// they are as fast as on foot is checked by "move", with the same option.
    /// </summary>
    public sealed class WheelchairScenario : Scenario
    {
        static readonly Vector2 Start = new(-4.6f, -91.2f);
        static readonly Vector2 Ahead = (new Vector2(-16f, -76f) - Start).normalized;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            test.Check(test.Players > 1, "someone to watch");
            bool Sits(Photographer one) => one.GetComponent<PhotographerWheelchair>().Chair != null;
            yield return test.WaitUntil(() => Photographer.All.Count(Sits) == 1, 3f, "one of them in a wheelchair");
            Photographer rider = Photographer.All.Single(Sits);
            Transform place = rider.transform;
            Wheelchair chair = rider.GetComponent<PhotographerWheelchair>().Chair;
            test.Check(chair.isActiveAndEnabled, "to see the wheelchair");
            yield return test.WaitUntilSmooth();
            if (rider == Photographer.Local)
            {
                yield return Ride(test, rider);
            }
            else
            {
                yield return Watch(test, rider, chair);
            }

            yield return test.WaitUntil(() => rider.Stun.Hits == 1 && !rider.Stun.IsStunned, 10f, "them to get up");
            yield return test.Wait(1f);
            test.Check(Quaternion.Angle(Quaternion.identity, chair.transform.localRotation) < 30f, "the chair on its wheels again");
            if (rider != Photographer.Local)
            {
                yield return Close(test, "up-again", place);
            }
            else
            {
                // Whoever leaves takes their photographer with them, and the others are still looking.
                yield return test.Shot("first-person");
                yield return test.Wait(3f);
            }
        }

        static IEnumerator Ride(PlaytestRunner test, Photographer rider)
        {
            yield return test.GoTo(Start);
            yield return test.GoTo(Start + Ahead * 18f, true);
            test.Bot.Press(BotButton.Crouch);
            yield return test.Wait(3f);
            test.Bot.Release(BotButton.Crouch);
            yield return test.Wait(2f);
            if (test.Player == 0)
            {
                rider.Stun.Hit(-rider.transform.forward);
            }

            yield return test.WaitUntil(() => rider.Stun.IsStunned, 10f, "a yogurt");
        }

        static IEnumerator Watch(PlaytestRunner test, Photographer rider, Wheelchair chair)
        {
            Transform place = rider.transform;
            PhotographerMovement movement = rider.Movement;
            PhotographerBody.Skeleton bones = rider.GetComponent<PhotographerBody>().Bones;
            yield return test.WaitUntil(() => movement.Stance == Stance.Sprinting, 25f, "them to sprint");
            float before = chair.Rolled.x;
            Vector3 from = place.position;
            yield return test.Wait(1f);
            float rolled = (chair.Rolled.x - before) * Mathf.Deg2Rad * 0.27f;
            float went = Vector3.Distance(from, place.position);
            test.Check(Mathf.Abs(rolled - went) < 0.25f * went, $"the wheels to roll {went} m, not {rolled}");
            float sitting = bones.Eyes.y - place.position.y;
            yield return Close(test, "rolling", place);

            yield return test.WaitUntil(() => movement.Stance == Stance.Crouching, 15f, "them to crouch");
            yield return test.Wait(0.8f);
            float crouching = bones.Eyes.y - place.position.y;
            test.Check(crouching < sitting - 0.15f, $"their head to go down from {sitting}, not to {crouching}");
            yield return Close(test, "crouching", place);

            yield return test.WaitUntil(() => movement.Stance == Stance.Standing, 10f, "them to sit up");
            yield return test.Wait(1f);
            if (test.Player == 0)
            {
                // Only the host can, and the one who rides does it too if they are the host.
                rider.Stun.Hit(-place.forward);
            }

            yield return test.WaitUntil(() => rider.Stun.IsStunned && rider.Stun.Since > 0.4f, 5f, "them to fly");
            yield return Close(test, "flying", place);
            yield return test.WaitUntil(() => rider.Stun.Since > 1.6f, 5f, "them to land");
            yield return Close(test, "lying", place);
        }

        static IEnumerator Close(PlaytestRunner test, string name, Transform who) =>
            test.CloseUp(name, who.position + who.right * 2.1f + who.forward * 2.2f + Vector3.up * 1.5f, who.position + Vector3.up * 0.75f);
    }
}
