using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>One player. Every computer has one for each person in the match.</summary>
    [AutoStaticsCleanup]
    public sealed partial class Photographer : NetworkBehaviour, IReportsFacts
    {
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        // One for each place in the group. None is Bigfoot's brown or the pink that always means yogurt.
        static readonly Color[] Colors =
        {
            new(0.18f, 0.50f, 0.47f),
            new(0.93f, 0.76f, 0.23f),
            new(0.27f, 0.42f, 0.75f),
            new(0.75f, 0.27f, 0.22f),
            new(0.55f, 0.36f, 0.66f),
            new(0.93f, 0.91f, 0.84f),
        };

        static readonly List<Photographer> Everyone = new();

        [Tooltip("Every level of detail of their body.")]
        [SerializeField] Renderer[] figure;
        [Tooltip("Gives their clothes the color of their place in the group.")]
        [SerializeField] Material clothesPaint;

        readonly NetworkVariable<int> slot = new(-1);

        /// <summary>Everyone in the match, in the order they appeared on this computer.</summary>
        public static IReadOnlyList<Photographer> All => Everyone;

        /// <summary>The one played on this computer, or null.</summary>
        public static Photographer Local { get; private set; }

        /// <summary>The player's place in the group, from 0 to 5. It decides their color.</summary>
        public int Slot => slot.Value;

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

            ShowColor();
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

        void OnSlotChanged(int before, int now) => ShowColor();

        void ShowColor()
        {
            if (Slot < 0)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            block.SetTexture(BaseMap, ClothesPaint.For(clothesPaint, Slot, Colors[Slot]));
            foreach (Renderer level in figure)
            {
                level.SetPropertyBlock(block);
            }
        }
    }
}
