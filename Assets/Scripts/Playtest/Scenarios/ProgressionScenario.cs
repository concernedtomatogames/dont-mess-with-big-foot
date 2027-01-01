using System.Collections;
using System.Linq;
using UnityEngine;
using static DontMess.Playtest.MenuScenario;
using static DontMess.Playtest.StudioScenario;

namespace DontMess.Playtest
{
    /// <summary>
    /// "progression": three matches in a row, which finish two albums and unlock a camera. "progression-restart", with
    /// "-ProgressFrom" and the folder of that run: the game was closed, and everything is still there.
    /// </summary>
    public sealed class ProgressionScenario : Scenario
    {
        const int Matches = 3;
        // Two in each of the first matches and three in the last one.
        const int PhotosOfEach = 7;

        readonly bool restarted;

        public ProgressionScenario(bool restarted) => this.restarted = restarted;

        public override bool UsesMenu => true;

        public override bool UsesStudio => true;

        public override float TimeLimit => restarted ? 60f : 420f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return MeetInStudio(test);
            int photos = Mathf.Min(PhotosOfEach * test.Players, GroupProgress.WallSize);
            if (restarted)
            {
                yield return BeInStudio(test, photos, Matches + 1);
                CheckProgress(test);
                yield return Press(test, "Studio/Albums");
                yield return test.Shot("albums-after-restart");
                // Enough to compare what each one sees.
                yield return test.Wait(4f);
                yield break;
            }

            yield return BeInStudio(test, 0, 1);
            test.Check(!Progress.Player.Has(Unlocks.ZoomCamera), "no Zoom camera yet");
            for (int match = 1; match <= Matches; match++)
            {
                yield return GoToForest(test);
                test.Check(MatchLevel.Current.Number == match, "level " + match + ", not " + MatchLevel.Current.Number);
                bool last = match == Matches;
                if (last && test.Player == 0)
                {
                    MatchClock.Current.Set(24f, 0f);
                }

                yield return last
                    ? Win(test, BigFootState.Celebrate, BigFootState.WatchingTv, BigFootState.WatchingTv)
                    : Win(test, BigFootState.Celebrate, BigFootState.WatchingTv);
                yield return CloseNewspaper(test);
                yield return BeInStudio(test, last ? photos : Mathf.Min(2 * match * test.Players, GroupProgress.WallSize), match + 1);
            }

            test.Check(Progress.Player.Has(Unlocks.ZoomCamera) && Progress.Player.Has(Unlocks.YogurtSkin), "a new camera and a new skin");
            yield return GoToPack(test);
            yield return ChooseNext(test, "Packing/Camera");
            CheckProgress(test);
            yield return test.SharedShot("packing-after-three-matches");
        }

        static void CheckProgress(PlaytestRunner test)
        {
            PlayerProgress mine = Progress.Player;
            test.Check(mine.IsComplete(Albums.SplashZone) && mine.IsComplete(Albums.CouchPotato), "two complete albums");
            test.Check(Albums.All.Count(mine.IsComplete) == 2, "only two complete albums, not " + Albums.All.Count(mine.IsComplete));
            test.Check(CameraModel.Chosen == CameraKind.Zoom, "the Zoom camera chosen, not " + CameraModel.Chosen);
        }
    }
}
