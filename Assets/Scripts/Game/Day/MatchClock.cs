using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// What time it is in the match. The host only says when the clock started and how fast it goes, and every computer
    /// calculates the hour from the clock that the network already shares.
    /// </summary>
    public sealed class MatchClock : NetworkBehaviour, IReportsFacts
    {
        struct Pace : INetworkSerializeByMemcpy
        {
            /// <summary>Server time.</summary>
            public double Since;
            public float Hour;
            public float HoursPerSecond;
        }

        readonly NetworkVariable<Pace> pace = new();
        DayPhase announced;
        bool announcedEnd;

        /// <summary>The one of the match, or null.</summary>
        public static MatchClock Current { get; private set; }

        /// <summary>From when they arrive, which is 6 on most levels, to 27, which is 3 a.m.</summary>
        public float Hour => DayTime.After(pace.Value.Hour, NetworkManager.ServerTime.Time - pace.Value.Since, pace.Value.HoursPerSecond);

        public float HoursPerSecond => pace.Value.HoursPerSecond;

        public DayPhase Phase => DayTime.PhaseAt(Hour);

        /// <summary>It is 3 a.m. The clock stops there.</summary>
        public bool IsOver => Hour >= DayTime.End;

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (IsServer)
            {
                LevelSettings level = GetComponent<MatchLevel>().Settings;
                Set(level.startHour, level.HoursPerSecond);
            }

            // Whoever joins later hasn't missed anything: they just arrive in the afternoon.
            announced = Phase;
            announcedEnd = IsOver;
            pace.OnValueChanged += OnPaceChanged;
        }

        public override void OnNetworkDespawn()
        {
            pace.OnValueChanged -= OnPaceChanged;
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Only for the host.</summary>
        public void Set(float hour, float hoursPerSecond)
        {
            pace.Value = new Pace { Since = NetworkManager.ServerTime.Time, Hour = hour, HoursPerSecond = hoursPerSecond };
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["hour"] = Mathf.FloorToInt(Hour).ToString();
            facts["phase"] = Phase.ToString();
        }

        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            // Never back: the clock of a client can be corrected right after noon.
            if (Phase > announced)
            {
                announced = Phase;
                SyncEvents.Raise("it is " + announced);
            }

            if (IsOver && !announcedEnd)
            {
                announcedEnd = true;
                SyncEvents.Raise("it is 3 a.m.");
            }
        }

        void OnPaceChanged(Pace before, Pace now)
        {
            // Only playtests turn the clock back.
            if (now.Hour < before.Hour)
            {
                announced = DayTime.PhaseAt(now.Hour);
                announcedEnd = now.Hour >= DayTime.End;
            }
        }
    }
}
