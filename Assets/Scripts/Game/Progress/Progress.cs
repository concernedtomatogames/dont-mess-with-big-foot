using Unity.Scripting.LifecycleManagement;

namespace DontMess
{
    /// <summary>
    /// What this computer keeps between matches. Everything uses these two, because two copies of the same file would undo
    /// each other's changes. They are read from the disk the first time that somebody asks.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class Progress
    {
        static PlayerProgress player;
        static GroupProgress group;

        /// <summary>Of the person at this computer.</summary>
        public static PlayerProgress Player => player ??= new PlayerProgress(ProgressFolder.Default);

        /// <summary>Of the group that plays with this computer as host.</summary>
        public static GroupProgress Group => group ??= new GroupProgress(ProgressFolder.Default);
    }
}
