using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using static DontMess.Playtest.MenuScenario;

namespace DontMess.Playtest
{
    /// <summary>
    /// Two matches in the same connection: the group meets in the studio, wins, comes back with a photo for the wall and a new
    /// level, and leaves again for a match where nothing of the first one is left.
    /// </summary>
    public sealed class StudioScenario : Scenario
    {
        static readonly Vector3 Stage = new(-4f, 0f, -91.5f);

        public override bool UsesMenu => true;

        public override bool UsesStudio => true;

        public override float TimeLimit => 170f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return MeetInStudio(test);
            var session = Object.FindAnyObjectByType<Session>();
            yield return BeInStudio(test, 0, 1);
            test.Check(BigFoot.Current == null && ProofMeter.Current == null, "nothing in the forest yet");
            yield return LookAround(test);
            yield return test.SharedShot("studio");

            yield return GoToForest(test);
            test.Check(MatchLevel.Current.Number == 1, "the first level, not " + MatchLevel.Current.Number);
            yield return Win(test, BigFootState.Celebrate);
            yield return CloseNewspaper(test);

            // One photo from each, and the level that they have just opened.
            yield return BeInStudio(test, test.Players, 2);
            test.Check(session.State == SessionStatus.Playing, "to be still connected");
            test.Check(BigFoot.Current == null && ProofMeter.Current == null && Photographer.All.Count == 0 && DroppedPhoto.All.Count == 0,
                "nothing left of the match");
            yield return test.WaitUntil(() => !Newspaper.Current.IsOpen, 0.5f, "the newspaper to close");
            test.Check(Studio.Current.Level == 2, "the new level to be chosen, not " + Studio.Current.Level);
            yield return test.WaitUntil(() => Menu.Current.Message == GameText.NewLevel(2), 2f, "the news of the level, not: " + Menu.Current.Message);
            yield return test.Wait(0.5f);
            yield return test.SharedShot("studio-with-photos");

            yield return GoToForest(test);
            MatchFlow flow = MatchFlow.Current;
            test.Check(MatchLevel.Current.Number == 2, "the second level, not " + MatchLevel.Current.Number);
            test.Check(flow.Stage == MatchStage.Hunt && !flow.IsEngineRunning && ProofMeter.Current.Count == 0, "a match that has just begun");
            test.Check(Photographer.Local.GetComponent<PhotoHand>().Count == 0 && PhotoAlbum.Images.Count == 0, "no photos of the last match");
            Vector3 place = Photographer.Local.transform.position;
            test.Bot.Move(Vector2.up);
            yield return test.Wait(0.8f);
            test.Bot.ReleaseEverything();
            test.Check(Vector3.Distance(place, Photographer.Local.transform.position) > 0.5f, "to walk in the second match");
            yield return test.SharedShot("second-match");
        }

        internal static IEnumerator MeetInStudio(PlaytestRunner test)
        {
            // Before the session opens the connection of the command line.
            Object.FindAnyObjectByType<MatchLoop>().StartsInStudio = true;
            if (test.Players == 1)
            {
                yield return test.WaitUntil(() => Menu.Current.Page == MenuPage.Main, 2f, "the menu to open by itself");
                // In its first moments the menu doesn't notice the gamepad yet.
                yield return test.Wait(1f);
                yield return Press(test, "Main/Host");
            }
        }

        internal static IEnumerator CloseNewspaper(PlaytestRunner test)
        {
            yield return test.WaitUntil(() => Newspaper.Current.IsOpen, 10f, "the newspaper");
            yield return test.WaitUntil(() => Prompt.Current.Action == GameText.BackToStudio, 5f, "the way back to the studio, not " + Prompt.Current.Action);
            yield return test.Bot.Tap(BotButton.Interact);
        }

        internal static IEnumerator BeInStudio(PlaytestRunner test, int photos, int levels)
        {
            yield return test.WaitUntil(() => Studio.Current != null && Studio.Current.IsOpen && Studio.Current.Count == test.Players, 25f,
                "everyone in the studio");
            yield return test.WaitUntil(() => Menu.Current.Page == MenuPage.Studio, 2f, "the page of the studio, not " + Menu.Current.Page);
            yield return test.WaitUntil(() => Studio.Current.Wall.Count == photos, 10f, photos + " photos on the wall, not " + Studio.Current.Wall.Count);
            yield return test.WaitUntil(() => Studio.Current.Levels == levels, 3f, levels + " levels, not " + Studio.Current.Levels);
        }

