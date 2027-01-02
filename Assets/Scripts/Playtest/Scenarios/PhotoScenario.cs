using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Takes photos of Bigfoot, good and bad, and checks the lens, the score and the hand. Then fills the hand, chooses a
    /// photo, drops it and picks it up again.
    /// </summary>
    public sealed class PhotoScenario : Scenario
    {
        public override float TimeLimit => 90f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            Photographer me = Photographer.Local;
            var camera = me.GetComponent<CameraInHand>();
            var hand = me.GetComponent<PhotoHand>();
            var view = me.GetComponent<FirstPersonView>();
            Transform bigFoot = BigFootBody.Current.transform;
            Vector3 belly = bigFoot.position + 1.5f * Vector3.up;

            Place(me, bigFoot, new Vector3(1.6f, 0f, 6.4f));
            yield return test.Wait(0.3f);
            yield return test.LookAt(belly);
            test.Check(view.IsVisible, "to see the camera they carry");
            // The game fades in from Unity's logo.
            yield return test.Wait(2.5f);
            yield return test.Shot("camera");

            // Bigfoot on the right line of the grid, crouching: the good photo.
            test.Bot.Press(BotButton.Crouch);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye, 1f, "the camera at the eye");
            yield return null;
            test.Check(!view.IsVisible, "only the viewfinder with the camera at the eye");
            yield return test.LookAt(OffCenter(belly, -7.4f));
            yield return test.Wait(0.5f);
            yield return test.Shot("viewfinder");

            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != null, 0.5f, "a photo");
            PhotoScore good = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            test.Check(camera.LastScore == good, "the lens to be closed right after a photo");
            yield return test.Wait(0.12f);
            yield return test.Shot("lens");
            test.Check(Has(good, ScoreReason.RuleOfThirds) && Has(good, ScoreReason.SteadyHands) && Has(good, ScoreReason.Danger),
                "a good photo, not " + Describe(good));
            test.Check(good.Stars == 3 && good.Points >= 400, "a little under four stars, not " + Describe(good));
            yield return test.WaitUntil(() => ScoreFeedback.Current.IsComplete, 4f, "the whole score");
            yield return test.Wait(0.5f);
            yield return test.Shot("score");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => hand.Count == 1, 1f, "the photo in the hand");
            test.Check(hand[0].Points == good.Points && hand[0].Stars == good.Stars, "the points on the photo");
            yield return test.WaitUntil(() => PhotoAlbum.PrintOf(null, hand[0]).IsDeveloped, 3f, "the photo to develop");
            yield return test.WaitUntil(() => PhotoAlbum.Images.ContainsKey(hand[0].Id), 2f, "the image to send");
            test.Check(PictureCheck.ShowsSomething(PhotoAlbum.Images[hand[0].Id]), "something in the photo");

            // Zoomed, in the middle.
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the lens to open");
            for (int i = 0; i < 2; i++)
            {
                yield return test.Bot.Tap(BotButton.Next);
            }

            yield return test.LookAt(belly);
            yield return test.Wait(0.3f);
            test.Check(camera.Zoom > 1.5f, "to zoom");
            yield return test.Shot("zoomed");
            PhotoFacts zoomed = BigFootBody.Current.Look(Camera.main);
            yield return Shoot(test, camera);
            test.Check(Has(camera.LastScore, ScoreReason.Bullseye), "a bullseye, not " + Describe(camera.LastScore) + ". Zoom " + camera.Zoom
                + ", " + zoomed.Visible + " of him in the photo, his middle at " + zoomed.Middle
                + ". " + BigFootBody.Current.WhatHidesHim(Camera.main));
            test.Bot.ReleaseEverything();

            // Running past him: blurry.
            yield return test.Wait(1.1f);
            test.Bot.Press(BotButton.RaiseCamera);
            test.Bot.Press(BotButton.Sprint);
            test.Bot.Move(new Vector2(0.5f, 0.86f));
            yield return test.Wait(0.55f);
            yield return Shoot(test, camera);
            test.Check(Has(camera.LastScore, ScoreReason.Blurry), "a blurry photo, not " + Describe(camera.LastScore));
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => hand.Count == 3, 1f, "three photos in the hand");
            yield return test.WaitUntil(() => PhotoAlbum.PrintOf(null, hand[2]).IsDeveloped, 3f, "the last photo to develop");
            yield return test.WaitUntil(() => !ScoreFeedback.Current.IsVisible, 5f, "the score to go away");

            // A photo of the sky is the worst of the four, so it is the one that falls.
            Place(me, bigFoot, new Vector3(-1.2f, 0f, 8f));
            yield return test.Wait(0.2f);
            yield return test.LookAt(belly + Vector3.down);
            yield return test.Shot("three-photos");
            yield return test.LookAt(me.transform.position + new Vector3(3f, 14f, -12f));
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye, 1f, "the camera at the eye");
            yield return Shoot(test, camera);
            test.Check(camera.LastScore.Points == 0, "nobody in the photo");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 1, 2f, "a photo on the ground");
            test.Check(hand.Count == 3 && DroppedPhoto.All[0].Photo.Points == 0, "the worst photo to fall");
            yield return test.WaitUntil(() => !ScoreFeedback.Current.IsVisible, 6f, "the score to go away");

            // Choose the worst one of the hand, and swap it for the one on the ground.
            ulong worst = Enumerable.Range(0, 3).Select(i => hand[i]).OrderBy(one => one.Points).First().Id;
            test.Bot.Press(BotButton.Photos);
            yield return test.WaitUntil(() => hand.IsLooking, 0.5f, "to look at the photos");
            test.Check(hand[hand.Chosen].Id == worst, "to start with the worst photo");
            yield return test.Wait(0.5f);
            test.Check(hand.IsLooking, "to go on looking while the button is down");
            yield return test.Shot("looking");
            yield return test.LookAt(DroppedPhoto.All[0].transform.position);
            yield return test.WaitUntil(() => hand.InReach != null && Prompt.Current.Action == GameText.Swap, 1f, "the offer to swap");
            yield return test.Wait(0.4f);
            yield return test.Shot("ground");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 1 && DroppedPhoto.All[0].Photo.Id == worst, 1f, "to swap them");
            test.Check(hand.Count == 3 && hand.IndexOf(worst) < 0, "the other photo in the hand");

            // Throw another one on purpose, a little to the front.
            test.Check(hand.IsLooking, "to still look at the photos");
            yield return test.Bot.Tap(BotButton.Next);
            ulong chosen = hand[hand.Chosen].Id;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => hand.Count == 2 && hand.IndexOf(chosen) < 0, 1f, "to drop the chosen one");
            test.Check(DroppedPhoto.All.Count == 2, "two photos on the ground");
            DroppedPhoto thrown = DroppedPhoto.Find(chosen);
            yield return test.WaitUntil(() => thrown.Flown > 0.3f, 1f, "it to fly");
            test.Check(thrown.IsFalling && Vector3.Angle(thrown.Facing, Vector3.up) < 20f, "a photo that flies face up");
            yield return test.Shot("thrown");
            yield return test.WaitUntil(() => !thrown.IsFalling, 1f, "it to land");
            Vector3 away = thrown.transform.position - me.transform.position;
            away.y = 0f;
            test.Check(away.magnitude is > 1.2f and < 2.4f && Vector3.Angle(away, me.transform.forward) < 25f, "it to land a step ahead, not " + away.magnitude + " m away");
            test.Bot.Release(BotButton.Photos);
            yield return test.WaitUntil(() => !hand.IsLooking, 0.5f, "to put the photos back");

            // Half of him out of the photo. It must cost points, and show it.
            Place(me, bigFoot, new Vector3(1.6f, 0f, 6.4f));
            yield return test.Wait(0.3f);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.LookAt(OffCenter(belly, 25f));
            yield return test.Wait(0.3f);
            yield return Shoot(test, camera);
            test.Check(camera.LastScore.Lines.Any(one => one.Multiplier < 1f), "a penalty, not " + Describe(camera.LastScore));
            yield return test.WaitUntil(() => ScoreFeedback.Current.IsComplete, 4f, "the whole score");
            yield return test.Wait(1.2f);
            yield return test.Shot("cut-off");
        }

        static IEnumerator Shoot(PlaytestRunner test, CameraInHand camera)
        {
            PhotoScore before = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != before, 0.5f, "a photo");
        }

        static bool Has(PhotoScore score, ScoreReason reason) => score.Lines.Any(one => one.Reason == reason);

        static string Describe(PhotoScore score) =>
            score.Points + " points: " + string.Join(", ", score.Lines.Select(one => one.Reason + " x" + one.Multiplier));

        // A point that many degrees to the side of another.
        static Vector3 OffCenter(Vector3 point, float degrees)
        {
            Vector3 eye = Camera.main.transform.position;
            return eye + Quaternion.Euler(0f, degrees, 0f) * (point - eye);
        }

        static void Place(Photographer who, Transform bigFoot, Vector3 from)
        {
            Vector3 place = bigFoot.TransformPoint(from) + 2f * Vector3.up;
            if (Physics.Raycast(place, Vector3.down, out RaycastHit hit, 10f, 1 << Layers.World))
            {
                place = hit.point;
            }

            var controller = who.GetComponent<CharacterController>();
            controller.enabled = false;
            who.GetComponent<NetworkTransform>().Teleport(place + 0.05f * Vector3.up, who.transform.rotation, Vector3.one);
            controller.enabled = true;
        }
    }
}
