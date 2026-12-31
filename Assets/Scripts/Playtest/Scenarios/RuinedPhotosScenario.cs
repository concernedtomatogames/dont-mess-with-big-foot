using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Someone loses their photo to a yogurt and takes another one with the lens still dirty. Then Bigfoot finds the lost photo
    /// and stomps on it, and nobody can pick it up any more.
    /// </summary>
    public sealed class RuinedPhotosScenario : Scenario
    {
        static readonly Vector3 Spot = new(-5.2f, 0f, -90.5f);
        static readonly Vector3 Stage = new(-13f, 0f, -80f);

        public override float TimeLimit => 100f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            BigFoot bigFoot = BigFoot.Current;
            Photographer victim = Photographer.All.OrderBy(one => one.Slot).Last();
            bool isMe = victim == Photographer.Local;
            var hand = victim.GetComponent<PhotoHand>();
            var camera = victim.GetComponent<CameraInHand>();
            HeldItems[] items = victim.GetComponentsInChildren<HeldItems>(true);
            Vector3 start = Photographer.Local.transform.position;
            Vector3 victimStart = victim.transform.position;
            DroppedPhoto lost = null;
            if (test.Player == 0)
            {
                bigFoot.PutAt(Stage, 145f);
                bigFoot.Perform(BigFootState.Celebrate);
            }

            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, Stage) < 3f, 10f, "him to come");
            if (isMe)
            {
                yield return test.GoTo(new Vector2(Spot.x, Spot.z));
                yield return TakePhoto(test, bigFoot, camera);
                test.Check(camera.LastScore.Lines.All(one => one.Reason != ScoreReason.Yogurt), "a clean lens");
            }

            yield return test.WaitUntil(() => hand.Count == 1 && items.Any(one => one.PhotosShown == 1), 25f, "a photo in the hand");
            if (!isMe)
            {
                yield return test.LookAt(victim.transform.position + Vector3.up);
            }

            if (test.Player == 0)
            {
                victim.Stun.Hit(Vector3.forward);
            }

            yield return test.WaitUntil(() => victim.Stun.IsStunned && hand.Count == 0 && DroppedPhoto.All.Count == 1, 5f, "the photo on the ground");
            lost = DroppedPhoto.All[0];
            yield return test.WaitUntil(() => victim.Stun.Since > 1.6f, 5f, "to lie on the ground");
            test.Check(items.All(one => one.PhotosShown == 0), "no photo in the hand of someone on the floor");
            yield return test.Shot("floor");

            yield return test.WaitUntil(() => !victim.Stun.IsStunned, 5f, "to stand up");
            if (isMe)
            {
                yield return test.WaitUntil(() => YogurtLens.Current.IsDirty, 2f, "yogurt in front of the eyes");
                yield return test.Wait(0.6f);
                yield return TakePhoto(test, bigFoot, camera);
                test.Check(camera.LastScore.Lines.Any(one => one.Reason == ScoreReason.Yogurt), "YOGURT! on the photo");
                yield return test.Wait(2.6f);
                yield return test.Shot("dirty");
                yield return test.Bot.Tap(BotButton.WipeLens);
                yield return test.GoTo(new Vector2(start.x, start.z));
                test.Bot.Press(BotButton.Crouch);
            }

            yield return test.WaitUntil(() => hand.Count == 1 && !victim.Stun.HasYogurtOnLens
                && Vector3.Distance(victim.transform.position, victimStart) < 1.5f && victim.Movement.Stance == Stance.Crouching, 30f, "the victim to come back");
            test.Bot.Press(BotButton.Crouch);
            yield return test.LookAt(lost.transform.position);
            if (test.Player == 0)
            {
                // Between them and the photo, with his back to them.
                Vector3 way = lost.transform.position - start;
                way.y = 0f;
                bigFoot.PutAt(lost.transform.position - way.normalized * 5f, Quaternion.LookRotation(way).eulerAngles.y);
                bigFoot.Perform(BigFootState.Wander);
                yield return test.Wait(1f);
                bigFoot.MakePuppet(false);
            }

            yield return test.WaitUntil(() => bigFoot.State == BigFootState.Stomp, 15f, "him to find the photo");
            Photographer.Local.GetComponent<PhotographerView>().enabled = false;
            Transform eyes = Camera.main.transform;
            eyes.position = lost.transform.position + bigFoot.transform.rotation * new Vector3(2.8f, 1.7f, 3.2f);
            eyes.LookAt(lost.transform.position + 1.1f * Vector3.up);
            yield return test.WaitUntil(() => bigFoot.Since > BigFootMoves.StompHit - 0.14f, 2f, "his foot in the air");
            yield return test.Shot("foot-up");
            yield return test.WaitUntil(() => lost.IsRuined, 2f, "the photo to be ruined");
            yield return test.Shot("stomp");
            if (test.Player == 0)
            {
                yield return test.WaitUntil(() => bigFoot.State == BigFootState.Wander, 3f, "him to go on");
                bigFoot.MakePuppet(true);
                bigFoot.PutAt(Stage, 145f);
            }

            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, Stage) < 3f, 6f, "him to leave");
            Photographer.Local.GetComponent<PhotographerView>().enabled = true;
            test.Bot.ReleaseEverything();
            if (isMe)
            {
                Vector3 place = lost.transform.position;
                Vector3 back = (victim.transform.position - place).normalized;
                yield return test.GoTo(new Vector2(place.x + back.x * 1.5f, place.z + back.z * 1.5f));
                yield return test.LookAt(place);
                yield return test.Wait(0.4f);
                test.Check(hand.InReach == null && Prompt.Current.Action != GameText.PickUp, "no offer to pick up a ruined photo");
                yield return test.Bot.Tap(BotButton.Interact);
                yield return test.Wait(0.5f);
                yield return test.Shot("ruined");
                // The others look for a moment too, and this player must still be here.
                yield return test.Wait(2.5f);
            }
            else
            {
                yield return test.WaitUntil(() => Vector3.Distance(victim.transform.position, lost.transform.position) < 2.2f, 25f, "the victim to try");
                yield return test.Wait(1f);
            }

            test.Check(hand.Count == 1 && lost != null && lost.IsRuined, "the ruined photo to stay on the ground");
            yield return test.Wait(1f);
        }

        static IEnumerator TakePhoto(PlaytestRunner test, BigFoot bigFoot, CameraInHand camera)
        {
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.LookAt(bigFoot.transform.position + 1.5f * Vector3.up);
            PhotoScore before = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != before, 0.5f, "a photo");
            test.Check(camera.LastScore.Points > 0, "him in the photo");
            test.Bot.ReleaseEverything();
        }
    }
}
