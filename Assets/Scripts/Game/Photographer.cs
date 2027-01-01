using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;

namespace DontMess
{
    /// <summary>One player. Every computer has one for each person in the match.</summary>
    [AutoStaticsCleanup]
    public sealed partial class Photographer : NetworkBehaviour, IReportsFacts
    {
        static readonly List<Photographer> Everyone = new();

        readonly NetworkVariable<int> slot = new(-1);

        /// <summary>Everyone in the match, in the order they appeared on this computer.</summary>
        public static IReadOnlyList<Photographer> All => Everyone;

        /// <summary>The one played on this computer, or null.</summary>
        public static Photographer Local { get; private set; }

        /// <summary>The player's place in the group, from 0 to 5. It decides the color of whoever hasn't chosen one.</summary>
        public int Slot => slot.Value;

        public event Action SlotChanged;

        public PhotographerMovement Movement { get; private set; }

        public PhotographerStun Stun { get; private set; }

        /// <summary>The one that this computer of the match plays, or null.</summary>
        public static Photographer Of(ulong clientId) => Everyone.Find(one => one.OwnerClientId == clientId);

        void Awake()
        {
            Movement = GetComponent<PhotographerMovement>();
            Stun = GetComponent<PhotographerStun>();
        }

        public override void OnNetworkSpawn()
        {
            Everyone.Add(this);
            if (IsOwner)
            {
                Local = this;
            }

            slot.OnValueChanged += OnSlotChanged;
            if (IsServer)
            {
                slot.Value = NetworkManager.GetComponent<Session>().SlotOf(OwnerClientId);
            }

            SlotChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            slot.OnValueChanged -= OnSlotChanged;
            Everyone.Remove(this);
            if (Local == this)
            {
                Local = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["slot"] = Slot.ToString();
        }

        void OnSlotChanged(int before, int now) => SlotChanged?.Invoke();
    }
}
