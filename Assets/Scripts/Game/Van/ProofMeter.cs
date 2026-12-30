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
        readonly NetworkVariable<bool> won = new();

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

        /// <summary>The meter was full at some moment. It stays won, whoever joins later.</summary>
        public bool IsWon => won.Value;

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

        public static int TargetFor(int players) => TargetForOne + TargetForEachOther * (Mathf.Max(players, 1) - 1);

        public override void OnNetworkSpawn()
        {
            Current = this;
            banked.OnListChanged += OnBankedChanged;
            won.OnValueChanged += OnWonChanged;
            if (IsServer)
            {
                target.Value = TargetFor(1);
            }
        }

        public override void OnNetworkDespawn()
        {
            banked.OnListChanged -= OnBankedChanged;
            won.OnValueChanged -= OnWonChanged;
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
            facts["won"] = IsWon.ToString();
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
            if (!IsWon && Points >= Target)
            {
                won.Value = true;
            }
        }

        void Update()
        {
            // It never goes down, or someone could win the match for the others by leaving.
            if (IsSpawned && IsServer && !IsWon)
            {
                target.Value = Mathf.Max(target.Value, TargetFor(Photographer.All.Count));
            }
        }

        // Every computer notices each change once.
        static void OnBankedChanged(NetworkListEvent<PhotoInfo> change)
        {
            if (change.Type == NetworkListEvent<PhotoInfo>.EventType.Add)
            {
                SyncEvents.Raise("photo " + change.Value.Id + ", move " + change.Value.Moves + ", in the van");
            }
        }

        static void OnWonChanged(bool before, bool now) => SyncEvents.Raise("the group won");
    }
}
