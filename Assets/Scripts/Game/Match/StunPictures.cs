using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// A picture of every fall, as the victim sees it from outside. The newspaper of a lost match shows the most embarrassing
    /// one: the one that scattered the most points.
    /// </summary>
    [DefaultExecutionOrder(210)] // After PhotographerStun has moved the camera out of their head.
    [RequireComponent(typeof(PhotographerStun), typeof(PhotoHand))]
    public sealed class StunPictures : NetworkBehaviour
    {
        // In the middle of the flight, upside down.
        const float TakenAt = 0.5f;
        // Far from the numbers of the photos of a match.
        const uint FirstNumber = 1u << 31;

        [SerializeField] CameraArt art;

        PhotographerStun stun;
        PhotoHand hand;
        int seen;
        int carried;

        void Awake()
        {
            stun = GetComponent<PhotographerStun>();
            hand = GetComponent<PhotoHand>();
        }

        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (!stun.IsStunned)
            {
                carried = 0;
                for (int i = 0; i < hand.Count; i++)
                {
                    carried += hand[i].Points;
                }

                return;
            }

            // The newspaper blames the yogurt, so a slip isn't for its front page.
            if (stun.Hits == seen || stun.Since < TakenAt || stun.IsSlip)
            {
                return;
            }

            seen = stun.Hits;
            ulong id = PhotoInfo.MakeId(OwnerClientId, FirstNumber + (uint)seen);
            RenderTexture image = PhotoCapture.Take(Camera.main, art.capture, Vector2.zero, null);
            hand.SendPicture(id, image);
            ReportRpc(id, carried);
        }

        [Rpc(SendTo.Server)]
        void ReportRpc(ulong id, int points, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == OwnerClientId && FrontPage.Current != null)
            {
                FrontPage.Current.Consider(id, points, GetComponent<Photographer>().Slot);
            }
        }
    }
}
