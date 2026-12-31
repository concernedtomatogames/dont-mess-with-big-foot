using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Everyone waits behind a pit until Bigfoot runs after them. He falls in, they take a photo of him, and he walks out by the
    /// ramp.
    /// </summary>
    public sealed class PitScenario : Scenario
    {
        const float HisDistance = 9f;
        // From here they see its floor.
        const float TheirDistance = 4.8f;

        public override float TimeLimit => 110f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "Bigfoot");
            BigFoot him = BigFoot.Current;
            Photographer me = Photographer.Local;
            test.Check(FindStage(out Pit pit, out Vector3 way), "a pit with room on both sides. Use Tools > Big Foot > Rebuild Routine In Scene");
            Vector3 side = Vector3.Cross(Vector3.up, way);
            Place(me, OnGround(pit.Bottom + way * TheirDistance + side * (0.9f * me.Slot)));
            yield return test.LookAt(pit.Bottom + Vector3.up * 2f);
            yield return test.WaitUntilSmooth();
            yield return test.WaitUntil(() => Photographer.All.All(one => Vector3.Distance(one.transform.position, pit.Bottom) < 9f), 10f, "everyone behind the pit");
            if (test.Player == 0)
            {
                him.HoldsFire = true;
                him.PutAt(OnGround(pit.Bottom - way * HisDistance), Quaternion.LookRotation(way).eulerAngles.y);
                him.MakePuppet(false);
            }

            yield return test.WaitUntil(() => him.State == BigFootState.Chase, 20f, "him to run after someone");
            yield return test.WaitUntil(() => him.State == BigFootState.InPit, 6f, "him to fall in");
            yield return test.WaitUntil(() => him.Since > 1f, 3f, "him to land");
            Vector3 off = him.transform.position - pit.Bottom;
            test.Check(new Vector2(off.x, off.z).magnitude < 1.5f && Mathf.Abs(off.y) < 0.8f, "him on the floor of the pit, not " + off + " from it");
            test.Check(him.Target == null, "him to forget about them");
            if (test.Player == 0)
            {
                him.Life.MindsNobody = true;
            }

            var camera = me.GetComponent<CameraInHand>();
            yield return test.LookAt(him.transform.position + 0.6f * Vector3.up);
            yield return test.Shot("in-the-pit");
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.WaitUntil(() => him.Since > BigFootTricks.Slip + 0.4f, 4f, "him to stand up");
            yield return test.LookAt(him.transform.position + 1.6f * Vector3.up);
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != null, 0.5f, "a photo");
            test.Check(camera.LastScore.Base > 0 && camera.LastScore.Activity == BigFootActivity.InPit,
                "a photo of him in the pit, not " + camera.LastScore.Activity + " with " + camera.LastScore.Base + " points");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => him.State != BigFootState.InPit, 6f, "him to look for the way out");
            yield return test.WaitUntil(() => him.transform.position.y > pit.Bottom.y + 1.6f, 40f, "him to walk out");
            Vector3 out_ = pit.transform.InverseTransformPoint(him.transform.position);
            test.Check(out_.z > pit.Radius, "him to come out by the ramp, not at " + out_);
            test.Check(Photographer.All.All(one => one.Stun.Hits == 0), "nobody hit");
        }

        /// <summary>A pit without a tree between both sides, across its ramp. It is the same on every computer.</summary>
        static bool FindStage(out Pit pit, out Vector3 way)
        {
            foreach (Pit one in Pit.All.OrderBy(one => one.Bottom.x))
            {
                foreach (Vector3 across in new[] { one.transform.right, -one.transform.right })
                {
                    Vector3 him = OnGround(one.Bottom - across * HisDistance);
                    Vector3 them = OnGround(one.Bottom + across * TheirDistance);
                    if (!Physics.CheckSphere(him + 1.8f * Vector3.up, 1.1f, Layers.BlocksSight) && !Physics.CheckSphere(them + 1.3f * Vector3.up, 0.8f, Layers.BlocksSight)
                        && !Physics.SphereCast(him + 2f * Vector3.up, 0.8f, (them - him).normalized, out _, Vector3.Distance(him, them), Layers.BlocksSight))
                    {
                        (pit, way) = (one, across);
                        return true;
                    }
                }
            }

            (pit, way) = (null, Vector3.forward);
            return false;
        }

        static Vector3 OnGround(Vector3 place) =>
            Physics.Raycast(place + 12f * Vector3.up, Vector3.down, out RaycastHit hit, 30f, 1 << Layers.World, QueryTriggerInteraction.Ignore) ? hit.point : place;

        static void Place(Photographer who, Vector3 place)
        {
            var controller = who.GetComponent<CharacterController>();
            controller.enabled = false;
            who.GetComponent<NetworkTransform>().Teleport(place + 0.05f * Vector3.up, who.transform.rotation, Vector3.one);
            controller.enabled = true;
        }
    }
}
