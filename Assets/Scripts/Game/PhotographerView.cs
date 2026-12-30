using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// What a photographer sees and how they are seen: the first person camera on their own computer, and a simple body
    /// that crouches, bobs and looks around on everyone else's.
    /// </summary>
    [RequireComponent(typeof(PhotographerMovement))]
    public sealed class PhotographerView : NetworkBehaviour
    {
        const float CrouchTime = 0.12f;
        const float BobHeight = 0.05f;
        const float StepsPerMeter = 0.55f;

        [Tooltip("The bone of everything from the feet up. It gets shorter when crouching.")]
        [SerializeField] Transform body;
        [SerializeField] Transform head;

        PhotographerMovement movement;
        Camera view;
        float eyes = PhotographerMovement.StandingEyes;
        float eyesSpeed;
        float walked;
        Vector3 lastPosition;
        Vector3 bodyRest;
        Quaternion headRest;

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            bodyRest = body.localPosition;
            headRest = Quaternion.Inverse(transform.rotation) * head.rotation;
        }

        public override void OnNetworkSpawn()
        {
            lastPosition = transform.position;
            if (IsOwner)
            {
                view = Camera.main;
                // Their own body would block the view, but it must still cast a shadow.
                foreach (Renderer part in GetComponentsInChildren<Renderer>())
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
            walked += step.magnitude;
            float bob = Mathf.Abs(Mathf.Sin(walked * StepsPerMeter * Mathf.PI)) * BobHeight;

            // Bones point along their Y. The head keeps its size.
            float squash = eyes / PhotographerMovement.StandingEyes;
            body.localScale = new Vector3(1f, squash, 1f);
            body.localPosition = bodyRest + body.localRotation * Vector3.up * bob;
            head.localScale = new Vector3(1f, 1f / squash, 1f);
            head.rotation = transform.rotation * Quaternion.Euler(movement.Pitch * 0.7f, 0f, 0f) * headRest;

            if (view != null)
            {
                view.transform.SetPositionAndRotation(
                    transform.position + Vector3.up * (eyes + bob * 0.6f),
                    Quaternion.Euler(movement.Pitch, transform.eulerAngles.y, 0f));
            }
        }
    }
}
