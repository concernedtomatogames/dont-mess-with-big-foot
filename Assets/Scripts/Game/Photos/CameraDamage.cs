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
        /// <summary>The hit that breaks it.</summary>
        public const int Most = 3;

        struct Condition : INetworkSerializeByMemcpy
        {
            public int Cracks;
            public bool WasRepaired;
        }

        readonly NetworkVariable<Condition> condition = new();
        PhotographerStun stun;
        int counted;

        /// <summary>From 0, like new, to <see cref="Most"/>, broken.</summary>
        public int Cracks => condition.Value.Cracks;

        public bool IsBroken => Cracks >= Most;

        /// <summary>The van repairs the camera of each player only once per match.</summary>
        public bool CanBeRepaired => Cracks > 0 && !condition.Value.WasRepaired;

        /// <summary>The cracks after some more hits.</summary>
        public static int After(int cracks, int hits) => Mathf.Clamp(cracks + hits, 0, Most);

        void Awake() => stun = GetComponent<PhotographerStun>();

        public override void OnNetworkSpawn() => condition.OnValueChanged += OnChanged;

        public override void OnNetworkDespawn() => condition.OnValueChanged -= OnChanged;

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["cracks"] = Cracks.ToString();
            facts["repaired"] = condition.Value.WasRepaired.ToString();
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
            now.Cracks = After(now.Cracks, hits - counted);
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
                condition.Value = new Condition { WasRepaired = true };
            }
        }

        // Every computer notices each change once.
        void OnChanged(Condition before, Condition now)
        {
            if (before.Cracks != now.Cracks)
            {
                SyncEvents.Raise("the camera of player " + OwnerClientId + " has " + now.Cracks + " cracks" + (now.WasRepaired ? ", repaired" : ""));
            }
        }
    }
}
