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
        /// <summary>Covered in yogurt, flying or on the ground. See <see cref="PhotographerStun"/>.</summary>
        Down,
    }

    /// <summary>
    /// Walks, sprints, crouches and jumps. The player's own computer decides where they are, and the others copy it.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PhotographerStun))]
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
        // How they fall when they are hit.
        const float KnockSpeed = 6.5f;
        const float KnockUp = 7f;
        const float SlideFriction = 9f;
        const float DownHeight = 0.7f;
        /// <summary>Seconds in the air when the lake throws them out.</summary>
        public const float TossTime = 1.1f;

        readonly NetworkVariable<Stance> stance = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<float> pitch = new(writePerm: NetworkVariableWritePermission.Owner);

        CharacterController body;
        PhotographerStun stun;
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
            stun = GetComponent<PhotographerStun>();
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
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (stun.IsStunned)
            {
                goingBack = false;
                Fall();
                return;
            }

            CheckTheExit();
            Look();
            Walk();
        }

        /// <summary>Sends them flying. Only on the owner's computer.</summary>
        /// <param name="direction">Flat, and one meter long.</param>
        public void Knock(Vector3 direction, YogurtKind kind)
        {
            velocity = direction * (KnockSpeed * YogurtRecipe.Push(kind)) + Vector3.up * (KnockUp * YogurtRecipe.Lift(kind));
            SetHeight(DownHeight);
            stance.Value = Stance.Down;
        }

        /// <summary>The lake throws them to this place. Only on the owner's computer.</summary>
        public void Toss(Vector3 to)
        {
            velocity = TossTo(to - transform.position);
            SetHeight(DownHeight);
            stance.Value = Stance.Down;
        }

        /// <summary>The speed to fly that far, and slide the last bit on the ground.</summary>
        public static Vector3 TossTo(Vector3 way)
        {
            var flat = new Vector3(way.x, 0f, way.z);
            // Distance = speed * time + speed² / (2 * friction).
            float speed = SlideFriction * (Mathf.Sqrt(TossTime * TossTime + 2f * flat.magnitude / SlideFriction) - TossTime);
            return flat.normalized * speed + Vector3.up * (way.y / TossTime - 0.5f * Gravity * TossTime);
        }

        void Fall()
        {
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            bool lands = body.isGrounded && velocity.y < 0f;
            if (lands)
            {
                flat = Vector3.MoveTowards(flat, Vector3.zero, SlideFriction * Time.deltaTime);
            }

            // One small bounce.
            float vertical = !lands ? velocity.y : velocity.y < -5f ? -0.3f * velocity.y : -3f;
            vertical += Gravity * Time.deltaTime;
            velocity = new Vector3(flat.x, vertical, flat.z);
            body.Move(velocity * Time.deltaTime);
            velocity = SlowedDown(velocity, body.velocity);
            stance.Value = Stance.Down;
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

            bool crouching = (Controls.Crouch.IsPressed() && !goingBack) || (Stance is Stance.Crouching or Stance.Down && !HasRoomToStand());
            bool sticks = grounded && Yogurt.IsSticky(transform.position);
            // Only forward: running backwards while looking at Bigfoot would be too good.
            bool sprinting = !crouching && !sticks && !goingBack && Controls.Sprint.IsPressed() && wish.y > 0.5f;
            SetHeight(crouching ? CrouchingHeight : StandingHeight);

            float speed = crouching ? Speeds.PhotographerCrouch : sprinting ? Speeds.PhotographerSprint : Speeds.PhotographerWalk;
            speed *= sticks ? Speeds.InStickyYogurt : 1f;
            Vector3 target = transform.TransformDirection(new Vector3(wish.x, 0f, wish.y)) * speed;
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            flat = Vector3.MoveTowards(flat, target, (grounded ? GroundAcceleration : AirAcceleration) * Time.deltaTime);

            float vertical = velocity.y;
            if (grounded && vertical < 0f)
            {
                // Keeps the feet on the ground when walking down a slope.
                vertical = -3f;
            }

            if (grounded && !crouching && !goingBack && !sticks && Controls.Jump.WasPressedThisFrame())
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

            velocity = SlowedDown(velocity, body.velocity);

            stance.Value = !grounded && !body.isGrounded ? Stance.Airborne
                : crouching ? Stance.Crouching
                : sprinting ? Stance.Sprinting
                : Stance.Standing;
        }

        /// <summary>
        /// The speed after bumping into something. Pushing against a rock is not running. And when Bigfoot walks into someone, the
        /// physics moves them out of his body at once: that must not become speed, or they would fly across the forest.
        /// </summary>
        /// <param name="real">How fast they really moved in this frame.</param>
        public static Vector3 SlowedDown(Vector3 wanted, Vector3 real)
        {
            float fastest = new Vector2(wanted.x, wanted.z).magnitude;
            Vector2 flat = Vector2.ClampMagnitude(new Vector2(real.x, real.z), fastest);
            return new Vector3(flat.x, wanted.y, flat.y);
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
