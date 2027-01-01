using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The last player talks behind Bigfoot's back, with a made-up volume. He doesn't hear them from far away, and goes to look
    /// when they shout.
    /// </summary>
    public sealed class VoiceScenario : Scenario
    {
        static readonly Vector3 HisPlace = new(-8.2f, 0f, -86f);
        // South of him, 16 m away.
        static readonly Vector3 Speaker = new(-8.2f, 0f, -102f);

        public override float TimeLimit => 100f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            yield return test.WaitUntilSmooth();
            BigFoot bigFoot = BigFoot.Current;
            Photographer me = Photographer.Local;
            bool speaks = test.Player == test.Players - 1;
            if (speaks)
            {
                me.GetComponent<NetworkTransform>().Teleport(Speaker, Quaternion.identity, Vector3.one);
            }

            if (test.Player == 0)
            {
                bigFoot.PutAt(HisPlace, 0f);
                bigFoot.Perform(BigFootState.Wander);
            }

            // One computer may take much longer than the other to run smoothly.
            Photographer speaker = Photographer.All.OrderBy(one => one.Slot).Last();
            yield return test.WaitUntil(() => Vector3.Distance(bigFoot.transform.position, HisPlace) < 2f
                && Vector3.Distance(speaker.transform.position, Speaker) < 2f, 40f, "both of them in their places");
            yield return test.Wait(1.5f);
            var voice = me.GetComponent<PhotographerVoice>();
            if (speaks)
            {
                voice.Fake = VoiceLoudness.Talking;
            }

            if (test.Player == 0)
            {
                bigFoot.MakePuppet(false);
            }

            for (float until = Time.time + 1.5f; Time.time < until;)
            {
                test.Check(bigFoot.State == BigFootState.Wander, "him not to hear a normal voice at 16 m, but he is " + bigFoot.State);
                yield return null;
            }

            if (speaks)
            {
                // The host may have started later. The shout must not reach it while it still checks the normal voice.
                yield return test.Wait(1f);
                voice.Fake = VoiceLoudness.Shouting;
            }

            yield return test.WaitUntil(() => bigFoot.State != BigFootState.Wander, 5f, "him to hear a shout");
            test.Check(bigFoot.State is BigFootState.Suspicious or BigFootState.Notice, "him to look for whoever shouted, not to " + bigFoot.State);
            if (speaks)
            {
                yield return test.Wait(0.5f);
                voice.Fake = 0f;
            }

            yield return test.Wait(1f);
        }
    }
}
