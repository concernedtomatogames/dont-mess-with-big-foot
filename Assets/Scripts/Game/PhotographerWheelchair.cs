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
        [SerializeField] Figure figure;

        PhotographerMovement movement;
        PhotographerStun stun;

        /// <summary>It is part of their <see cref="Look"/>, which everyone gets from <see cref="PhotographerLook"/>.</summary>
        public bool IsUsed => figure.Look.InWheelchair;

        /// <summary>The one they sit on, or null if they go on foot.</summary>
        public Wheelchair Chair => figure.Chair;

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            stun = GetComponent<PhotographerStun>();
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["wheelchair"] = IsUsed.ToString();
        }

        void LateUpdate()
        {
            if (IsSpawned && IsUsed)
            {
                Chair.Ride(transform, movement.Stance == Stance.Airborne, stun.IsStunned, Time.deltaTime);
            }
        }
    }
}
