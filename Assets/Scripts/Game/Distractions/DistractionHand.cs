using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DontMess
{
    /// <summary>
    /// The three distractions that a photographer carries. They choose one and throw it, and the host says if they had it.
    /// While one is in the hand, there is no hand for the photos, so they are tucked away.
    /// </summary>
    [DefaultExecutionOrder(-5)] // Before PhotoHand, so that one button puts this away and shows the photos.
    public sealed class DistractionHand : NetworkBehaviour, IReportsFacts
    {
        const float FromEyes = 0.45f;
        // How far the hand of someone may be from where the host sees them, for a slow connection.
        const float Slack = 3f;

        [SerializeField] Distraction prefab;

        readonly NetworkVariable<DistractionSet> carried = new();
        readonly NetworkVariable<int> chosen = new(-1, writePerm: NetworkVariableWritePermission.Owner);
        PhotographerMovement movement;
        PhotographerStun stun;
        CameraInHand cameraInHand;
        PhotoHand photos;
        // Only on the host: what they started without.
        DistractionKind missing;
        // Only on the host: they have already said what they packed.
        bool unpacked;

        /// <summary>The slot of what is in the hand, or -1. Everyone knows.</summary>
        public int Chosen => chosen.Value;

        public DistractionKind InHand => carried.Value[Chosen];

        /// <summary>The photos are tucked away.</summary>
        public bool IsHolding => InHand != DistractionKind.None;

        public DistractionKind this[int slot] => carried.Value[slot];

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            stun = GetComponent<PhotographerStun>();
            cameraInHand = GetComponent<CameraInHand>();
            photos = GetComponent<PhotoHand>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                missing = ChooseMissing();
                // The host saw them pack, so they never see anything else in their slots, however slow their connection is.
                DistractionSet packed = Studio.Current != null ? Studio.Current.BagOf(OwnerClientId) : default;
                Give(packed.IsFull ? packed : DistractionSet.Without(missing));
            }

            if (IsOwner && Progress.Player.Bag.IsFull)
            {
                UnpackRpc(Progress.Player.Bag);
            }
        }

        /// <summary>
        /// For whoever didn't come from the studio, or changed something while the van was leaving. Only once and before they throw
        /// anything, or it would be a bag without a bottom.
        /// </summary>
        [Rpc(SendTo.Server)]
        void UnpackRpc(DistractionSet bag, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == OwnerClientId && !unpacked && bag.IsFull && carried.Value.IsFull)
            {
                unpacked = true;
                Give(bag);
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            DistractionSet now = carried.Value;
            facts["slots"] = now.First + " " + now.Second + " " + now.Third;
            facts["hand"] = InHand.ToString();
        }

        // The first player goes without any of them, and each other one without the next.
        static DistractionKind ChooseMissing()
        {
            DistractionKind last = DistractionKind.None;
            foreach (Photographer one in Photographer.All)
            {
                if (one.TryGetComponent(out DistractionHand hand) && hand.missing != DistractionKind.None)
                {
                    last = hand.missing;
                }
            }

            return last != DistractionKind.None
                ? DistractionSet.After(last)
                : (DistractionKind)Random.Range((int)DistractionKind.Toy, (int)DistractionKind.Treat + 1);
        }

        /// <summary>Fills the three slots. Only on the host.</summary>
        public void Give(DistractionSet set) => carried.Value = set;

        void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (stun.IsStunned)
            {
                Choose(-1);
                return;
            }

            PlayerControls controls = movement.Controls;
            for (int slot = 0; slot < DistractionSet.Slots; slot++)
            {
                if (controls.Slots[slot].WasPressedThisFrame() && carried.Value[slot] != DistractionKind.None)
                {
                    // The same button puts it away.
                    Choose(Chosen == slot ? -1 : slot);
                }
            }

            if (controls.Photos.WasPressedThisFrame() && !cameraInHand.IsRaised)
            {
                Choose(-1);
            }

            // At the eye these buttons are for the camera, and while looking at the photos, for them.
            if (cameraInHand.IsRaised || photos.IsLooking)
            {
                return;
            }

            int step = (controls.Next.WasPressedThisFrame() ? 1 : 0) - (controls.Previous.WasPressedThisFrame() ? 1 : 0);
            if (step != 0)
            {
                Choose(carried.Value.Next(IsHolding ? Chosen : -1, step));
            }

            if (!IsHolding)
            {
                return;
            }

            if (controls.Primary.WasPressedThisFrame())
            {
                Throw();
            }
            else if (Prompt.Current != null)
            {
                Prompt.Current.Show(controls.NameOf(controls.Primary), GameText.Throw);
            }
        }

        void Choose(int slot)
        {
            if (chosen.Value != slot)
            {
                chosen.Value = slot;
            }
        }

        void Throw()
        {
            Transform eyes = Camera.main.transform;
            Vector3 from = eyes.position + eyes.forward * FromEyes;
            // Not through a wall in front of their nose.
            if (Physics.Linecast(eyes.position, from, 1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                from = eyes.position;
            }

            ThrowRpc(Chosen, from, eyes.forward);
            Choose(-1);
        }

        [Rpc(SendTo.Server)]
        void ThrowRpc(int slot, Vector3 from, Vector3 looks, RpcParams rpc = default)
        {
            DistractionSet now = carried.Value;
            DistractionKind kind = now[slot];
            if (rpc.Receive.SenderClientId != OwnerClientId || kind == DistractionKind.None || stun.IsStunned
                || Vector3.Distance(from, transform.position + Vector3.up) > Slack)
            {
                return;
            }

            now[slot] = DistractionKind.None;
            carried.Value = now;
            Distraction thrown = Instantiate(prefab, from, Quaternion.identity);
            thrown.name = prefab.name;
            thrown.Launch(kind, OwnerClientId, from, Distraction.VelocityOf(kind, looks), NetworkManager.ServerTime.Time);
            thrown.NetworkObject.Spawn(true);
        }
    }
}
