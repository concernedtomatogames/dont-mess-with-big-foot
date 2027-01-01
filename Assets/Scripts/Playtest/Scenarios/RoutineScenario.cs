using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot does each thing of his routine at its hour, and everyone sees it and takes a photo of it. The last player turns on
    /// his TV, which brings him to the couch, and after a noise he goes back to his show.
    /// </summary>
    public sealed class RoutineScenario : Scenario
    {
        // Long enough for the slowest player to take a photo.
        const float Lasts = 45f;

        public override float TimeLimit => 200f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && MatchClock.Current != null && Television.Current != null, 10f, "Bigfoot and his TV");
            yield return test.WaitUntilSmooth();
            BigFoot him = BigFoot.Current;
            if (test.Player == 0)
            {
                him.Life.MindsNobody = true;
                him.MakePuppet(false);
            }

            RoutineSpot couch = RoutineSpot.Nearest(BigFootState.WatchingTv, him.transform.position);
            test.Check(couch != null, "the places of his routine in the scene. Use Tools > Big Foot > Rebuild Routine In Scene");
            RoutineSpot garden = RoutineSpot.Nearest(BigFootState.Watering, couch.transform.position);
            RoutineSpot machine = RoutineSpot.Nearest(BigFootState.MakingYogurt, couch.transform.position);
            RoutineSpot shore = RoutineSpot.Nearest(BigFootState.Dancing, couch.transform.position);
            RoutineSpot tree = RoutineSpot.All.Where(one => one.Activity == BigFootState.Sleeping)
                .OrderByDescending(one => Vector3.Distance(one.transform.position, couch.transform.position)).First();

            yield return Do(test, him, garden, 9f, new Vector3(3.9f, 0f, -0.2f));
            yield return Do(test, him, machine, 10f, new Vector3(2.1f, 0f, -1.9f));
            yield return Lure(test, him);
            yield return Photograph(test, him, couch, new Vector3(0.6f, 0f, 2.7f), 1.2f);
            yield return Interrupt(test, him);
            yield return Do(test, him, shore, 18f, new Vector3(2.4f, 0f, 3.2f));
            test.Check(!Television.Current.IsOn, "his TV off after he left");
            yield return Do(test, him, tree, 13f, new Vector3(1.2f, 0f, 3.2f));
        }

        /// <summary>The host brings him close to the place, and he does the rest.</summary>
        static IEnumerator Do(PlaytestRunner test, BigFoot him, RoutineSpot spot, float hour, Vector3 from)
        {
            BigFootState activity = spot.Activity;
            if (test.Player == 0)
            {
                MatchClock.Current.Set(hour, 0f);
                him.PutAt(spot.transform.TransformPoint(new Vector3(0f, 0f, spot.Seat != null ? 1.4f : -1.1f)), spot.transform.eulerAngles.y + 90f);
                him.Life.GoDo(activity, Lasts);
            }

            yield return Photograph(test, him, spot, from, activity == BigFootState.Sleeping ? 0.9f : 1.5f);
        }

        /// <param name="from">Where the photographer stands, from the place where he starts.</param>
        /// <param name="shot">The name of the screenshot, or null for the one of what he does.</param>
        internal static IEnumerator Photograph(PlaytestRunner test, BigFoot him, RoutineSpot spot, Vector3 from, float height, string shot = null)
        {
            BigFootState activity = spot.Activity;
            Photographer me = Photographer.Local;
            var camera = me.GetComponent<CameraInHand>();
            yield return test.WaitUntil(() => him.State == activity, 25f, "him to start " + activity);
            // Everyone has their own place.
            PutAt(me, spot.transform.TransformPoint(from + new Vector3(-1.1f * me.Slot, 0f, 0f)));
            // He may still be sitting down.
            yield return test.WaitUntil(() => him.Since > 1.5f, 5f, "him to be busy with " + activity);
            Vector3 place = spot.Seat != null ? spot.Seat.position : spot.transform.position;
            Vector3 off = him.transform.position - place;
            off.y = 0f;
            test.Check(off.magnitude < 0.6f, "him in his place, not " + off.magnitude + " m away");
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.LookAt(him.transform.position + height * Vector3.up);
            PhotoScore before = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != before, 0.5f, "a photo");
            BigFootActivity expected = BigFootStates.ActivityOf(activity).Value;
            test.Check(camera.LastScore.Base > 0 && camera.LastScore.Activity == expected,
                "a photo of him " + expected + ", not " + camera.LastScore.Activity + " with " + camera.LastScore.Base + " points");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => !ScoreFeedback.Current.IsVisible, 8f, "the score to go away");
            test.Check(him.State == activity, "him to go on with " + activity + ", not " + him.State);
            var tools = him.GetComponent<BigFootTools>();
            if (activity == BigFootState.Watering)
            {
                test.Check(tools.InHand != null && tools.InHand.name == "WateringCan", "a watering can in his hand, not " + tools.InHand);
                yield return test.CloseUp("can", him.transform.TransformPoint(new Vector3(1.9f, 1.7f, 1.3f)), him.transform.TransformPoint(new Vector3(0f, 1f, 0.9f)));
            }

            if (activity == BigFootState.MakingYogurt)
            {
                yield return test.WaitUntil(() => tools.InHand != null && tools.InHand.name == "Spoon", BigFootMoves.Yogurt, "the spoon in his hand");
                yield return test.CloseUp("spoon", him.transform.TransformPoint(new Vector3(1.1f, 2.3f, 0.2f)), him.transform.TransformPoint(new Vector3(0.25f, 1.35f, 1.1f)));
                yield return test.WaitUntil(() => BigFootMoves.HasCup(him.Since), BigFootMoves.Yogurt, "the cup in his hand");
            }

            yield return test.SharedShot(shot ?? activity.ToString());
        }

        /// <summary>Someone sneaks in and turns on his TV.</summary>
        static IEnumerator Lure(PlaytestRunner test, BigFoot him)
        {
            TvSet tv = TvSet.Current;
            test.Check(tv != null && !tv.IsOn, "his TV, and nobody watching it");
            if (test.Player == 0)
            {
                MatchClock.Current.Set(15f, 0f);
            }

            Photographer guest = Photographer.All.OrderBy(one => one.Slot).Last();
            if (guest == Photographer.Local)
            {
                PutAt(guest, tv.Screen - 1.7f * Vector3.right);
                yield return test.Wait(0.3f);
                yield return test.LookAt(tv.Screen);
                yield return test.WaitUntil(() => tv.IsOffered && Prompt.Current.Action == GameText.TurnOnTv, 1f, "the offer to turn it on");
                yield return test.Shot("tv-off");
                yield return test.Bot.Tap(BotButton.Interact);
            }

            yield return test.WaitUntil(() => Television.Current.IsOn && tv.IsOn, 20f, "the TV on");
            yield return test.Wait(0.4f);
            test.Check(Prompt.Current.Action != GameText.TurnOnTv, "no offer to turn it on again");
        }

        /// <summary>A noise worries him. He looks for it, finds nobody and goes back to the couch.</summary>
        static IEnumerator Interrupt(PlaytestRunner test, BigFoot him)
        {
            if (test.Player == 0)
            {
                him.Life.MindsNobody = false;
                Noises.Make(him.transform.position + new Vector3(5f, 0f, -9f), 200f);
                him.Life.MindsNobody = true;
            }

            yield return test.WaitUntil(() => him.State == BigFootState.Suspicious, 10f, "him to hear something");
            yield return test.WaitUntil(() => him.State == BigFootState.WatchingTv, 40f, "him to go back to his TV");
            test.Check(Television.Current.IsOn, "his TV still on");
            yield return test.Wait(1f);
        }

        static void PutAt(Photographer who, Vector3 place)
        {
            if (Physics.Raycast(place + 1.6f * Vector3.up, Vector3.down, out RaycastHit hit, 12f, 1 << Layers.World))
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
