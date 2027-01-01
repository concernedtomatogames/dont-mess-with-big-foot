using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Whether a player goes in a wheelchair, whatever their character is. Everyone sees it, and it is only for the eyes: their
    /// speed, their size, their steps and what they see stay as they are on foot.
    /// </summary>
    [DefaultExecutionOrder(15)] // After everything has moved, and before PhotographerBody sits them down.
    public sealed class PhotographerWheelchair : NetworkBehaviour, IReportsFacts
    {
        [SerializeField] Wheelchair chair;

        readonly NetworkVariable<bool> uses = new(writePerm: NetworkVariableWritePermission.Owner);

        PhotographerMovement movement;
        PhotographerStun stun;

        /// <summary>
        /// What the person at this computer wants. Nobody can choose it yet: that comes with the characters, see 4.13 in TO-DO.md.
        /// "-wheelchair" chooses it for a playtest.
        /// </summary>
        public static bool IsChosen => LaunchOptions.Current.Has("wheelchair");

        public bool IsUsed => IsOwner ? IsChosen : uses.Value;

        /// <summary>The one they sit on, or null if they go on foot.</summary>
        public Wheelchair Chair => IsUsed ? chair : null;

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            stun = GetComponent<PhotographerStun>();
        }

        public override void OnNetworkSpawn()
        {
            uses.OnValueChanged += OnChanged;
            if (IsOwner)
            {
                uses.Value = IsChosen;
            }

            Show();
        }

        public override void OnNetworkDespawn() => uses.OnValueChanged -= OnChanged;

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["wheelchair"] = IsUsed.ToString();
        }

        void OnChanged(bool before, bool now) => Show();

        void Show() => chair.gameObject.SetActive(IsUsed);

        void LateUpdate()
        {
            if (IsSpawned && IsUsed)
            {
                chair.Ride(transform, movement.Stance == Stance.Airborne, stun.IsStunned, Time.deltaTime);
            }
        }
    }
}
