using System.Collections;
using System.Collections.Generic;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Someone takes a photo behind Bigfoot's back and runs up the path: first straight, and then from side to side. Writes
    /// down how the chase goes, to tune how scary he is.
    /// </summary>
    public sealed class ChaseScenario : Scenario
    {
        const float Longest = 22f;

        // Up the path, from the van past the lake.
        static readonly Vector2[] Escape = { new(-15f, -76f), new(3f, -46f), new(8f, -32f), new(8.5f, -17f), new(1f, -3f) };
        static readonly Vector3 HisPlace = new(-8.2f, 0f, -86f);

        public override float TimeLimit => 100f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            yield return test.Wait(2f);
            yield return Flee(test, "straight", 0f);
            yield return Flee(test, "weaving", 0.75f);
        }

        static IEnumerator Flee(PlaytestRunner test, string how, float side)
        {
            BigFoot bigFoot = BigFoot.Current;
            Photographer me = Photographer.Local;
            bigFoot.MakePuppet(true);
            bigFoot.PutAt(HisPlace, 145f);
            bigFoot.Perform(BigFootState.Wander);
            Place(me, Escape[0]);
            yield return test.Wait(0.5f);
            yield return test.LookAt(bigFoot.transform.position + Vector3.up * 1.5f);
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => me.GetComponent<CameraInHand>().IsAtTheEye, 1f, "the camera at the eye");
            yield return test.Wait(0.3f);

            int hits = me.Stun.Hits;
            bigFoot.MakePuppet(false);
            yield return test.Bot.Tap(BotButton.Primary);
            test.Bot.ReleaseEverything();
            float start = Time.time;
            var story = new List<string>();
            var state = BigFootState.Wander;
            int throws = 0;
            int next = 1;
            Vector3 before = me.transform.position;
            float stuck = 0f;
            float Seconds() => Time.time - start;
            float Distance() => Vector3.Distance(me.transform.position, bigFoot.transform.position);
            test.Bot.Press(BotButton.Sprint);
            while (Seconds() < Longest && me.Stun.Hits == hits && next < Escape.Length)
            {
                if (state != bigFoot.State)
                {
                    state = bigFoot.State;
                    throws += state == BigFootState.Throw ? 1 : 0;
                    story.Add(System.FormattableString.Invariant($"{state} at {Seconds():0.0} s, {Distance():0} m away"));
                }

                Vector3 at = me.transform.position;
                Vector2 left = Escape[next] - new Vector2(at.x, at.z);
                if (left.magnitude < 2.5f)
                {
                    next++;
                    continue;
                }

                stuck = Vector3.Distance(at, before) < 1.5f * Time.deltaTime ? stuck + Time.deltaTime : 0f;
                before = at;
                float turn = test.TurnTo(new Vector3(Escape[next].x, Camera.main.transform.position.y, Escape[next].y));
                float dodge = Mathf.Repeat(Seconds(), 1.4f) < 0.7f ? side : -side;
                test.Bot.Move(Mathf.Abs(turn) > 60f ? Vector2.zero : new Vector2(stuck > 0.3f ? 1f : dodge, 1f).normalized);
                yield return null;
            }

            test.Bot.ReleaseEverything();
            bool hit = me.Stun.Hits > hits;
            Debug.Log("Playtest: chase, " + how + ": " + string.Join("; ", story)
                + System.FormattableString.Invariant($". {(hit ? "Hit" : "Got away")} after {Seconds():0.0} s and {throws} throws, {Distance():0} m away"));
            test.Check(story.Exists(one => one.StartsWith("Suspicious") || one.StartsWith("Notice")), "him to hear the photo");
            test.Check(throws > 0, "him to throw something, but he did: " + string.Join("; ", story));
            yield return test.WaitUntil(() => !me.Stun.IsStunned, 5f, "to stand up");
            yield return test.WaitUntil(() => bigFoot.State != BigFootState.Celebrate, 6f, "the end of the celebration");
            if (me.Stun.HasYogurtOnLens)
            {
                yield return test.Bot.Tap(BotButton.WipeLens);
            }

            yield return test.WaitUntil(() => me.Stun.CanBeHit, 6f, "the end of the protection");
        }

        static void Place(Photographer who, Vector2 place)
        {
            var above = new Vector3(place.x, 60f, place.y);
            Physics.Raycast(above, Vector3.down, out RaycastHit hit, 100f, 1 << Layers.World);
            var controller = who.GetComponent<CharacterController>();
            controller.enabled = false;
            who.GetComponent<NetworkTransform>().Teleport(hit.point + 0.05f * Vector3.up, who.transform.rotation, Vector3.one);
            controller.enabled = true;
        }
    }
}
