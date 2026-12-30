using System;
using System.IO;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// "-compareSync folder" compares the recording in folder/player0 with the one of every other player, writes their
    /// sync-report.json and closes the game.
    /// </summary>
    static class SyncCompareCommand
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Run()
        {
            string folder = LaunchOptions.Current.Get("compareSync");
            if (folder.Length == 0)
            {
                return;
            }

            try
            {
                SyncTrack host = Load(folder, 0);
                for (int player = 1; Directory.Exists(Path.Combine(folder, "player" + player)); player++)
                {
                    SyncReport report = SyncComparison.Compare(host, Load(folder, player));
                    File.WriteAllText(
                        Path.Combine(folder, "player" + player, "sync-report.json"), JsonUtility.ToJson(report, true));
                }

                Application.Quit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Application.Quit(1);
            }
        }

        static SyncTrack Load(string folder, int player) =>
            SyncTrack.Parse(File.ReadLines(Path.Combine(folder, "player" + player, "sync.jsonl")));
    }
}
