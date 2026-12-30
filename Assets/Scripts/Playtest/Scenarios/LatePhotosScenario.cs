using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The second player leaves. While they are away, the host takes two photos and drops one. When they come back, they
    /// must see both, with their images.
    /// </summary>
    public sealed class LatePhotosScenario : Scenario
    {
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
            ulong[] photos = { Of(0)[0].Id, DroppedPhoto.All[0].Photo.Id };
            yield return test.WaitUntil(() => photos.All(PhotoAlbum.Images.ContainsKey), 5f, "both images");
            test.Check(photos.All(one => PictureCheck.ShowsSomething(PhotoAlbum.Images[one])), "something in both photos");
            yield return test.Wait(4f);
        }

        static IEnumerator Host(PlaytestRunner test)
        {
            yield return test.WaitUntil(() => Photographer.All.Count == 1, 15f, "the other player to leave");
            var camera = Photographer.Local.GetComponent<CameraInHand>();
            test.Bot.Press(BotButton.RaiseCamera);
            for (int i = 1; i <= 2; i++)
            {
                yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 3f, "the lens to open");
                yield return test.Bot.Tap(BotButton.Primary);
                yield return test.WaitUntil(() => Of(0).Count == i, 1f, "a photo in the hand");
            }

            test.Bot.ReleaseEverything();
            yield return test.Wait(0.5f);
            yield return test.Bot.Tap(BotButton.Photos);
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 1, 2f, "a photo on the ground");
            yield return test.WaitUntil(() => Photographer.All.Count == 2, 25f, "the other player to come back");
        }

        static PhotoHand Of(int player) => Photographer.All.First(one => one.Slot == player).GetComponent<PhotoHand>();
    }
}
