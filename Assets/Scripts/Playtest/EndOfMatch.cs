using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>What every scenario that reaches the end of a match checks: the newspaper, and the way back to the menu.</summary>
    public static class EndOfMatch
    {
        static MatchFlow Flow => MatchFlow.Current;

        static ProofMeter Meter => ProofMeter.Current;

        /// <summary>The host fills the meter with photos that nobody took, by the author of the last one.</summary>
        public static void FillMeter()
        {
            ulong author = Meter.Count > 0 ? Meter[Meter.Count - 1].Author : NetworkManager.ServerClientId;
            // Worth less than the best real one, so the best photo has an image, and not many, because the bar counts them one by one.
            int points = Mathf.Max(100, Meter.Best.Points - 1);
            for (uint number = 1000; !Meter.IsFull; number++)
            {
                Meter.Bank(new PhotoInfo { Id = PhotoInfo.MakeId(author, number), Points = points, Stars = 2 });
            }
        }

        public static IEnumerator ReadNewspaper(PlaytestRunner test, MatchStage expected, string shot)
        {
            test.Check(Flow.Stage == expected, "the match to be " + expected + ", not " + Flow.Stage + " " + Flow.Why);
            Newspaper paper = Newspaper.Current;
            yield return test.WaitUntil(() => paper.IsOpen, 6f, "the newspaper");
            bool won = expected == MatchStage.Won;
            test.Check(paper.Headline == (won ? GameText.Win : GameText.Loss), "the right headline, not " + paper.Headline);
            ulong picture = won ? Meter.Best.Id : FrontPage.Current.WorstFall;
            test.Check(picture != 0, "a picture for the front page");
            yield return test.WaitUntil(() => PhotoAlbum.Images.ContainsKey(picture), 6f, "the image of the front page");
            test.Check(PictureCheck.ShowsSomething(PhotoAlbum.Images[picture]), "something in the image of the front page");
            int people = Enumerable.Range(0, Meter.Count).Select(i => Meter[i].Author).Distinct().Count();
            int lines = people == 0 ? 1 : people;
            test.Check(paper.RankingText.Split('\n').Length == lines, lines + " lines in the ranking, not: " + paper.RankingText);
            yield return test.WaitUntil(() => Prompt.Current.Action == GameText.BackToMenu, 5f, "to be told how to go on");
            yield return test.SharedShot(shot);
        }

        /// <summary>The host waits until the others have read it.</summary>
        public static IEnumerator GoBackToMenu(PlaytestRunner test)
        {
            var session = Object.FindAnyObjectByType<Session>();
            bool isHost = NetworkManager.Singleton.IsHost;
            if (!isHost)
            {
                // Enough for the host to have to wait.
                yield return test.Wait(1.5f);
            }

            yield return test.Bot.Tap(BotButton.Interact);
            if (isHost && test.Players > 1)
            {
                yield return test.Wait(0.5f);
                test.Check(session.State == SessionStatus.Playing && Newspaper.Current.IsOpen, "the host to wait for the others");
            }

            yield return test.WaitUntil(() => session.State == SessionStatus.Offline, 20f, "to go back to the menu");
            yield return test.Wait(0.5f);
            test.Check(!Newspaper.Current.IsOpen, "the newspaper to close");
        }
    }
}
