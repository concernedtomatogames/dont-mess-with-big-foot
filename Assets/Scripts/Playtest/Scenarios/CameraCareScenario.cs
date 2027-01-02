using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Everyone uses all their film, refills it at the van, gets hit until their camera breaks and has it repaired, twice.
    /// Everyone checks that they see the same on the others.
    /// </summary>
    public sealed class CameraCareScenario : Scenario
    {
        public override float TimeLimit => 170f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && ProofMeter.Current != null, 10f, "Bigfoot and the meter");
            Photographer me = Photographer.Local;
            var film = me.GetComponent<Film>();
            var damage = me.GetComponent<CameraDamage>();
            var camera = me.GetComponent<CameraInHand>();
            var hand = me.GetComponent<PhotoHand>();
            Vector3 start = me.transform.position;
            test.Check(film.IsFull && damage.Cracks == 0, "a new camera");

            // Every shot, and one more.
            yield return RaiseCamera(test, camera);
            yield return test.LookAt(start + new Vector3(0f, 6f, 20f));
            for (int left = film.Size - 1; left >= 0; left--)
            {
                yield return test.WaitUntil(() => !camera.IsLensBusy, 2f, "the lens to open");
                yield return test.Bot.Tap(BotButton.Primary);
                yield return test.WaitUntil(() => film.Left == left, 0.5f, left + " shots left");
            }

            yield return test.WaitUntil(() => !camera.IsLensBusy, 2f, "the lens to open");
            PhotoScore last = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.Wait(0.3f);
            test.Check(camera.LastScore == last && film.IsEmpty, "no photo without film");
            test.Check(Viewfinder.Current.Advice == "", "nothing about a broken camera");
            yield return test.Shot("no-film");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => All<Film>().All(one => one.IsEmpty), 20f, "everyone to have no film");

            // The photos go to the van and the film comes back, with one press.
            var atVan = new Vector2(start.x, -103.6f);
            yield return test.GoTo(atVan);
            yield return test.LookAt(Van.Current.transform.position + 1.3f * Vector3.up);
            yield return test.WaitUntil(() => hand.CanBank, 2f, "the offer to bank");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => film.IsFull && hand.Count == 0, 3f, "the photos in the van and new film");
            yield return test.WaitUntil(() => All<Film>().All(one => one.IsFull), 15f, "everyone to have film");
            test.Check(!damage.CanBeRepaired, "nothing to repair");

            // One more photo, only to be offered film and nothing else.
            yield return RaiseCamera(test, camera);
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => film.Left == film.Size - 1 && hand.Count == 1, 2f, "a photo");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => hand.CanBank, 2f, "the offer to bank");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => film.IsFull && hand.Count == 0, 3f, "new film again");

            // Hits until it breaks.
            for (int hit = 1; hit <= CameraDamage.Most; hit++)
            {
                yield return test.WaitUntil(() => All<PhotographerStun>().All(one => !one.IsStunned), 10f, "everyone on their feet");
                yield return test.Wait(0.5f);
                if (test.Player == 0)
                {
                    foreach (PhotographerStun one in All<PhotographerStun>())
                    {
                        // Along the van, so nobody flies far from it.
                        one.Hit(hit % 2 == 0 ? Vector3.left : Vector3.right);
                    }
                }

                int expected = hit;
                yield return test.WaitUntil(() => All<CameraDamage>().All(one => one.Cracks == expected), 5f, expected + " cracks on every camera");
                yield return test.WaitUntil(() => !me.Stun.IsStunned && !me.Stun.IsSeenFromOutside, 6f, "to stand up");
                yield return test.Bot.Tap(BotButton.WipeLens);
                yield return test.WaitUntil(() => !YogurtLens.Current.IsDirty, 2f, "a clean lens");
                if (hit == 2)
                {
                    yield return test.Shot("cracks");
                }
            }

            test.Check(damage.IsBroken, "a broken camera");
            yield return RaiseCamera(test, camera);
            last = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.Wait(0.3f);
            test.Check(camera.LastScore == last && film.IsFull, "no photo with a broken camera");
            test.Check(Viewfinder.Current.Advice == GameText.TakeItToTheVan, "to be told to take it to the van, not: " + Viewfinder.Current.Advice);
            yield return test.Shot("broken");
            test.Bot.ReleaseEverything();

            // A slow repair. Letting go starts it again.
            yield return test.GoTo(atVan);
            yield return test.LookAt(Van.Current.transform.position + 1.3f * Vector3.up);
            var van = me.GetComponent<VanStop>();
            yield return test.WaitUntil(() => Prompt.Current.Action == GameText.Repair, 2f, "the offer to repair, not " + Prompt.Current.Action);
            test.Bot.Press(BotButton.Interact);
            yield return test.WaitUntil(() => van.Repairing > 0.2f, 4f, "the repair to start");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => van.Repairing <= 0f, 0.5f, "the repair to stop");
            test.Check(damage.IsBroken, "a camera that is still broken");
            float began = Time.time;
            test.Bot.Press(BotButton.Interact);
            yield return test.WaitUntil(() => van.Repairing > 0.45f, 6f, "half of the repair");
            yield return test.Shot("repairing");
            yield return test.WaitUntil(() => damage.Cracks == 0, 8f, "a repaired camera");
            test.Check(Time.time - began > VanStop.RepairTime - 0.5f, "a slow repair, not " + (Time.time - began) + " s");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => All<CameraDamage>().All(one => one.Cracks == 0 && !one.CanBeRepaired), 20f, "every camera repaired");

            // It works, and the van repairs the next crack too.
            yield return RaiseCamera(test, camera);
            last = camera.LastScore;
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => camera.LastScore != last, 1f, "a photo with the repaired camera");
            test.Bot.ReleaseEverything();
            yield return test.Wait(1.5f);
            if (test.Player == 0)
            {
                foreach (PhotographerStun one in All<PhotographerStun>())
                {
                    one.Hit(Vector3.left);
                }
            }

            yield return test.WaitUntil(() => All<CameraDamage>().All(one => one.Cracks == 1), 5f, "a new crack");
            yield return test.WaitUntil(() => !me.Stun.IsStunned && !me.Stun.IsSeenFromOutside, 6f, "to stand up");
            test.Check(damage.CanBeRepaired, "a second repair");
            yield return test.GoTo(atVan);
            yield return test.LookAt(Van.Current.transform.position + 1.3f * Vector3.up);
            // The last photo goes to the van first.
            if (hand.CanBank || !film.IsFull)
            {
                yield return test.Bot.Tap(BotButton.Interact);
                yield return test.WaitUntil(() => film.IsFull && hand.Count == 0, 3f, "the photo in the van and new film");
            }

            yield return test.WaitUntil(() => Prompt.Current.Action == GameText.Repair, 3f, "the second offer to repair, not " + Prompt.Current.Action);
            test.Bot.Press(BotButton.Interact);
            yield return test.WaitUntil(() => damage.Cracks == 0, VanStop.RepairTime + 2f, "a camera repaired twice");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => All<CameraDamage>().All(one => one.Cracks == 0), 20f, "every camera repaired twice");
            yield return test.Wait(1f);
        }

        static IEnumerator RaiseCamera(PlaytestRunner test, CameraInHand camera)
        {
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
        }

        static T[] All<T>() => Photographer.All.Select(one => one.GetComponent<T>()).ToArray();
    }
}
