using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>Who a player is, what they wear and what their camera looks like, for everyone.</summary>
    [RequireComponent(typeof(Photographer))]
    public sealed class PhotographerLook : NetworkBehaviour, IReportsFacts
    {
        [SerializeField] HeldItems items;
        [SerializeField] Figure figure;

        readonly NetworkVariable<CameraSkin> skin = new(writePerm: NetworkVariableWritePermission.Owner);
        // It begins as nothing that exists, to know if theirs has arrived.
        readonly NetworkVariable<Look> look = new(new Look { Color = Look.ColorOfPlace - 1 }, writePerm: NetworkVariableWritePermission.Owner);

        Photographer self;

        public CameraSkin Skin => IsOwner ? CameraSkins.Chosen : skin.Value;

        /// <summary>Until theirs arrives, the one that they had in the studio.</summary>
        public Look Look => IsOwner ? Looks.Chosen : look.Value.IsValid ? look.Value : Studio.LookFor(OwnerClientId);

        void Awake()
        {
            self = GetComponent<Photographer>();
            figure.Wear(new Look { Color = Look.ColorOfPlace }, 0);
        }

        public override void OnNetworkSpawn()
        {
            skin.OnValueChanged += OnChanged;
            look.OnValueChanged += OnChanged;
            self.SlotChanged += Wear;
            if (IsOwner)
            {
                skin.Value = CameraSkins.Chosen;
                look.Value = Looks.Chosen;
            }

            Dress(items);
            Wear();
        }

        public override void OnNetworkDespawn()
        {
            skin.OnValueChanged -= OnChanged;
            look.OnValueChanged -= OnChanged;
            self.SlotChanged -= Wear;
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["skin"] = Skin.ToString();
            facts["look"] = figure.Look.ToString();
        }

        void OnChanged(CameraSkin before, CameraSkin now) => Dress(items);

        void OnChanged(Look before, Look now) => Wear();

        /// <summary>For the camera that the player sees in first person, which is another one.</summary>
        public void Dress(HeldItems held) => held.Display.Wear(Skin);

        void Wear() => figure.Wear(Look, self.Slot);
    }
}
