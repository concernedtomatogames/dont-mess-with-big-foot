using System.IO;
using UnityEngine;

namespace DontMess
{
    /// <summary>Where the progress of this computer is.</summary>
    public static class ProgressFolder
    {
        /// <summary>
        /// Next to the player's log. The bots use the folder of their run, so they never touch the progress of whoever uses the
        /// computer. "-progress folder" chooses another one, for a test that closes the game and opens it again.
        /// </summary>
        public static string Default => LaunchOptions.Current.Get(
            "progress", Path.Combine(LaunchOptions.Current.Get("out", Application.persistentDataPath), "progress"));
    }
}
