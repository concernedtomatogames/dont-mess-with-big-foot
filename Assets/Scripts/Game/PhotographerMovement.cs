using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    public enum Stance : byte
    {
        Standing,
        Sprinting,
        Crouching,
        Airborne,
    }

    /// <summary>
    /// Walks, sprints, crouches and jumps. The player's own computer decides where they are, and the others copy it.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PhotographerMovement : NetworkBehaviour, IReportsFacts
    {
        public const float StandingEyes = 1.6f;
        public const float CrouchingEyes = 0.85f;
        const float StandingHeight = 1.75f;
        const float CrouchingHeight = 1.05f;
        const float JumpHeight = 0.95f;
        const float Gravity = -20f;
        const float GroundAcceleration = 28f;
        const float AirAcceleration = 8f;
        const float MaxPitch = 85f;
        const float TurnBackSpeed = 170f;
        const float ThoughtTime = 4f;

        readonly NetworkVariable<Stance> stance = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> pitch = new(writePerm: NetworkVariableWritePermission.Owner);

        CharacterController body;
        Vector3 velocity;
        float ownPitch;
        float yaw;
        bool goingBack;

        /// <summary>True while they walk back into the forest by themselves. See <see cref="ForestExit"/>.</summary>
        public bool IsGoingBack => goingBack;

        public Stance Stance => stance.Value;

        /// <summary>Where they look, up or down, in degrees. Positive is down.</summary>
        public float Pitch => IsOwner ? ownPitch : pitch.Value;

        /// <summary>Only the owner moves for real. Elsewhere this is zero.</summary>
        public Vector3 Velocity => velocity;

        public PlayerControls Controls { get; private set; }

        void Awake()
        {
            body = GetComponent<CharacterController>();
            body.enabled = false;
        }

        public override void OnNetworkSpawn()
        {
            // The others are moved by the network. A controller of their own would fight with it.
            body.enabled = IsOwner;
            yaw = transform.eulerAngles.y;
            if (IsOwner)
            {
                Controls = new PlayerControls();
                Controls.Enable();
            }
        }

        public override void OnNetworkDespawn()
        {
            Controls?.Disable();
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["stance"] = Stance.ToString();
        }

        void Update()
        {
            if (IsSpawned && IsOwner)
            {
                CheckTheExit();
                Look();
                Walk();
            }
        }

        void CheckTheExit()
        {
            ForestExit exit = ForestExit.Current;
            if (exit == null)
            {
                goingBack = false;
            }
            else if (goingBack)
            {
                goingBack = !exit.IsBack(transform.position);
            }
            else if (exit.IsLeaving(transform.position))
            {
                goingBack = true;
                if (Caption.Current != null)
                {
                    Caption.Current.Show(exit.Thought, ThoughtTime);
                }
            }
        }

        void Look()
        {
            if (goingBack)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, ForestExit.Current.WayIn, TurnBackSpeed * Time.deltaTime);
                ownPitch = Mathf.MoveTowards(ownPitch, 0f, TurnBackSpeed * Time.deltaTime);
            }
            else
            {
                Vector2 turn = Controls.LookDegrees(Time.deltaTime);
                yaw += turn.x;
                ownPitch = Mathf.Clamp(ownPitch - turn.y, -MaxPitch, MaxPitch);
            }

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            // The others can't notice less than a degree.
            if (Mathf.Abs(pitch.Value - ownPitch) > 1f)
            {
                pitch.Value = ownPitch;
            }
        }

        void Walk()
        {
            Vector2 wish = Vector2.ClampMagnitude(Controls.Move.ReadValue<Vector2>(), 1f);
            bool grounded = body.isGrounded;
            if (goingBack)
            {
                // First they turn, then they walk.
                wish = Mathf.Abs(Mathf.DeltaAngle(yaw, ForestExit.Current.WayIn)) < 45f ? Vector2.up : Vector2.zero;
            }

            bool crouching = (Controls.Crouch.IsPressed() && !goingBack) || (Stance == Stance.Crouching && !HasRoomToStand());
            // Only forward: running backwards while looking at Bigfoot would be too good.
            bool sprinting = !crouching && !goingBack && Controls.Sprint.IsPressed() && wish.y > 0.5f;
            SetHeight(crouching ? CrouchingHeight : StandingHeight);

            float speed = crouching ? Speeds.PhotographerCrouch : sprinting ? Speeds.PhotographerSprint : Speeds.PhotographerWalk;
            Vector3 target = transform.TransformDirection(new Vector3(wish.x, 0f, wish.y)) * speed;
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            flat = Vector3.MoveTowards(flat, target, (grounded ? GroundAcceleration : AirAcceleration) * Time.deltaTime);

            float vertical = velocity.y;
            if (grounded && vertical < 0f)
            {
                // Keeps the feet on the ground when walking down a slope.
                vertical = -3f;
            }

            if (grounded && !crouching && !goingBack && Controls.Jump.WasPressedThisFrame())
            {
                vertical = Mathf.Sqrt(-2f * Gravity * JumpHeight);
                grounded = false;
            }

            vertical += Gravity * Time.deltaTime;
            velocity = new Vector3(flat.x, vertical, flat.z);
            CollisionFlags hit = body.Move(velocity * Time.deltaTime);
            if ((hit & CollisionFlags.Above) != 0)
            {
                velocity.y = Mathf.Min(velocity.y, 0f);
            }

            // Pushing against a rock is not running.
            Vector3 real = body.velocity;
            velocity.x = real.x;
            velocity.z = real.z;

            stance.Value = !grounded && !body.isGrounded ? Stance.Airborne
                : crouching ? Stance.Crouching
                : sprinting ? Stance.Sprinting
                : Stance.Standing;
        }

        void SetHeight(float height)
        {
            if (!Mathf.Approximately(body.height, height))
            {
                body.height = height;
                body.center = new Vector3(0f, height / 2f, 0f);
            }
        }

        bool HasRoomToStand()
        {
            Vector3 top = transform.position + Vector3.up * (StandingHeight - body.radius);
            return !Physics.CheckSphere(top, body.radius * 0.9f, 1 << Layers.World, QueryTriggerInteraction.Ignore);
        }
    }
}
