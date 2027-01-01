using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// A wheelchair for anyone with the skeleton that all characters share. Nobody pushes it: it rolls by itself to wherever its
    /// rider goes. It only looks at how they move, so it is the same on every computer and changes nothing of how they move.
    /// <see cref="PhotographerBody.Skeleton.Sit"/> puts the rider on it.
    /// </summary>
    public sealed class Wheelchair : MonoBehaviour
    {
        /// <summary>Between both hip joints of who sits on it, from the ground below.</summary>
        public static readonly Vector3 Seat = new(0f, 0.50f, -0.04f);
        /// <summary>The right ankle, with the foot on the plate.</summary>
        public static readonly Vector3 Ankle = new(0.08f, 0.228f, 0.29f);
        /// <summary>The left wrist, when that hand has nothing to hold.</summary>
        public static readonly Vector3 Lap = new(-0.105f, 0.605f, 0.085f);

        // From ArtSource/Wheelchair/build_wheelchair.py.
        const float WheelRadius = 0.27f;
        const float CasterRadius = 0.055f;
        const float HalfTrack = 0.232f;
        const float WheelLean = 6f;
        static readonly Vector3 Fork = new(0.148f, 0f, 0.165f);

        const float Smooth = 10f;
        /// <summary>It turns this much towards where they go, when that isn't where they look.</summary>
        const float MostTurn = 35f;
        const float SteepestGround = 28f;
        const float NoseUp = 10f;
        /// <summary>Faster than this, in meters per second, is not rolling, but appearing in another place.</summary>
        const float FastestRoll = 25f;

        // The left one first.
        readonly Transform[] wheels = new Transform[2];
        readonly Transform[] forks = new Transform[2];
        readonly Transform[] casters = new Transform[2];
        readonly Quaternion[] wheelRest = new Quaternion[2];
        readonly Quaternion[] forkRest = new Quaternion[2];
        readonly Quaternion[] casterRest = new Quaternion[2];
        readonly float[] wheelSpeed = new float[2];
        readonly float[] wheelTurn = new float[2];
        readonly float[] forkTurn = new float[2];
        readonly float[] casterTurn = new float[2];
        Vector3 lastPlace;
        float lastYaw;
        bool isRolling;
        Vector3 going;
        float yawSpeed;
        float turned;
        Quaternion tilt = Quaternion.identity;

        /// <summary>How far the rider leans, in degrees: x is forward and y is to the right.</summary>
        public Vector2 Lean { get; private set; }

        /// <summary>How many degrees each big wheel has turned, the left one first. Forward is positive.</summary>
        public Vector2 Rolled => new(wheelTurn[0], wheelTurn[1]);

        /// <summary>How high above the ground someone is when they fall over with it.</summary>
        /// <param name="way">Where they fall to, in the direction of the chair: flat, and one meter long.</param>
        public static float LyingHeight(Vector3 way) => new Vector2(0.29f * way.x, (way.z > 0f ? 0.42f : 0.34f) * way.z).magnitude;

        void Awake()
        {
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "Left" : "Right";
                (wheels[i], wheelRest[i]) = Find(side + "Wheel");
                (forks[i], forkRest[i]) = Find(side + "Fork");
                (casters[i], casterRest[i]) = Find(side + "Caster");
            }
        }

        (Transform bone, Quaternion rest) Find(string bone)
        {
            foreach (Transform one in GetComponentsInChildren<Transform>(true))
            {
                if (one.name == bone)
                {
                    return (one, Quaternion.Inverse(transform.rotation) * one.rotation);
                }
            }

            throw new MissingReferenceException("The wheelchair needs the bone " + bone);
        }

        /// <summary>Moves the chair to how its rider moved in this frame. Call it every frame.</summary>
        /// <param name="rider">Where they are and where they look. The chair must be on a child of it.</param>
        /// <param name="isInAir">The wheels don't touch the ground.</param>
        /// <param name="isDown">They fell over, and something else turns the chair.</param>
        /// <param name="isIndoors">On a flat floor, whatever the ground under it is like.</param>
        public void Ride(Transform rider, bool isInAir, bool isDown, float time, bool isIndoors = false)
        {
            time = Mathf.Max(time, 0.0001f);
            Vector3 step = isRolling ? rider.position - lastPlace : Vector3.zero;
            float turn = isRolling ? Mathf.DeltaAngle(lastYaw, rider.eulerAngles.y) : 0f;
            (lastPlace, lastYaw, isRolling) = (rider.position, rider.eulerAngles.y, true);
            step.y = 0f;
            if (step.magnitude > FastestRoll * time)
            {
                (step, turn) = (Vector3.zero, 0f);
            }

            float share = 1f - Mathf.Exp(-Smooth * time);
            going = Vector3.Lerp(going, Quaternion.Inverse(rider.rotation) * step / time, share);
            yawSpeed = Mathf.Lerp(yawSpeed, turn / time, share);

            turned = Mathf.LerpAngle(turned, isDown ? 0f : TurnTowards(going), 0.6f * share);
            Lean = Vector2.Lerp(Lean, isDown ? Vector2.zero
                : new Vector2(1.2f * going.z, Mathf.Clamp(1.2f * going.x + 0.03f * yawSpeed, -9f, 9f)), share);
            tilt = Quaternion.Slerp(tilt, isDown || isIndoors ? Quaternion.identity
                : isInAir ? Quaternion.AngleAxis(-NoseUp, Vector3.right) : Ground(rider), share);
            transform.localRotation = tilt * Quaternion.AngleAxis(turned, Vector3.up);
            Roll(isInAir || isDown, time);
        }

        /// <summary>To where they go, or away from it if they go backwards.</summary>
        static float TurnTowards(Vector3 way)
        {
            if (way.sqrMagnitude < 0.1f)
            {
                return 0f;
            }

            float angle = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(angle) > 112f)
            {
                angle -= 180f * Mathf.Sign(angle);
            }

            return Mathf.Clamp(angle, -MostTurn, MostTurn);
        }

        static Quaternion Ground(Transform rider)
        {
            if (!Physics.Raycast(rider.position + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.5f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                return Quaternion.identity;
            }

            Quaternion slope = Quaternion.FromToRotation(Vector3.up, Quaternion.Inverse(rider.rotation) * hit.normal);
            return Quaternion.RotateTowards(Quaternion.identity, slope, SteepestGround);
        }

        void Roll(bool isFree, float time)
        {
            Quaternion chair = transform.rotation;
            // What the wheels see: the chair may be turned away from where the rider looks.
            Vector3 along = Quaternion.AngleAxis(-turned, Vector3.up) * going;
            float yaw = yawSpeed * Mathf.Deg2Rad;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                // In the air they go on by themselves.
                wheelSpeed[i] = isFree ? wheelSpeed[i] * Mathf.Exp(-0.8f * time) : along.z - side * HalfTrack * yaw;
                wheelTurn[i] += wheelSpeed[i] / WheelRadius * Mathf.Rad2Deg * time;
                float lean = WheelLean * Mathf.Deg2Rad;
                var axle = new Vector3(Mathf.Cos(lean), side * Mathf.Sin(lean), 0f);
                wheels[i].rotation = chair * Quaternion.AngleAxis(wheelTurn[i] % 360f, axle) * wheelRest[i];

                // The small ones follow, like those of a shopping cart.
                Vector3 pulled = isFree ? Vector3.zero : along + new Vector3(Fork.z * yaw, 0f, -side * Fork.x * yaw);
                float speed = pulled.magnitude;
                if (speed > 0.15f)
                {
                    float way = Mathf.Atan2(pulled.x, pulled.z) * Mathf.Rad2Deg;
                    forkTurn[i] = Mathf.LerpAngle(forkTurn[i], way, 1f - Mathf.Exp(-5f * speed * time));
                }

                casterTurn[i] = (casterTurn[i] + speed / CasterRadius * Mathf.Rad2Deg * time) % 360f;
                Quaternion fork = chair * Quaternion.AngleAxis(forkTurn[i], Vector3.up);
                forks[i].rotation = fork * forkRest[i];
                casters[i].rotation = fork * Quaternion.AngleAxis(casterTurn[i], Vector3.right) * casterRest[i];
            }
        }
    }
}
