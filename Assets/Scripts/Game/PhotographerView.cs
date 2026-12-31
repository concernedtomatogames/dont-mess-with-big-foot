using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// The eyes of the photographer: the first person camera on their own computer. See <see cref="PhotographerBody"/> for
    /// how the others see them.
    /// </summary>
    [RequireComponent(typeof(PhotographerMovement), typeof(CameraInHand))]
    public sealed class PhotographerView : NetworkBehaviour
    {
        const float CrouchTime = 0.12f;
        const float BobHeight = 0.03f;

        /// <summary>How many steps they take in each meter.</summary>
        public const float Steps = 0.55f;

        PhotographerMovement movement;
        CameraInHand cameraInHand;
        Camera view;
        float eyes = PhotographerMovement.StandingEyes;
        float eyesSpeed;
        Vector3 lastPosition;

        /// <summary>How many meters they have walked. What they carry swings with it.</summary>
        public float Walked { get; private set; }

        /// <summary>From 0, standing, to 1, crouching.</summary>
        public float Crouch => Mathf.InverseLerp(PhotographerMovement.StandingEyes, PhotographerMovement.CrouchingEyes, eyes);

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            cameraInHand = GetComponent<CameraInHand>();
        }

        public override void OnNetworkSpawn()
        {
            lastPosition = transform.position;
            if (IsOwner)
            {
                view = Camera.main;
                // What they carry is very close.
                view.nearClipPlane = 0.05f;
                // Their own body would block the view, but it must still cast a shadow.
                foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
                {
                    part.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
        }

        // After the movement of this frame, and after the network moved the others.
        void LateUpdate()
        {
            if (!IsSpawned)
            {
                return;
            }

            bool crouching = movement.Stance == Stance.Crouching;
            float target = crouching ? PhotographerMovement.CrouchingEyes : PhotographerMovement.StandingEyes;
            eyes = Mathf.SmoothDamp(eyes, target, ref eyesSpeed, CrouchTime);

            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            Walked += step.magnitude;
            if (view != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(Walked * Steps * Mathf.PI)) * BobHeight;
                view.transform.SetPositionAndRotation(
                    transform.position + Vector3.up * (eyes + bob),
                    Quaternion.Euler(movement.Pitch, transform.eulerAngles.y, 0f) * Quaternion.Euler(cameraInHand.SeenShake));
                view.fieldOfView = cameraInHand.FieldOfView;
            }
        }
    }
}
