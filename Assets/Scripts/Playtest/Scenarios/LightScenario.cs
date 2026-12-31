using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The light of a photo: too dark at night, good with the flash, too far for it, the sun in the lens and the glare of a
    /// window. With two players, one takes the photos and the other sees the flash. At the end Bigfoot goes to the flash.
    /// </summary>
    public sealed class LightScenario : Scenario
    {
        // With nothing between him and the photographer, neither from near nor from far away.
        static Vector3 stage;

        public override float TimeLimit => 100f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && MatchClock.Current != null, 10f, "Bigfoot and the clock");
            // The runner sets the clock as soon as it sees it, and this scenario after that.
            yield return test.WaitUntilSmooth();
            BigFoot bigFoot = BigFoot.Current;
            Photographer me = Photographer.Local;
            stage = FindStage();
            var camera = me.GetComponent<CameraInHand>();
            var flash = me.GetComponent<CameraFlash>();
            Photographer host = Photographer.All.First(one => one.Slot == 0);
            var hostFlash = host.GetComponent<CameraFlash>();
            if (test.Player == 0)
            {
                bigFoot.PutAt(stage, 180f);
                MatchClock.Current.Set(23f, 0f);
            }

            yield return test.WaitUntil(() => PhotoLight.IsNight && Vector3.Distance(bigFoot.transform.position, stage) < 2f, 5f, "Bigfoot at night");
            if (test.Player > 0)
            {
                // Next to the photographer, to see the flash and Bigfoot.
                PutAt(me, stage + new Vector3(5f + test.Player, 0f, -9f));
                yield return test.Wait(0.5f);
                yield return test.LookAt(stage + 1.5f * Vector3.up);
                yield return test.WaitUntil(() => hostFlash.IsOn, 20f, "the light on the camera of the first player");
                yield return test.WaitUntil(() => hostFlash.IsFiring, 20f, "the flash of the first player");
                yield return test.WaitUntil(() => bigFoot.State != BigFootState.Wander, 75f, "Bigfoot to go and look");
                yield return test.Wait(1f);
                yield break;
            }

            PutAt(me, stage + new Vector3(0f, 0f, -8f));
            yield return test.Wait(1f);
            yield return Aim(test, camera, bigFoot);
            yield return Shoot(test, camera);
            test.Check(camera.LastScore.Has(ScoreReason.TooDark), "a dark photo without the flash");
            yield return test.Wait(1f);
            yield return test.Shot("dark");

            yield return test.Bot.Tap(BotButton.Flash);
            yield return test.WaitUntil(() => flash.IsOn, 0.5f, "the flash on");
            yield return test.Wait(0.3f);
            yield return Aim(test, camera, bigFoot);
            yield return Shoot(test, camera);
            test.Check(!camera.LastScore.Has(ScoreReason.TooDark) && camera.LastScore.Points > 0, "a good photo with the flash");
            var hand = me.GetComponent<PhotoHand>();
            yield return test.WaitUntil(() => hand.Count == 2 && PhotoAlbum.PrintOf(null, hand[1]).IsDeveloped, 4f, "the photo to develop");
            yield return test.Shot("flash");
            test.Check(hand[1].IsNight, "a photo that remembers the night");
            test.Bot.ReleaseEverything();
            yield return test.Wait(0.6f);
            yield return test.Shot("lamp");

            PutAt(me, stage + new Vector3(0f, 0f, -17f));
            yield return test.Wait(0.5f);
            yield return Aim(test, camera, bigFoot);
            yield return Shoot(test, camera);
            test.Check(camera.LastScore.Has(ScoreReason.TooDark), "a dark photo from too far for the flash");
            test.Bot.ReleaseEverything();
            yield return test.Bot.Tap(BotButton.Flash);
            yield return test.WaitUntil(() => !flash.IsOn, 0.5f, "the flash off");

            // The flash calls him from further than his ears reach.
            bigFoot.PutAt(stage + new Vector3(0f, 0f, 24f), 0f);
            PutAt(me, stage + new Vector3(0f, 0f, -9f));
            bigFoot.MakePuppet(false);
            bigFoot.Perform(BigFootState.Wander);
            yield return test.Wait(0.5f);
            yield return test.Bot.Tap(BotButton.Flash);
            yield return test.WaitUntil(() => flash.IsOn, 0.5f, "the flash on");
            test.Check(Vector3.Distance(me.transform.position, bigFoot.transform.position) > Noises.Shutter + 2f, "to be too far for his ears");
            yield return Aim(test, camera, bigFoot);
            yield return Shoot(test, camera);
            yield return test.WaitUntil(() => bigFoot.State != BigFootState.Wander, 2f, "him to go and look at the flash");
            test.Bot.ReleaseEverything();
            bigFoot.MakePuppet(true);
            yield return test.Bot.Tap(BotButton.Flash);
            yield return test.WaitUntil(() => !flash.IsOn, 0.5f, "the flash off again");
            // The others leave when they have seen it.
            yield return test.Wait(2f);

            // In the morning the sun is low.
            MatchClock.Current.Set(8f, 0f);
            yield return test.WaitUntil(() => !PhotoLight.IsNight, 1f, "the morning");
            yield return FaceTheSun(test, camera);
            yield return test.Wait(0.4f);
            yield return test.Shot("sun");
            yield return Shoot(test, camera);
            test.Check(camera.LastScore.Points == 0 && PhotoLight.TryFindSun(Camera.main, out _), "the sun in the photo");
            test.Bot.ReleaseEverything();

            // Bigfoot is at home, and the camera outside of his window.
            Transform window = GameObject.Find("/World").GetComponentsInChildren<Collider>().First(one => one.name == "Window").transform;
            Vector3 outside = window.position - bigFoot.transform.position;
            Vector3 home = window.parent.position;
            Vector3 away = Vector3.ProjectOnPlane(window.position - home, Vector3.up).normalized;
            // On the floor. He would climb to the roof, which is as near to the window.
            bigFoot.PutAt(window.position - away * 2.5f - 1.67f * Vector3.up, Quaternion.LookRotation(away).eulerAngles.y);
            PutAt(me, window.position + away * 3.2f);
            yield return test.Wait(1f);
            yield return Aim(test, camera, bigFoot, 2.1f);
            yield return Shoot(test, camera);
            yield return test.Shot("window");
            test.Check(camera.LastScore.Has(ScoreReason.WindowGlare), "glare on a photo through the window, not "
                + string.Join(", ", camera.LastScore.Lines.Select(one => one.Reason)) + ", " + outside.magnitude + " m away before. "
                + BigFootBody.Current.WhatHidesHim(Camera.main));
            yield return test.Wait(0.8f);
            test.Bot.ReleaseEverything();
        }

        static Vector3 FindStage()
        {
            for (int i = 0; i < 200; i++)
            {
                var place = new Vector3(-20f + i % 10 * 3f, 0f, -80f + i / 10 * 2f);
                if (IsOpen(place, new Vector3(0f, 0f, -18f)) && IsOpen(place, new Vector3(6f, 0f, -9f)) && IsOpen(place, new Vector3(1.5f, 0f, -9f)))
                {
                    return place;
                }
            }

            throw new System.InvalidOperationException("There is no open place for the photos");
        }

        static bool IsOpen(Vector3 place, Vector3 way)
        {
            Vector3 from = OnGround(place) + 0.7f * Vector3.up;
            Vector3 to = OnGround(place + way) + 0.9f * Vector3.up;
            return !Physics.SphereCast(from, 0.5f, to - from, out _, Vector3.Distance(from, to), Layers.BlocksSight, QueryTriggerInteraction.Collide);
        }

        static Vector3 OnGround(Vector3 place) =>
            Physics.Raycast(place + 3f * Vector3.up, Vector3.down, out RaycastHit hit, 12f, 1 << Layers.World) ? hit.point : place;

        static IEnumerator Aim(PlaytestRunner test, CameraInHand camera, BigFoot bigFoot, float height = 1.5f)
        {
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.LookAt(bigFoot.transform.position + height * Vector3.up);
        }

        static IEnumerator Shoot(PlaytestRunner test, CameraInHand camera)
        {
            PhotoScore before = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != before, 0.5f, "a photo");
        }

        /// <summary>From somewhere without a tree in front.</summary>
        static IEnumerator FaceTheSun(PlaytestRunner test, CameraInHand camera)
        {
            // It may still be the moon in this frame.
            yield return test.Wait(0.5f);
            Vector3 sun = -DayLight.Current.transform.forward;
            for (int i = 0; i < 24; i++)
            {
                Vector3 place = stage + new Vector3(i % 6 * 3f - 7f, 0f, i / 6 * -4f);
                if (Physics.Raycast(place + 1.6f * Vector3.up, sun, 200f, Layers.BlocksSight, QueryTriggerInteraction.Collide))
                {
                    continue;
                }

                PutAt(Photographer.Local, place);
                yield return test.Wait(0.3f);
                test.Bot.Press(BotButton.RaiseCamera);
                yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
                yield return test.LookAt(Camera.main.transform.position + Quaternion.Euler(0f, 9f, 0f) * sun * 100f);
                yield return test.WaitUntil(() => PhotoLight.TryFindSun(Camera.main, out _), 1f, "the sun in the view");
                yield break;
            }

            test.Check(false, "a place from where the sun shows");
        }

        static void PutAt(Photographer who, Vector3 place)
        {
            if (Physics.Raycast(place + 3f * Vector3.up, Vector3.down, out RaycastHit hit, 12f, 1 << Layers.World))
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
