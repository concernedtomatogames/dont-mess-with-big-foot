using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The level that this computer starts when it hosts a match, from 1. "-level 3" on the command line chooses one for a
    /// playtest, even if the group hasn't unlocked it.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class LevelChoice
    {
        // Zero if nobody chose.
        static int chosen;

        /// <summary>Changes nothing in a match that has already started. Locked levels become the last unlocked one.</summary>
        public static int Number
        {
            get => chosen > 0 ? chosen : FromOptions(LaunchOptions.Current);
            set => chosen = Mathf.Clamp(value, 1, Progress.Group.Levels);
        }

        public static int FromOptions(LaunchOptions options) => Mathf.Clamp(options.GetInt("level", 1), 1, GroupProgress.LevelCount);
    }
}