        static IEnumerator LookAround(PlaytestRunner test)
        {
            yield return Press(test, "Studio/Albums");
            test.Check(Menu.Current.Page == MenuPage.Albums, "the albums, not " + Menu.Current.Page);
            yield return test.Shot("albums");
            yield return Press(test, "Albums/Back");
            yield return Press(test, "Studio/Settings");
            yield return Press(test, "Settings/Back");
            test.Check(Menu.Current.Page == MenuPage.Studio, "to go back to the studio, not to " + Menu.Current.Page);
        }

        internal static IEnumerator GoToPack(PlaytestRunner test)
        {
            if (NetworkManager.Singleton.IsHost)
            {
                // The others may still be looking at something.
                yield return test.Wait(1.5f);
                yield return Press(test, "Studio/Go");
            }

            yield return test.WaitUntil(() => Menu.Current.Page == MenuPage.Packing, 10f, "the page to pack, not " + Menu.Current.Page);
        }

        internal static IEnumerator GoToForest(PlaytestRunner test)
        {
            yield return GoToPack(test);
            yield return Press(test, "Packing/Ready");
            yield return ArriveInForest(test);
        }

        internal static IEnumerator ArriveInForest(PlaytestRunner test)
        {
            yield return test.WaitUntil(() => Photographer.All.Count == test.Players && Photographer.Local != null
                && BigFoot.Current != null && MatchFlow.Current != null, 20f, "everyone in the forest");
            yield return test.WaitUntil(() => Menu.Current.Page == MenuPage.None, 2f, "the menu to close");
            yield return test.WaitUntilSmooth();
        }

        /// <summary>The shortest match: everyone takes a photo of each thing, and the host fills the rest of the meter.</summary>
        internal static IEnumerator Win(PlaytestRunner test, params BigFootState[] activities)
        {
            Photographer me = Photographer.Local;
            var hand = me.GetComponent<PhotoHand>();
            var camera = me.GetComponent<CameraInHand>();
            if (PhotoLight.IsNight)
            {
                yield return test.Bot.Tap(BotButton.Flash);
            }

            for (int i = 0; i < activities.Length; i++)
            {
                BigFootState activity = activities[i];
                if (test.Player == 0)
                {
                    BigFoot.Current.PutAt(Stage, 190f);
                    BigFoot.Current.Perform(activity);
                }

                // The host may still be loading when the others are ready.
                yield return test.WaitUntil(() => BigFoot.Current.State == activity
                    && Vector3.Distance(BigFoot.Current.transform.position, Stage) < 2f, 25f, "him near the van, busy with " + activity);
                yield return test.Wait(1f);
                test.Bot.Press(BotButton.RaiseCamera);
                yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 4f, "the camera at the eye");
                yield return test.LookAt(BigFoot.Current.transform.position + 1.5f * Vector3.up);
                yield return test.Bot.Tap(BotButton.Primary);
                yield return test.WaitUntil(() => hand.Count == i + 1, 2f, "photo " + (i + 1));
                test.Bot.ReleaseEverything();
                // He changes when everyone has theirs, however long their computer took to load.
                int taken = i + 1;
                yield return test.WaitUntil(() => Photographer.All.Count == test.Players
                    && Photographer.All.All(one => one.GetComponent<PhotoHand>().Count == taken), 25f, "everyone with photo " + taken);
                yield return test.Wait(2.5f);
            }

            yield return test.GoTo(new Vector2(me.transform.position.x, -103.6f));
            yield return test.WaitUntil(() => hand.CanBank, 2f, "the offer to bank");
            yield return test.Bot.Tap(BotButton.Interact);
            yield return test.WaitUntil(() => ProofMeter.Current.Count >= test.Players * activities.Length, 15f, "every photo in the van");
            yield return test.Wait(1.5f);
            if (test.Player == 0)
            {
                test.Check(Enumerable.Range(0, ProofMeter.Current.Count).All(i => PhotoAlbum.Images.ContainsKey(ProofMeter.Current[i].Id)),
                    "the images of every photo");
                EndOfMatch.FillMeter();
                yield return test.WaitUntil(() => Prompt.Current.Action == GameText.StartTheVan, 3f, "the offer to start the van");
                yield return test.Bot.Tap(BotButton.Interact);
            }

            yield return test.WaitUntil(() => MatchFlow.Current.Stage == MatchStage.Won, MatchFlow.EngineTime + 10f, "the van to leave");
        }
    }
}
