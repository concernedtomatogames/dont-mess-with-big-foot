using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>The cosmetics of a player, which everyone sees. The clothes get their color in <see cref="Photographer"/>.</summary>
    public sealed class PhotographerLook : NetworkBehaviour, IReportsFacts
    {
        [Serializable]
        struct Clothes
        {
            public Outfit outfit;
            [Tooltip("On the same bones as the body.")]
            public GameObject model;
        }

        [SerializeField] HeldItems items;
        [SerializeField] Clothes[] wardrobe;

        readonly NetworkVariable<CameraSkin> skin = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<Outfit> outfit = new(writePerm: NetworkVariableWritePermission.Owner);

        public CameraSkin Skin => IsOwner ? CameraSkins.Chosen : skin.Value;

        public Outfit Outfit => IsOwner ? Outfits.Chosen : outfit.Value;

        void Awake() => Wear(Outfit.Plain);

        public override void OnNetworkSpawn()
        {
            skin.OnValueChanged += OnChanged;
            outfit.OnValueChanged += OnChanged;
            if (IsOwner)
            {
                skin.Value = CameraSkins.Chosen;
                outfit.Value = Outfits.Chosen;
            }

            Dress(items);
            Wear(Outfit);
        }

        public override void OnNetworkDespawn()
        {
            skin.OnValueChanged -= OnChanged;
            outfit.OnValueChanged -= OnChanged;
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["skin"] = Skin.ToString();
            facts["outfit"] = Outfit.ToString();
        }

        void OnChanged(CameraSkin before, CameraSkin now) => Dress(items);

        void OnChanged(Outfit before, Outfit now) => Wear(now);

        /// <summary>For the camera that the player sees in first person, which is another one.</summary>
        public void Dress(HeldItems held) => held.Display.Wear(Skin);

        void Wear(Outfit chosen)
        {
            foreach (Clothes one in wardrobe)
            {
                one.model.SetActive(one.outfit == chosen);
            }
        }
    }
}
