using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    // Someone who steps on a banana flies like after a yogurt, but not as far, and there is nothing on their lens.
    public sealed partial class PhotographerStun
    {
        /// <summary>How far it sends them, compared with a yogurt.</summary>
        const float SlipPush = 0.5f;

        readonly NetworkVariable<int> slips = new();
        // Which one of the hits was the last slip.
        readonly NetworkVariable<int> lastSlip = new();

        /// <summary>How many of <see cref="Hits"/> were only a slip. Those don't crack the camera.</summary>
        public int Slips => slips.Value;

        /// <summary>The last one of <see cref="Hits"/> was a slip.</summary>
        public bool IsSlip => Hits > 0 && lastSlip.Value == Hits;

        /// <summary>Only on the host.</summary>
        /// <param name="way">Where they were going: flat, and one meter long.</param>
        public void Slip(Vector3 way)
        {
            slips.Value++;
            lastSlip.Value = Hits + 1;
            fall.Value = new Fall { Hits = Hits + 1, Swims = Swims, At = NetworkManager.ServerTime.Time, Push = way * SlipPush };
            GetComponent<PhotoHand>().ScatterAll();
        }
    }
}
