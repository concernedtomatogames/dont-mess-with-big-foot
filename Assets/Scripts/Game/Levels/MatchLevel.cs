using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The level of the match. The host brings the one of <see cref="LevelChoice"/>, and everyone else gets it with the match,
    /// also if they join late. Winning unlocks the next one for the group of the host.
    /// </summary>
    public sealed class MatchLevel : NetworkBehaviour, IReportsFacts
    {
        [Tooltip("From the first to the last.")]
        [SerializeField] LevelSettings[] levels;

        // Zero until the match starts.
        readonly NetworkVariable<int> number = new();
        int chosen = 1;
        bool isFinished;

        /// <summary>The one of the match, or null.</summary>
        public static MatchLevel Current { get; private set; }

        /// <summary>From 1.</summary>
        public int Number => number.Value > 0 ? number.Value : chosen;

        public LevelSettings Settings => levels[Mathf.Clamp(Number, 1, levels.Length) - 1];

        // The clock and the meter of the host need it when they spawn, which can be before this one does.
        void Awake() => chosen = LevelChoice.Number;

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (IsServer)
            {
                number.Value = chosen;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts) => facts["level"] = Number.ToString();

        /// <summary>For playtests: another level in the same match. The clock stays as it is. Only on the host.</summary>
        public void Set(int level) => number.Value = level;

        void Update()
        {
            if (!IsSpawned || !IsServer || isFinished || MatchFlow.Current == null || MatchFlow.Current.Stage != MatchStage.Won)
            {
                return;
            }

            isFinished = true;
            if (Progress.Group.FinishLevel(Number) && !Progress.Group.Save())
            {
                Debug.LogWarning("The new level could not be saved: " + Progress.Group.State);
            }
        }
    }
}
