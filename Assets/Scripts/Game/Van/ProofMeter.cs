using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The photos that the group has delivered to the van, and how many points they need to prove that Bigfoot exists. The
    /// host decides, and everyone sees the same.
    /// </summary>
    public sealed class ProofMeter : NetworkBehaviour, IReportsFacts
    {
        const int TargetForOne = 3000;
        const int TargetForEachOther = 1500;

        readonly NetworkList<PhotoInfo> banked = new();
        readonly NetworkVariable<int> target = new();
        readonly NetworkVariable<bool> full = new();
        MatchLevel level;

        /// <summary>A photo reached the van. Every computer knows.</summary>
        public event Action<PhotoInfo> Banked;

        /// <summary>The one of the match, or null.</summary>
        public static ProofMeter Current { get; private set; }

        /// <summary>How many photos were banked.</summary>
        public int Count => banked.Count;

        /// <summary>The banked photos, from first to last.</summary>
        public PhotoInfo this[int index] => banked[index];

        public int Points
        {
            get
            {
                int points = 0;
                for (int i = 0; i < banked.Count; i++)
                {
                    points += banked[i].Points;
                }

                return points;
            }
        }

        public int Target => target.Value;

        /// <summary>It was full at some moment. It stays full, whoever joins later. <see cref="MatchFlow"/> knows what comes next.</summary>
        public bool IsFull => full.Value;

        /// <summary>The banked photo with the most points. Its number is zero if there is none.</summary>
        public PhotoInfo Best
        {
            get
            {
                PhotoInfo best = default;
                for (int i = 0; i < banked.Count; i++)
                {
                    if (i == 0 || banked[i].Points > best.Points)
                    {
                        best = banked[i];
                    }
                }

                return best;
            }
        }

        /// <param name="level">How much harder the level is than the first one.</param>
        public static int TargetFor(int players, float level = 1f) =>
            Mathf.RoundToInt((TargetForOne + TargetForEachOther * (Mathf.Max(players, 1) - 1)) * level);

        /// <summary>
        /// When somebody leaves, it goes down for the ones who stay. But they still need another photo, or someone could fill
        /// the meter for the others by leaving.
        /// </summary>
        public static int TargetWith(int players, int points, float level = 1f) => Mathf.Max(TargetFor(players, level), points + 1);

        void Awake() => level = GetComponent<MatchLevel>();

        public override void OnNetworkSpawn()
        {
            Current = this;
            banked.OnListChanged += OnBankedChanged;
            full.OnValueChanged += OnFullChanged;
            if (IsServer)
            {
                target.Value = TargetFor(1, level.Settings.proof);
            }
        }

        public override void OnNetworkDespawn()
        {
            banked.OnListChanged -= OnBankedChanged;
            full.OnValueChanged -= OnFullChanged;
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["points"] = Points.ToString();
            facts["target"] = Target.ToString();
            facts["banked"] = Count.ToString();
            facts["full"] = IsFull.ToString();
        }

        /// <summary>How many photos of him doing this were banked. The next ones are worth less.</summary>
        public int TimesBanked(BigFootActivity activity)
        {
            int times = 0;
            for (int i = 0; i < banked.Count; i++)
            {
                if (banked[i].ShowsBigFoot && banked[i].Activity == activity)
                {
                    times++;
                }
            }

            return times;
        }

        /// <summary>Only for the host.</summary>
        public void Bank(PhotoInfo photo)
        {
            banked.Add(photo);
            if (!IsFull && Points >= Target)
            {
                full.Value = true;
            }
        }

        void Update()
        {
            if (IsSpawned && IsServer && !IsFull)
            {
                target.Value = TargetWith(Photographer.All.Count, Points, level.Settings.proof);
            }
        }

        // Every computer notices each change once.
        void OnBankedChanged(NetworkListEvent<PhotoInfo> change)
        {
            if (change.Type == NetworkListEvent<PhotoInfo>.EventType.Add)
            {
                SyncEvents.Raise("photo " + change.Value.Id + ", move " + change.Value.Moves + ", in the van");
                Banked?.Invoke(change.Value);
            }
        }

        static void OnFullChanged(bool before, bool now) => SyncEvents.Raise("the proof meter is full");
    }
}
