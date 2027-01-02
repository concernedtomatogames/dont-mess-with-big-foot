using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The second player leaves. While they are away, the host banks a photo, takes two more and drops one. When they
    /// come back, they must see them all, with their images, and the same meter. Bigfoot also leaves a puddle of sticky yogurt.
    /// </summary>
    public sealed class LatePhotosScenario : Scenario
    {
        public override float TimeLimit => 90f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            test.Check(test.Players == 2, "two players");
            yield return test.WaitForEveryone();
            var session = Object.FindAnyObjectByType<Session>();
            if (test.Player == 0)
            {
                yield return Host(test);
            }
            else
            {
                yield return test.Wait(2f);
                session.Leave();
                yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 5f, "to be out");
                // The host may take ten seconds to notice, if the goodbye gets lost.
                yield return test.Wait(17f);
                LaunchOptions options = LaunchOptions.Current;
                test.Check(session.Join(options.Get("join", "127.0.0.1"), (ushort)options.GetInt("port", Session.DefaultPort)), "to join again");
                yield return test.WaitUntil(() => session.State == SessionStatus.Playing && Photographer.All.Count == 2, 15f, "to be back");
            }

            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 1 && Of(0).Count == 1, 5f, "one photo in the hand and one on the ground");
            yield return test.WaitUntil(() => ProofMeter.Current != null && ProofMeter.Current.Count == 1, 5f, "one photo in the van");
            yield return test.WaitUntil(() => Yogurt.AllPuddles.Count == 1, 5f, "the puddle");
            ulong[] photos = { Of(0)[0].Id, DroppedPhoto.All[0].Photo.Id, ProofMeter.Current.Best.Id };
            yield return test.WaitUntil(() => photos.All(PhotoAlbum.Images.ContainsKey), 5f, "every image");
            test.Check(photos.All(one => PictureCheck.ShowsSomething(PhotoAlbum.Images[one])), "something in every photo");
            yield return test.Wait(4f);
        }

        static IEnumerator Host(PlaytestRunner test)
        {
            yield return test.WaitUntil(() => Photographer.All.Count == 1, 15f, "the other player to leave");
            Vector3 start = Photographer.Local.transform.position;
            yield return TakePhotos(test, 1);
            yield return test.GoTo(new Vector2(start.x, -103.6f));
            yield return test.WaitUntil(() => Of(0).CanBank, 1f, "the offer to bank");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => Of(0).Count == 0 && ProofMeter.Current.Count == 1, 1f, "the photo in the van");
            yield return test.GoTo(new Vector2(start.x, start.z));

            yield return TakePhotos(test, 2);
            yield return test.Wait(0.5f);
            test.Bot.Press(BotButton.Photos);
            yield return test.WaitUntil(() => Of(0).IsLooking, 0.5f, "to look at the photos");
            yield return test.Bot.Tap(BotButton.Primary);
            test.Bot.Release(BotButton.Photos);
            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 1, 2f, "a photo on the ground");
            BigFoot bigFoot = BigFoot.Current;
            bigFoot.ThrowAt(bigFoot.transform.position + bigFoot.transform.forward * 7f, YogurtKind.Sticky);
            yield return test.WaitUntil(() => Yogurt.AllPuddles.Count == 1, 4f, "a puddle");
            yield return test.WaitUntil(() => Photographer.All.Count == 2, 25f, "the other player to come back");
        }

        static IEnumerator TakePhotos(PlaytestRunner test, int count)
        {
            var camera = Photographer.Local.GetComponent<CameraInHand>();
            test.Bot.Press(BotButton.RaiseCamera);
            for (int i = 1; i <= count; i++)
            {
                yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 3f, "the lens to open");
                yield return test.Bot.Tap(BotButton.Primary);
                yield return test.WaitUntil(() => Of(0).Count == i, 1f, "a photo in the hand");
            }

            test.Bot.ReleaseEverything();
        }

        static PhotoHand Of(int player) => Photographer.All.First(one => one.Slot == player).GetComponent<PhotoHand>();
    }
}
