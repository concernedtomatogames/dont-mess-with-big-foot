using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Everyone runs up the path, takes a photo of Bigfoot and shows it. Then the first player drops theirs and the second
    /// one takes it, two of them reach for the same photo, and the host scatters what the second one carries.
    /// </summary>
    public sealed class SharedPhotosScenario : Scenario
    {
        // Up the path, in the open.
        static readonly Vector2[] Route = { new(-1f, -95f), new(-15f, -76f), new(-13f, -60f), new(3f, -46f), new(11f, -31f), new(6f, -17f) };

        public override float TimeLimit => 120f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            test.Check(test.Players > 1, "two players or more");
            yield return test.WaitForEveryone();
            Photographer me = Photographer.Local;
            var camera = me.GetComponent<CameraInHand>();
            var hand = me.GetComponent<PhotoHand>();
            Vector3 bigFoot = BigFootBody.Current.transform.position;

            // One behind the other, so nobody is in the way.
            yield return test.Wait(test.Player * 0.8f);
            foreach (Vector2 place in Route)
            {
                yield return test.GoTo(place, true, 25f);
            }

            var middle = new Vector2(bigFoot.x, bigFoot.z);
            Vector2 spot = middle + new Vector2(-1.1f + test.Player * 2.2f, -7f);
            yield return test.GoTo(spot);
            yield return test.LookAt(bigFoot + 1.5f * Vector3.up);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye, 1f, "the camera at the eye");
            yield return test.Wait(0.4f);
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != null, 0.5f, "a photo");
            test.Check(camera.LastScore.Points > 0, "Bigfoot in the photo");
            test.Bot.ReleaseEverything();

            yield return test.WaitUntil(() => Hands().All(one => one.Count == 1), 20f, "a photo in every hand");
            yield return test.WaitUntil(() => Hands().All(one => PhotoAlbum.Images.ContainsKey(one[0].Id)), 5f, "the image of every photo");
            test.Check(Hands().All(one => PictureCheck.ShowsSomething(PhotoAlbum.Images[one[0].Id])), "something in every photo");
            yield return test.WaitUntil(() => Hands().All(one => one.Prints[0].IsDeveloped), 5f, "every photo to develop");
            yield return test.WaitUntil(() => !ScoreFeedback.Current.IsVisible, 5f, "the score to go away");

            if (test.Player > 1)
            {
                // The rest is between the first two.
                yield return test.SharedShot("photos");
                yield return test.WaitUntil(() => DroppedPhoto.All.Count == 2, 40f, "the photos on the ground");
                yield break;
            }

            // Face to face.
            PhotoHand other = Of(1 - test.Player);
            yield return test.LookAt(other.transform.position + 1.15f * Vector3.up);
            yield return test.Wait(1.5f);
            yield return test.SharedShot("photos");
            test.Bot.Press(BotButton.Crouch);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.Wait(0.8f);
            yield return test.SharedShot("aiming");
            test.Bot.ReleaseEverything();
            yield return test.Wait(0.5f);

            ulong first = Of(0)[0].Id;
            if (test.Player == 0)
            {
                test.Bot.Press(BotButton.Photos);
                yield return test.WaitUntil(() => hand.IsLooking, 0.5f, "to look at the photos");
                yield return test.Bot.Tap(BotButton.Primary);
                test.Bot.Release(BotButton.Photos);
            }

            yield return test.WaitUntil(() => Of(0).Count == 0 && DroppedPhoto.Find(first) != null, 5f, "the first photo on the ground");
            yield return test.Wait(1f);
            if (test.Player == 1)
            {
                yield return PickUp(test, hand, first);
            }

            yield return test.WaitUntil(() => Of(1).Count == 2 && DroppedPhoto.All.Count == 0, 10f, "the second player with both");
            yield return test.Wait(1f);

            // The same photo for two. Whoever is late gets nothing, and nobody loses anything.
            if (test.Player == 1)
            {
                test.Bot.Press(BotButton.Photos);
                yield return test.WaitUntil(() => hand.IsLooking, 0.5f, "to look at the photos");
                yield return test.Bot.Tap(BotButton.Primary);
                test.Bot.Release(BotButton.Photos);
            }

            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 1, 5f, "a photo for two");
            ulong wanted = DroppedPhoto.All[0].Photo.Id;
            yield return test.Wait(1f);
            yield return PickUp(test, hand, wanted);
            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 0 && Of(0).Count + Of(1).Count == 2, 6f, "only one of them with it");
            test.Check((Of(0).IndexOf(wanted) >= 0) != (Of(1).IndexOf(wanted) >= 0), "the photo in one hand only");
            yield return test.Wait(1.5f);

            if (NetworkManager.Singleton.IsHost)
            {
                Of(0).ScatterAll();
                Of(1).ScatterAll();
            }

            yield return test.WaitUntil(() => DroppedPhoto.All.Count == 2 && Hands().Take(2).All(one => one.Count == 0), 5f, "every photo on the ground");
            yield return test.Wait(1.5f);
        }

        static IEnumerator PickUp(PlaytestRunner test, PhotoHand hand, ulong id)
        {
            Transform me = hand.transform;
            DroppedPhoto photo = DroppedPhoto.Find(id);
            Vector3 way = photo.transform.position - me.position;
            way.y = 0f;
            if (way.magnitude > 1.7f)
            {
                Vector3 near = photo.transform.position - way.normalized * 1.3f;
                yield return test.GoTo(new Vector2(near.x, near.z));
            }

            // The other player may take it at any moment.
            if (DroppedPhoto.Find(id) != null)
            {
                yield return test.LookAt(photo.transform.position);
            }

            for (float limit = Time.time + 2f; DroppedPhoto.Find(id) != null && Time.time < limit;)
            {
                yield return test.Bot.Tap(BotButton.Interact);
                yield return test.Wait(0.2f);
            }
        }

        static PhotoHand[] Hands() => Photographer.All.OrderBy(one => one.Slot).Select(one => one.GetComponent<PhotoHand>()).ToArray();

        static PhotoHand Of(int player) => Photographer.All.First(one => one.Slot == player).GetComponent<PhotoHand>();
    }
}
