using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot hears someone run, finds them, chases them and hits them with a yogurt. Everyone checks what they see: the
    /// fall, the yogurt on the lens and the celebration. Then whoever got it wipes their lens.
    /// </summary>
    public sealed class YogurtScenario : Scenario
    {
        public override float TimeLimit => 75f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            BigFoot bigFoot = BigFoot.Current;
            yield return test.Wait(2f);

            // Something to lose.
            test.Bot.Press(BotButton.RaiseCamera);
            var camera = Photographer.Local.GetComponent<CameraInHand>();
            yield return test.WaitUntil(() => camera.IsAtTheEye, 1f, "the camera at the eye");
            yield return test.Bot.Tap(BotButton.Primary);
            // Long enough for everyone to notice that the camera is up.
            yield return test.Wait(0.7f);
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => Photographer.All.All(one => PhotosOf(one) == 1), 5f, "a photo in every hand");

            // The first player goes to the path and the rest stay behind.
            var spot = new Vector2(-2.5f, -94f);
            if (test.Player == 0)
            {
                yield return test.GoTo(spot);
                bigFoot.MakePuppet(true);
                // Up the path, with his back to everyone.
                bigFoot.PutAt(new Vector3(-16f, 0f, -76f), 0f);
            }

            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, new Vector3(-16f, 0f, -76f)) < 3f, 15f, "him to come");
            // From now on, because a slow computer may still be on its way to the next step when he hears something.
            var seen = new List<BigFootState> { bigFoot.State };
            IEnumerator Remember()
            {
                while (true)
                {
                    if (seen[^1] != bigFoot.State)
                    {
                        seen.Add(bigFoot.State);
                    }

                    yield return null;
                }
            }

            Coroutine memory = test.StartCoroutine(Remember());
            yield return test.LookAt(bigFoot.transform.position + Vector3.up * 1.5f);
            yield return test.Wait(1f);

            string Story() => string.Join(", ", seen);
            if (test.Player == 0)
            {
                bigFoot.MakePuppet(false);
                // Someone runs behind him.
                yield return test.GoTo(new Vector2(-5.2f, -90.5f), true);
            }

            Photographer victim = null;
            bool shotOfChase = false;
            for (float limit = Time.realtimeSinceStartup + 25f; victim == null;)
            {
                test.Check(Time.realtimeSinceStartup < limit, "a hit within 25 s, but he did: " + Story());
                if (!shotOfChase && bigFoot.State == BigFootState.Throw && bigFoot.Since > BigFootMoves.ThrowRelease - 0.2f)
                {
                    shotOfChase = true;
                    yield return test.Shot("throw");
                }

                victim = Photographer.All.FirstOrDefault(one => one.Stun.Hits > 0);
                yield return null;
            }

            test.StopCoroutine(memory);
            foreach (BigFootState state in new[] { BigFootState.Suspicious, BigFootState.Notice, BigFootState.Chase, BigFootState.Throw })
            {
                test.Check(seen.Contains(state), "him to go through " + state + ", but he did: " + Story());
            }

            test.Check(victim.Stun.IsStunned && !victim.Stun.CanBeHit, "the victim to be stunned");
            test.Check(YogurtSplash.Current.Count > 0, "a splash");
            yield return test.WaitUntil(() => PhotosOf(victim) == 0 && DroppedPhoto.All.Count == 1, 0.4f, "the photo of the victim on the ground");
            bool isMe = victim == Photographer.Local;
            Transform eyes = Camera.main.transform;
            if (!isMe)
            {
                yield return test.LookAt(victim.transform.position + Vector3.up);
            }

            yield return test.WaitUntil(() => victim.Stun.Since > 0.45f, 3f, "the fall");
            float far = Vector3.Distance(eyes.position, victim.transform.position + Vector3.up);
            yield return test.Shot("fall");
            if (isMe)
            {
                test.Check(far > 1.5f, "to see themselves from outside, not from " + far + " m");
                test.Check(!YogurtLens.Current.IsDirty, "a clean view of the fall");
            }

            yield return test.WaitUntil(() => bigFoot.State == BigFootState.Celebrate, 3f, "him to celebrate, after " + Story());
            test.Bot.Move(Vector2.up);
            yield return test.WaitUntil(() => victim.Stun.Since > 1.9f, 3f, "to lie on the ground");
            Vector3 stillLies = victim.transform.position;
            yield return test.Shot("ground");
            if (isMe)
            {
                yield return test.WaitUntil(() => victim.Stun.Since > 2.6f, 3f, "to lie there");
                test.Check(Vector3.Distance(stillLies, victim.transform.position) < 0.6f, "to lie still, not walk");
            }

            test.Bot.Move(Vector2.zero);
            yield return test.WaitUntil(() => !victim.Stun.IsStunned, 3f, "to stand up");
            test.Check(Mathf.Abs(victim.Stun.Since - PhotographerStun.Plain) < 0.3f, "a stun of 3 s, not " + victim.Stun.Since);
            test.Check(victim.Stun.IsProtected && !victim.Stun.CanBeHit, "protection after standing up");
            test.Check(victim.Stun.HasYogurtOnLens, "yogurt on the lens");
            if (isMe)
            {
                yield return test.WaitUntil(() => YogurtLens.Current.IsDirty, 2f, "yogurt in front of the eyes");
                yield return test.Wait(0.6f);
                test.Check(Vector3.Distance(eyes.position, victim.transform.position + Vector3.up * 1.6f) < 0.3f, "to be back in their head");
                test.Check(victim.Movement.Stance == Stance.Standing, "to stand, not " + victim.Movement.Stance);
                test.Check(Prompt.Current.Action == GameText.WipeLens, "to be told how to wipe it, not " + Prompt.Current.Action);
                yield return test.Shot("lens");
                yield return test.Bot.Tap(BotButton.WipeLens);
                yield return test.WaitUntil(() => !YogurtLens.Current.IsDirty, 1.5f, "a clean lens after wiping it");
            }

            yield return test.WaitUntil(() => !victim.Stun.HasYogurtOnLens, 10f, "everyone to know that the lens is clean");
            yield return test.WaitUntil(() => bigFoot.State != BigFootState.Celebrate, 5f, "the celebration to end");
            // He is calm now, and leaves them alone for a moment.
            yield return test.Wait(1f);
            if (test.Player == 0)
            {
                bigFoot.MakePuppet(true);
                bigFoot.Perform(BigFootState.Wander);
            }

            yield return test.Wait(1f);
        }

        static int PhotosOf(Photographer who) => who.GetComponent<PhotoHand>().Count;
    }
}
