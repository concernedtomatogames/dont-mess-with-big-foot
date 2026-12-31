using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>The shots left in the camera. Only the van has more film. See <see cref="VanStop"/>.</summary>
    public sealed class Film : NetworkBehaviour, IReportsFacts
    {
        // Whoever takes the photos counts them, so the counter never waits for the host.
        // Until then it is unknown for everyone else.
        readonly NetworkVariable<int> left = new(Unknown, writePerm: NetworkVariableWritePermission.Owner);

        const int Unknown = -1;

        CameraInHand cameraInHand;

        public int Left => Mathf.Max(0, left.Value);

        /// <summary>The shots of this camera when it is full.</summary>
        public int Size => cameraInHand.Model.Film;

        public bool IsEmpty => Left <= 0;

        public bool IsFull => Left >= Size;

        void Awake() => cameraInHand = GetComponent<CameraInHand>();

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                left.Value = CameraModel.Of(CameraModel.Chosen).Film;
            }
        }

        /// <summary>Only for the owner.</summary>
        public void Use() => left.Value = Mathf.Max(0, Left - 1);

        /// <summary>Only for the owner.</summary>
        public void Refill() => left.Value = Size;

        public void ReportFacts(Dictionary<string, string> facts)
        {
            if (left.Value != Unknown)
            {
                facts["film"] = Left.ToString();
            }
        }
    }
}
