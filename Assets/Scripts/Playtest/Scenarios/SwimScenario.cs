using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Someone with a photo walks into the lake, or into the river. It throws them back to the shore, dizzy and without their photo, which waits
    /// for them on dry ground. It isn't a yogurt hit, and their lens stays clean. Then the host goes in too, so the others also
    /// check how someone else flies.
    /// </summary>
    public sealed class SwimScenario : Scenario
    {
        // Seen from the middle of the lake.
        static readonly Vector3 LakeShore = new(-3f, 0f, -17.5f);
        // On the bank of the river, near where somebody reported the wall that was there before.
        static readonly Vector3 RiverBank = new(133f, 0f, -31f);

        readonly bool inTheRiver;

        public SwimScenario(bool inTheRiver) => this.inTheRiver = inTheRiver;

        public override float TimeLimit => 100f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            Water water = inTheRiver ? Object.FindAnyObjectByType<River>() : Lake.Current;
            test.Check(water != null, "water");
            Photographer swimmer = Photographer.All.OrderBy(one => one.Slot).Last();
            bool isMe = swimmer == Photographer.Local;
            var hand = swimmer.GetComponent<PhotoHand>();
            // The way in, and a place in the water that they walk to.
            Vector3 way = inTheRiver ? Vector3.right : Vector3.forward;
            Vector3 middle = inTheRiver ? RiverBank + 20f * way : water.transform.position;
            Vector3 start = inTheRiver ? RiverBank : middle + LakeShore;
            // The others watch from the side.
            Vector3 place = start + (isMe ? Vector3.zero : (4f + 1.5f * Photographer.Local.Slot) * Vector3.Cross(way, Vector3.up) - way);
            test.Check(Physics.Raycast(place + Vector3.up * 4f, Vector3.down, out RaycastHit ground, 10f, 1 << Layers.World, QueryTriggerInteraction.Ignore),
                "ground at the water");
            Place(Photographer.Local, ground.point);
            yield return test.Wait(1.5f);
            if (isMe)
            {
                yield return test.LookAt(middle + Vector3.up * 2f);
                var camera = swimmer.GetComponent<CameraInHand>();
                test.Bot.Press(BotButton.RaiseCamera);
                yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 3f, "the camera at the eye");
                yield return test.Bot.Tap(BotButton.Primary);
                yield return test.WaitUntil(() => camera.LastScore != null, 0.5f, "a photo");
                test.Bot.ReleaseEverything();
            }

            yield return test.WaitUntil(() => hand.Count == 1, 25f, "a photo in the hand");
            if (!isMe)
            {
                yield return test.LookAt(start + 5f * way + Vector3.up);
            }

            yield return test.WaitUntilSmooth();
            if (isMe)
            {
                yield return test.LookAt(new Vector3(middle.x, swimmer.transform.position.y + 1.6f, middle.z));
                test.Bot.Move(Vector2.up);
            }

            yield return test.WaitUntil(() => swimmer != null && swimmer.Stun.IsStunned, 15f, "the water to throw them out");
            test.Bot.Move(Vector2.zero);
            test.Check(swimmer.Stun.Swims == 1 && swimmer.Stun.Hits == 0, "a fall into the water and no yogurt");
            yield return test.WaitUntil(() => swimmer.Stun.Since > 0.45f, 3f, "them to fly");
            yield return test.Shot("thrown-out");
            yield return test.WaitUntil(() => swimmer.Stun.Since > 2f, 3f, "them to land");
            yield return test.Shot("on-the-shore");
            yield return test.WaitUntil(() => !swimmer.Stun.IsStunned, 4f, "them to stand up");
            test.Check(!water.IsIn(swimmer.transform.position) && water.OutOfWater(swimmer.transform.position) == swimmer.transform.position, "them on dry ground");
            test.Check(!swimmer.Stun.HasYogurtOnLens, "a clean lens");
            test.Check(hand.Count == 0 && DroppedPhoto.All.Count == 1, "the photo on the ground");
            Vector3 photo = DroppedPhoto.All[0].transform.position;
            test.Check(photo.y > water.Level, "the photo out of the water, not " + (water.Level - photo.y) + " m deep");
            test.Check(Vector3.Distance(photo, swimmer.transform.position) < 5f, "the photo near them");
            yield return test.Wait(1f);
            test.Check(swimmer.Stun.Swims == 1, "to stay out of the water");
            if (isMe)
            {
                yield return test.LookAt(photo);
                yield return test.Wait(0.5f);
                yield return test.Shot("photo");
            }

            if (test.Players == 1)
            {
                yield break;
            }

            Photographer host = Photographer.All.OrderBy(one => one.Slot).First();
            Vector3 before = host.transform.position;
            if (host == Photographer.Local)
            {
                yield return test.LookAt(new Vector3(middle.x, before.y + 1.6f, middle.z));
                test.Bot.Move(Vector2.up);
            }
            else
            {
                yield return test.LookAt(before + Vector3.up);
            }

            yield return test.WaitUntil(() => host != null && host.Stun.IsStunned, 20f, "the water to throw the host out");
            test.Bot.Move(Vector2.zero);
            yield return test.WaitUntil(() => !host.Stun.IsStunned, 5f, "the host to stand up");
            test.Check(!water.IsIn(host.transform.position), "the host on dry ground");
            yield return test.Wait(1f);
            test.Check(Photographer.All.All(one => one.Stun.Hits == 0 && one.Stun.Swims == (one == host || one == swimmer ? 1 : 0)), "one dip each");
        }

        static void Place(Photographer who, Vector3 feet)
        {
            var controller = who.GetComponent<CharacterController>();
            controller.enabled = false;
            who.GetComponent<NetworkTransform>().Teleport(feet + 0.05f * Vector3.up, who.transform.rotation, Vector3.one);
            controller.enabled = true;
        }
    }
}
