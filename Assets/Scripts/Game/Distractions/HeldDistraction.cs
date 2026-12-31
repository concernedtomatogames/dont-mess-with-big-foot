using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// Shows the distraction that is in the hand, in the place of the photos: in front of the eyes of who carries it, and in
    /// the left hand of the body that the others see.
    /// </summary>
    [DefaultExecutionOrder(21)] // After PhotographerBody and FirstPersonView.
    [RequireComponent(typeof(DistractionHand), typeof(PhotographerBody))]
    public sealed class HeldDistraction : NetworkBehaviour
    {
        // Like FirstPersonView: small and close, so it never sinks into a tree.
        const float Scale = 0.5f;
        const float TakeTime = 0.2f;
        static readonly Vector3 InView = new(-0.200f, -0.190f, 0.360f);
        static readonly Vector3 OutOfView = new(-0.260f, -0.460f, 0.280f);
        static readonly Quaternion ViewTurn = Quaternion.Euler(6f, 158f, 4f);
        // From the chest, in the direction of the body.
        static readonly Vector3 AtTheChest = new(-0.200f, -0.060f, 0.300f);

        [SerializeField] DistractionArt art;

        DistractionHand hand;
        PhotographerBody body;
        PhotographerStun stun;
        CameraInHand cameraInHand;
        DistractionKind shown;
        GameObject model;
        float taken;

        /// <summary>For the playtests.</summary>
        public bool IsVisible => model != null && model.activeInHierarchy;

        void Awake()
        {
            hand = GetComponent<DistractionHand>();
            body = GetComponent<PhotographerBody>();
            stun = GetComponent<PhotographerStun>();
            cameraInHand = GetComponent<CameraInHand>();
        }

        public override void OnNetworkDespawn()
        {
            // The one in front of the eyes isn't a child of this.
            if (model != null)
            {
                Destroy(model);
            }
        }

        void LateUpdate()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (shown != hand.InHand)
            {
                Take(hand.InHand);
            }

            if (model == null)
            {
                return;
            }

            bool shows = !stun.IsSeenFromOutside && !(IsOwner && cameraInHand.IsAtTheEye);
            if (model.activeSelf != shows)
            {
                model.SetActive(shows);
            }

            if (!shows)
            {
                return;
            }

            taken = Mathf.MoveTowards(taken, 1f, Time.deltaTime / TakeTime);
            if (IsOwner)
            {
                PlaceInView();
            }
            else
            {
                PlaceInHand();
            }
        }

        void Take(DistractionKind kind)
        {
            shown = kind;
            taken = 0f;
            if (model != null)
            {
                Destroy(model);
                model = null;
            }

            if (kind == DistractionKind.None)
            {
                return;
            }

            DistractionArt.Look look = art.Of(kind);
            model = Instantiate(look.model, IsOwner ? Camera.main.transform : transform);
            model.transform.localScale = Vector3.one * (look.inHand * (IsOwner ? Scale : 1f));
            if (IsOwner)
            {
                foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
                {
                    part.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        void PlaceInView()
        {
            float up = Mathf.SmoothStep(0f, 1f, taken) * (1f - Mathf.SmoothStep(0f, 1f, cameraInHand.Raising));
            Vector3 place = Vector3.Lerp(OutOfView, InView, up);
            place.y += Mathf.Sin(Time.time * 1.6f) * 0.002f;
            model.transform.SetLocalPositionAndRotation(place * Scale, ViewTurn);
        }

        // The palm looks up, with the thing on it.
        void PlaceInHand()
        {
            PhotographerBody.Skeleton bones = body.Bones;
            Quaternion turn = bones.Root.rotation;
            Vector3 place = bones.Chest.position + turn * AtTheChest;
            model.transform.SetPositionAndRotation(place, turn);
            Vector3 wrist = place + turn * new Vector3(-0.010f, -0.030f, -0.090f);
            bones.Left.Reach(wrist, turn * Vector3.forward, turn * Vector3.down, wrist + turn * new Vector3(-0.35f, -0.7f, -0.4f));
            bones.Left.Curl(14f, 18f, 20f, 16f);
        }
    }
}
