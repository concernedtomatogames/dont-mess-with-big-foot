using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>The cosmetics of a player, which everyone sees. The clothes get their color in <see cref="Photographer"/>.</summary>
    public sealed class PhotographerLook : NetworkBehaviour, IReportsFacts
    {
        [SerializeField] HeldItems items;

        readonly NetworkVariable<CameraSkin> skin = new(writePerm: NetworkVariableWritePermission.Owner);

        public CameraSkin Skin => IsOwner ? CameraSkins.Chosen : skin.Value;

        public override void OnNetworkSpawn()
        {
            skin.OnValueChanged += OnChanged;
            if (IsOwner)
            {
                skin.Value = CameraSkins.Chosen;
            }

            Dress(items);
        }

        public override void OnNetworkDespawn() => skin.OnValueChanged -= OnChanged;

        public void ReportFacts(Dictionary<string, string> facts) => facts["skin"] = Skin.ToString();

        void OnChanged(CameraSkin before, CameraSkin now) => Dress(items);

        /// <summary>For the camera that the player sees in first person, which is another one.</summary>
        public void Dress(HeldItems held) => held.Display.Wear(Skin);
    }
}
