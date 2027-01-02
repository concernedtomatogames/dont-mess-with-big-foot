using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Turns the wheels of the van as it moves, and steers with the ones in front. It only looks at how the van moves, whatever
    /// moves it.
    /// </summary>
    [DefaultExecutionOrder(310)] // After VanTrips has moved the van.
    public sealed class VanWheels : MonoBehaviour
    {
        // From ArtSource/Van/shape.py.
        const float Radius = 0.39f;
        const float BetweenAxles = 3.56f;
        /// <summary>Less than a real one, or they would stick out of the body.</summary>
        const float MostSteer = 16f;
        const float SteerSmooth = 8f;
        /// <summary>Slower than this, in meters per second, it is only the engine that shakes it.</summary>
        const float Still = 0.3f;
        /// <summary>Faster than this it isn't driving, but appearing in another place.</summary>
        const float Fastest = 40f;

        // The front ones first.
        static readonly string[] Names = { "FrontLeft", "FrontRight", "BackLeft", "BackRight" };

        readonly Transform[] wheels = new Transform[Names.Length];
        readonly Quaternion[] rests = new Quaternion[Names.Length];
        Vector3 lastPlace;
        float lastHeading;
        float steer;

        /// <summary>How many degrees the wheels have turned since the van was made. Forward is positive.</summary>
        public float Rolled { get; private set; }

        void Awake()
        {
            for (int i = 0; i < Names.Length; i++)
            {
                wheels[i] = Find(Names[i]);
                rests[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;
            }

            (lastPlace, lastHeading) = (transform.position, transform.eulerAngles.y);
        }

        Transform Find(string bone)
        {
            foreach (Transform one in GetComponentsInChildren<Transform>(true))
            {
                if (one.name == bone)
                {
                    return one;
                }
            }

            throw new MissingReferenceException("The van needs the bone " + bone);
        }

        void LateUpdate() => Roll(Time.deltaTime);

        /// <summary>Turns them as much as the van moved since the last time.</summary>
        public void Roll(float time)
        {
            if (time <= 0f)
            {
                return;
            }

            Vector3 step = transform.position - lastPlace;
            float turn = Mathf.DeltaAngle(lastHeading, transform.eulerAngles.y);
            (lastPlace, lastHeading) = (transform.position, transform.eulerAngles.y);
            // Not up and down, which is how it shakes.
            step.y = 0f;
            float way = Vector3.Dot(step, transform.forward);
            float speed = Mathf.Abs(way) / time;
            if (speed is < Still or > Fastest)
            {
                (way, turn) = (0f, 0f);
            }

            Rolled += way / Radius * Mathf.Rad2Deg;
            float wanted = way == 0f ? 0f : Mathf.Atan(BetweenAxles * turn * Mathf.Deg2Rad / way) * Mathf.Rad2Deg;
            steer = Mathf.Lerp(steer, Mathf.Clamp(wanted, -MostSteer, MostSteer), 1f - Mathf.Exp(-SteerSmooth * time));
            for (int i = 0; i < wheels.Length; i++)
            {
                Quaternion steered = i < 2 ? Quaternion.AngleAxis(steer, Vector3.up) : Quaternion.identity;
                wheels[i].rotation = transform.rotation * steered * Quaternion.AngleAxis(Rolled % 360f, Vector3.right) * rests[i];
            }
        }
    }
}
