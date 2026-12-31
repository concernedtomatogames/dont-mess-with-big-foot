using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Scripting.LifecycleManagement;

namespace DontMess
{
    /// <summary>
    /// A networked object that says what it believes, so the sync test can compare it between computers.
    /// Report only what must be the same for everyone.
    /// </summary>
    public interface IReportsFacts
    {
        void ReportFacts(Dictionary<string, string> facts);
    }

    /// <summary>
    /// Things that happen once and that every computer must notice exactly once, such as a photo or a hit.
    /// Only playtests listen. In a release build the calls disappear.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class SyncEvents
    {
        public static event Action<string> Raised;

        /// <summary>
        /// Which match of this connection it is, from 1. The same things happen again in the next one, and it is part of their
        /// description. See <see cref="Studio"/>.
        /// </summary>
        public static int Match { get; set; }

        /// <param name="description">The same text on every computer, and different for each event.</param>
        [Conditional("UNITY_EDITOR"), Conditional("PLAYTEST")]
        public static void Raise(string description) =>
            Raised?.Invoke(Match > 1 ? description + ", match " + Match : description);
    }
}
