using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Every hit cracks the camera, and the last one breaks it. A broken camera takes no photos. The host counts, because the
    /// host decides who is hit.
    /// </summary>
    [RequireComponent(typeof(PhotographerStun))]
    public sealed class CameraDamage : NetworkBehaviour, IReportsFacts
    {
        /// <summary>The hit that breaks it, however many play.</summary>
        public const int Most = 4;
        const int MostInABigGroup = 3;
        // With so few, whoever has no camera leaves half of the group without one.
        const int SmallGroup = 2;

        /// <summary>
        /// How often the van repairs the camera of each player in a match. For now there is no limit. Every computer needs the
        /// same number.
        /// </summary>
        public static int RepairsPerMatch { get; set; } = int.MaxValue;

        struct Condition : INetworkSerializeByMemcpy
        {
            public int Cracks;
            public int Repairs;
            /// <summary>The hit that breaks it, since its first crack. Somebody who joins or leaves doesn't change a cracked camera.</summary>
            public int Limit;
        }

        readonly NetworkVariable<Condition> condition = new();
        PhotographerStun stun;
        int counted;

        /// <summary>From 0, like new, to <see cref="Limit"/>, broken.</summary>
        public int Cracks => condition.Value.Cracks;

        /// <summary>The hit that breaks it: one more in a small group.</summary>
        public int Limit => Cracks > 0 ? condition.Value.Limit : LimitFor(Photographer.All.Count);

        public bool IsBroken => Cracks >= Limit;

        /// <summary>It has a crack, and the van still has a repair for it.</summary>
        public bool CanBeRepaired => Cracks > 0 && condition.Value.Repairs < RepairsPerMatch;

        /// <summary>The cracks after some more hits.</summary>
        public static int After(int cracks, int hits, int limit) => Mathf.Clamp(cracks + hits, 0, limit);

        public static int LimitFor(int people) => people <= SmallGroup ? Most : MostInABigGroup;

        void Awake() => stun = GetComponent<PhotographerStun>();

        public override void OnNetworkSpawn() => condition.OnValueChanged += OnChanged;

        public override void OnNetworkDespawn() => condition.OnValueChanged -= OnChanged;

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["cracks"] = Cracks.ToString();
            facts["repairs"] = condition.Value.Repairs.ToString();
        }

        void Update()
        {
            // Slipping on a banana hurts, but not the camera.
            int hits = stun.Hits - stun.Slips;
            if (!IsSpawned || !IsServer || hits == counted)
            {
                return;
            }

            Condition now = condition.Value;
            now.Limit = Limit;
            now.Cracks = After(now.Cracks, hits - counted, now.Limit);
            counted = hits;
            condition.Value = now;
        }

        /// <summary>The owner has waited at the van until it was done.</summary>
        public void Repair() => RepairRpc();

        [Rpc(SendTo.Server)]
        void RepairRpc(RpcParams rpc = default)
        {
            // The distance allows for a slow connection, like when banking.
            if (rpc.Receive.SenderClientId == OwnerClientId && CanBeRepaired && !stun.IsStunned
                && Van.Current != null && Van.Current.IsInReach(transform.position, 2f))
            {
                condition.Value = new Condition { Repairs = condition.Value.Repairs + 1 };
            }
        }

        // Every computer notices each change once.
        void OnChanged(Condition before, Condition now)
        {
            if (before.Cracks != now.Cracks)
            {
                SyncEvents.Raise("the camera of player " + OwnerClientId + " has " + now.Cracks + " cracks" + (now.Repairs > 0 ? ", repairs: " + now.Repairs : ""));
            }
        }
    }
}
