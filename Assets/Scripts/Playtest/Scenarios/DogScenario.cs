using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The dog follows Bigfoot, barks at someone who comes near, eats their treat and doesn't bark at them any more. Then
    /// Bigfoot pets it. Everyone sees the same.
    /// </summary>
    public sealed class DogScenario : Scenario
    {
        static readonly Vector3 Stage = new(-16f, 0f, -76f);
        static readonly Vector2 OnTheWay = new(-11f, -82f);
        static readonly Vector2 Near = new(-12.5f, -76.5f);

        public override float TimeLimit => 150f;

        public override bool DogIsFree => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && Dog.Current != null, 10f, "to see Bigfoot and his dog");
            BigFoot bigFoot = BigFoot.Current;
            Dog dog = Dog.Current;
            test.Check(Vector3.Distance(bigFoot.transform.position, dog.transform.position) < 6f, "the dog next to him");
            yield return test.WaitUntilSmooth();

            // The last one, so with two players it isn't the host.
            Photographer friend = Photographer.All.OrderBy(one => one.Slot).Last();
            bool isMe = friend == Photographer.Local;
            var hand = friend.GetComponent<DistractionHand>();
            float loudest = 0f;
            void Hear(Vector3 place, float reach) => loudest = Mathf.Max(loudest, reach);
            if (test.Player == 0)
            {
                hand.Give(DistractionSet.Without(DistractionKind.Banana));
                bigFoot.PutAt(Stage + new Vector3(-1f, 0f, 5f), 180f);
                dog.PutAt(Stage + new Vector3(-6f, 0f, 14f), 180f);
                Noises.Made += Hear;
            }

            // It is some meters behind him, and he walks.
            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, Stage) < 7f, 10f, "him to come");
            if (test.Player == 0)
            {
                bigFoot.WalkTo(Stage, Speeds.BigFootWalk);
            }

            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, Stage) < 2f, 10f, "him to walk");
            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, dog.transform.position) < 3.5f, 10f, "the dog to follow him");
            test.Check(dog.Barks == 0, "no barks while nobody is near");

            // Someone comes near.
            if (isMe)
            {
                yield return test.GoTo(OnTheWay);
                yield return test.GoTo(Near);
            }

            yield return test.LookAt(dog.transform.position + 0.4f * Vector3.up);
            yield return test.WaitUntil(() => dog.State == DogState.Bark && dog.Barks > 0, 25f, "the dog to bark");
            yield return test.Shot("bark");
            yield return test.CloseUp("bark-near", dog.transform.TransformPoint(new Vector3(0.8f, 0.6f, 1.2f)), dog.transform.position + 0.3f * Vector3.up);
            yield return test.WaitUntil(() => dog.Barks >= 3, 6f, "more barks");
            if (test.Player == 0)
            {
                test.Check(loudest >= Dog.BarkReach, "a noise that Bigfoot hears, not " + loudest);
                Noises.Made -= Hear;
            }

            // A treat makes it a friend.
            if (isMe)
            {
                yield return DistractionsScenario.Hold(test, hand, DistractionKind.Treat);
                yield return test.LookAt(dog.transform.position + 0.5f * Vector3.up);
                yield return test.Bot.Tap(BotButton.Primary);
            }

            yield return test.WaitUntil(() => dog.State == DogState.Eat, 20f, "the dog to eat");
            yield return test.LookAt(dog.transform.position + 0.3f * Vector3.up);
            yield return test.Wait(1.2f);
            Transform figure = dog.Figure;
            test.Check(Physics.Raycast(figure.position + Vector3.up, Vector3.down, out RaycastHit ground, 2f, 1 << Layers.World) && Mathf.Abs(ground.distance - 1f) < 0.05f,
                "the dog on the ground, not " + (1f - ground.distance).ToString("0.00") + " m under it");
            yield return test.CloseUp("treat", dog.transform.TransformPoint(new Vector3(0.9f, 0.6f, 1f)), dog.transform.TransformPoint(new Vector3(0f, 0.2f, 0.2f)));
            yield return test.WaitUntil(() => dog.IsFriendOf(friend), 6f, "a new friend");
            yield return test.Wait(1f);
            int barks = dog.Barks;
            yield return test.Wait(DogMind.BarkPause + 3f);
            test.Check(dog.Barks == barks, "no more barks at a friend, not " + (dog.Barks - barks));

            // Everyone leaves, and he pets his dog with his back to them.
            if (isMe)
            {
                yield return test.GoTo(new Vector2(0f, -97f));
            }

            yield return test.WaitUntil(() => Vector3.Distance(friend.transform.position, Stage) > 22f, 25f, "to be alone");
            test.Bot.Press(BotButton.Crouch);
            yield return test.Wait(0.5f);
            if (test.Player == 0)
            {
                bigFoot.PutAt(Stage, Quaternion.LookRotation(Stage - new Vector3(0f, 0f, -98f)).eulerAngles.y);
                yield return test.Wait(1f);
                bigFoot.MakePuppet(false);
                bigFoot.Life.OnlyWalk();
                bigFoot.MissTheDog();
            }

            yield return test.WaitUntil(() => bigFoot.State == BigFootState.PetDog, 20f, "him to pet the dog");
            Photographer.Local.GetComponent<PhotographerView>().enabled = false;
            Transform eyes = Camera.main.transform;
            eyes.position = bigFoot.transform.TransformPoint(new Vector3(1.9f, 1f, 3.2f));
            eyes.LookAt(Vector3.Lerp(bigFoot.transform.position, dog.transform.position, 0.7f) + 0.75f * Vector3.up);
            yield return test.WaitUntil(() => bigFoot.Since > 1.6f, 3f, "him to bend down");
            test.Check(BigFootBody.Current.Activity == BigFootActivity.PettingDog, "a photo of him petting his dog, not " + BigFootBody.Current.Activity);
            test.Check(dog.State == DogState.Wait, "the dog to hold still, not " + dog.State);
            float apart = Vector3.Distance(bigFoot.transform.position, dog.transform.position);
            test.Check(apart is > 1.5f and < 2.1f, "the dog under his hand, not " + apart.ToString("0.00") + " m away");
            yield return test.Shot("pet");
            yield return test.WaitUntil(() => bigFoot.State != BigFootState.PetDog, 5f, "him to go on");
            if (test.Player == 0)
            {
                bigFoot.MakePuppet(true);
                bigFoot.Perform(BigFootState.Wander);
            }

            Photographer.Local.GetComponent<PhotographerView>().enabled = true;
            test.Bot.ReleaseEverything();
            yield return test.Wait(1f);
        }
    }
}
