using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Someone throws a toy, a banana and a cardboard Bigfoot, and he goes to the toy, slips on the banana and stops at the
    /// cardboard. Then they slip on their own banana. The treat is in <see cref="DogScenario"/>.
    /// </summary>
    public sealed class DistractionsScenario : Scenario
    {
        static readonly Vector3 Stage = new(-16f, 0f, -76f);
        static readonly Vector2 Spot = new(-5.2f, -90.5f);

        public override float TimeLimit => 200f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            BigFoot bigFoot = BigFoot.Current;
            yield return test.WaitUntilSmooth();

            DistractionHand[] hands = Photographer.All.Select(one => one.GetComponent<DistractionHand>()).ToArray();
            yield return test.WaitUntil(() => hands.All(one => Kinds(one).Distinct().Count() == DistractionSet.Slots), 3f, "three things for each one");
            if (test.Players > 1 && test.Player == 0)
            {
                // Only the host is sure to look before it gives them other things.
                test.Check(hands.SelectMany(Kinds).Distinct().Count() == 4, "one of each between all of them");
            }

            // The last one, so with two players it isn't the host.
            Photographer thrower = Photographer.All.OrderBy(one => one.Slot).Last();
            bool isMe = thrower == Photographer.Local;
            var hand = thrower.GetComponent<DistractionHand>();
            var photos = thrower.GetComponent<PhotoHand>();
            var body = thrower.GetComponentInChildren<HeldItems>(true);
            if (test.Player == 0)
            {
                hand.Give(DistractionSet.Without(DistractionKind.Treat));
                bigFoot.PutAt(Stage, 0f);
            }

            yield return test.WaitUntil(() => hand[2] == DistractionKind.Cutout && Vector3.Distance(bigFoot.transform.position, Stage) < 3f, 10f, "to be ready");
            if (isMe)
            {
                yield return test.GoTo(Spot);
                yield return TakePhoto(test);
            }

            yield return test.WaitUntil(() => photos.Count == 1 && body.PhotosShown == 1, 25f, "a photo in the hand");

            // With a toy in the hand, there is none for the photo.
            var held = thrower.GetComponent<HeldDistraction>();
            yield return test.LookAt(isMe ? bigFoot.transform.position + Vector3.up : thrower.transform.position + Vector3.up);
            if (isMe)
            {
                yield return Hold(test, hand, DistractionKind.Toy);
            }

            yield return test.WaitUntil(() => hand.InHand == DistractionKind.Toy && held.IsVisible && body.PhotosShown == 0, 10f, "a toy instead of the photo");
            if (isMe)
            {
                yield return test.Wait(0.4f);
                test.Check(DistractionBar.Current.IsVisible, "the slots on the screen");
                test.Check(DistractionBar.Current.Words(0).Contains(GameText.NameOf(DistractionKind.Toy)), "the toy in the first slot, not " + DistractionBar.Current.Words(0));
                test.Check(Prompt.Current.Action == GameText.Throw, "to be told how to throw it, not " + Prompt.Current.Action);
            }

            yield return test.SharedShot("in-hand");
            yield return test.Wait(0.5f);

            // The toy pulls him.
            if (test.Player == 0)
            {
                bigFoot.MakePuppet(false);
                // Not to his couch.
                bigFoot.Life.OnlyWalk();
            }

            if (isMe)
            {
                yield return test.Bot.Tap(BotButton.Primary);
            }

            yield return test.WaitUntil(() => Landed(DistractionKind.Toy) != null, 10f, "the toy to land");
            Vector3 toy = Landed(DistractionKind.Toy).transform.position;
            yield return test.WaitUntil(() => hand[0] == DistractionKind.None && !hand.IsHolding && body.PhotosShown == 1, 2f, "an empty slot, and the photo again");
            yield return test.WaitUntil(() => Flat(bigFoot.transform.position, toy) < 3.5f, 20f, "him to go to the toy");
            yield return test.WaitUntil(() => bigFoot.State == BigFootState.Suspicious, 5f, "him to look around there, not to be in " + bigFoot.State);
            yield return test.LookAt(toy + Vector3.up);
            yield return test.Shot("toy");
            yield return test.CloseUp("toy-near", toy + new Vector3(0.5f, 0.45f, -0.7f), toy + 0.05f * Vector3.up);
            yield return Calm(test, bigFoot);

            // The banana makes him slip.
            if (isMe)
            {
                yield return Throw(test, hand, DistractionKind.Banana, Stage);
            }

            yield return test.WaitUntil(() => Landed(DistractionKind.Banana) != null, 15f, "the banana to land");
            Vector3 banana = Landed(DistractionKind.Banana).transform.position;
            yield return test.Wait(0.5f);
            var glint = Landed(DistractionKind.Banana).GetComponentInChildren<ParticleSystem>();
            // Unity stops it while nobody looks at it.
            ParticleSystem.MainModule shine = glint.main;
            shine.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var stars = new ParticleSystem.Particle[4];
            yield return test.WaitUntil(() => glint.GetParticles(stars) > 0 && stars[0].remainingLifetime is > 0.25f and < 0.42f, 5f, "a glint on the banana");
            yield return test.CloseUp("banana-near", banana + new Vector3(0.45f, 0.4f, -0.6f), banana + 0.04f * Vector3.up);
            yield return test.LookAt(banana + Vector3.up);
            yield return test.Wait(1f);
            if (test.Player == 0)
            {
                bigFoot.PutAt(banana, 90f);
                bigFoot.MakePuppet(false);
            }

            yield return test.WaitUntil(() => bigFoot.State == BigFootState.Slip, 5f, "him to slip");
            yield return test.WaitUntil(() => bigFoot.Since > 0.3f, 2f, "him to fly");
            yield return test.Shot("slip");
            yield return test.WaitUntil(() => bigFoot.Since > 1.2f, 2f, "him to lie there");
            yield return test.Shot("on-his-back");
            test.Check(Landed(DistractionKind.Banana) == null, "the banana to be gone");
            yield return Calm(test, bigFoot);

            // He meets a cardboard friend.
            if (isMe)
            {
                yield return Throw(test, hand, DistractionKind.Cutout, Stage);
            }

            yield return test.WaitUntil(() => Landed(DistractionKind.Cutout) != null, 15f, "the cardboard to land");
            Vector3 friend = Landed(DistractionKind.Cutout).transform.position;
            yield return test.LookAt(friend + 1.4f * Vector3.up);
            if (test.Player == 0)
            {
                Vector3 way = friend - Stage;
                way.y = 0f;
                bigFoot.PutAt(friend - way.normalized * 9f, Quaternion.LookRotation(way).eulerAngles.y);
                yield return test.Wait(0.5f);
                bigFoot.MakePuppet(false);
            }

            yield return test.WaitUntil(() => bigFoot.State is BigFootState.Admire or BigFootState.Argue, 20f, "him to stop at the cardboard");
            yield return test.WaitUntil(() => bigFoot.Since > 0.8f, 2f, "him to do something there");
            yield return test.Shot("cutout");
            yield return test.CloseUp("cutout-front", bigFoot.transform.TransformPoint(new Vector3(2.9f, 1.9f, -0.9f)), Vector3.Lerp(bigFoot.transform.position, friend, 0.75f) + 1.6f * Vector3.up);
            yield return Calm(test, bigFoot);

            // And they slip too.
            if (test.Player == 0)
            {
                hand.Give(DistractionSet.Without(DistractionKind.Toy));
            }

            yield return test.WaitUntil(() => hand[0] == DistractionKind.Banana, 3f, "another banana");
            if (isMe)
            {
                yield return Throw(test, hand, DistractionKind.Banana, Stage);
            }

            yield return test.WaitUntil(() => Landed(DistractionKind.Banana) != null, 15f, "the other banana to land");
            banana = Landed(DistractionKind.Banana).transform.position;
            if (isMe)
            {
                // Beyond it, so that they don't stop before.
                Vector3 way = (banana - thrower.transform.position).normalized;
                test.Bot.ReleaseEverything();
                yield return test.LookAt(banana);
                for (float limit = Time.realtimeSinceStartup + 12f; !thrower.Stun.IsStunned && Time.realtimeSinceStartup < limit;)
                {
                    test.TurnTo(banana + way);
                    test.Bot.Move(Vector2.up);
                    yield return null;
                }

                test.Bot.ReleaseEverything();
                test.Bot.LookStick(Vector2.zero);
            }
            else
            {
                yield return test.LookAt(banana + 0.5f * Vector3.up);
            }

            yield return test.WaitUntil(() => thrower.Stun.IsStunned && thrower.Stun.IsSlip, 15f, "them to slip");
            yield return test.WaitUntil(() => photos.Count == 0 && DroppedPhoto.All.Count > 0, 2f, "the photo on the ground");
            yield return test.WaitUntil(() => thrower.Stun.Since > 0.5f, 2f, "them to fly");
            yield return test.Shot("slipped");
            test.Check(!thrower.Stun.HasYogurtOnLens, "a clean lens");
            test.Check(thrower.GetComponent<CameraDamage>().Cracks == 0, "a camera without cracks");
            yield return test.WaitUntil(() => !thrower.Stun.IsStunned, 5f, "to stand up");
            yield return test.Wait(1f);
        }

        /// <summary>Takes it in the hand. With a gamepad they go one after another, and it is the same for the wheel.</summary>
        public static IEnumerator Hold(PlaytestRunner test, DistractionHand hand, DistractionKind kind)
        {
            for (int i = 0; i <= DistractionSet.Slots && hand.InHand != kind; i++)
            {
                yield return test.Bot.Tap(BotButton.Next);
                yield return test.Wait(0.15f);
            }

            test.Check(hand.InHand == kind, "a " + kind + " in the hand, not " + hand.InHand);
        }

        static IEnumerator Throw(PlaytestRunner test, DistractionHand hand, DistractionKind kind, Vector3 towards)
        {
            yield return Hold(test, hand, kind);
            yield return test.LookAt(new Vector3(towards.x, Camera.main.transform.position.y, towards.z));
            yield return test.Bot.Tap(BotButton.Primary);
        }

        static IEnumerator TakePhoto(PlaytestRunner test)
        {
            var camera = Photographer.Local.GetComponent<CameraInHand>();
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.Bot.Tap(BotButton.Primary);
            test.Bot.ReleaseEverything();
        }

        /// <summary>He goes back to his place and stays there.</summary>
        static IEnumerator Calm(PlaytestRunner test, BigFoot bigFoot)
        {
            if (test.Player == 0)
            {
                // The others look at him for a moment too.
                yield return test.Wait(1f);
                bigFoot.MakePuppet(true);
                bigFoot.Life.OnlyWalk();
                bigFoot.Perform(BigFootState.Wander);
                bigFoot.PutAt(Stage + new Vector3(-8f, 0f, 14f), 0f);
            }

            yield return test.WaitUntil(() => bigFoot.State == BigFootState.Wander && Flat(bigFoot.transform.position, Stage) > 10f, 10f, "him to leave");
            yield return test.Wait(0.5f);
        }

        static DistractionKind[] Kinds(DistractionHand hand) => new[] { hand[0], hand[1], hand[2] };

        static Distraction Landed(DistractionKind kind) => Distraction.All.FirstOrDefault(one => one.Kind == kind && one.HasLanded);

        static float Flat(Vector3 one, Vector3 other)
        {
            Vector3 way = one - other;
            return new Vector2(way.x, way.z).magnitude;
        }
    }
}
