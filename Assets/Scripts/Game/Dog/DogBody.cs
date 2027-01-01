using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// How the dog looks while it does things, on every computer. Its clips come from ArtSource/Dog/moves.py, and
    /// Assets/Editor/DistractionAssets.cs puts them in its animator.
    /// </summary>
    public sealed class DogBody : MonoBehaviour
    {
        public const string PaceName = "Pace";
        public const string RateName = "Rate";
        public const string MoveName = "Move";

        static readonly int PaceId = Animator.StringToHash(PaceName);
        static readonly int RateId = Animator.StringToHash(RateName);
        static readonly int Move = Animator.StringToHash(MoveName);
        static readonly int BarkOnce = Animator.StringToHash("Bark");
        static readonly int Wait = Animator.StringToHash("Wait");
        static readonly int Eat = Animator.StringToHash("Eat");
        static readonly int Play = Animator.StringToHash("Play");
        static readonly int Petted = Animator.StringToHash("Petted");

        // Beyond this nobody sees if it stands like the ground, in meters.
        const float CareDistance = 35f;
        const float MovesOver = 0.4f;
        const float BarkTime = 0.42f;
        // Between these speeds it goes from a trot to a run, in meters per second.
        const float TrotsUntil = 3.2f;
        const float RunsFrom = 4.3f;
        // Both clips of its legs take this long at their own pace, in seconds.
        const float Stride = 2f / 3f;
        // Faster than this its legs would be a blur, so at its top speed its paws slide a bit.
        const float MostRate = 3.8f;
        // His hand needs a moment to get there.
        const float HandArrives = 0.45f;
        const float MostSlope = 32f;

        [SerializeField] Animator animator;
        [Tooltip("How far it gets with each stride, in meters.")]
        [SerializeField] float trotStride;
        [SerializeField] float runStride;

        Dog self;
        Vector3 lastPosition;
        float speed;
        float barkedAt = float.NegativeInfinity;
        int playing;
        Quaternion slope = Quaternion.identity;
        float lift;

        /// <summary>How fast it goes, measured on this computer.</summary>
        public float Speed => speed;

        /// <summary>One bark. All of it takes part.</summary>
        public void Bark()
        {
            barkedAt = Time.time;
            // Again from the beginning, if it still moves from the last one.
            playing = BarkOnce;
            animator.CrossFadeInFixedTime(BarkOnce, 0.06f, 0, 0f);
        }

        /// <summary>From 0, standing, to 1, a trot, and 2, a run.</summary>
        public static float PaceAt(float speed) =>
            Mathf.Clamp01(speed / 1.2f) + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TrotsUntil, RunsFrom, speed));

        /// <summary>What can be seen of it, which stands on the real ground.</summary>
        public Transform Figure => animator.transform;

        void Awake() => self = GetComponent<Dog>();

        void OnEnable() => lastPosition = transform.position;

        void LateUpdate()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            Measure();
            float pace = PaceAt(speed);
            animator.SetFloat(PaceId, pace);
            float stride = Mathf.Lerp(trotStride, runStride, pace - 1f);
            // Standing still, it looks around at its own pace.
            animator.SetFloat(RateId, pace < 1f ? Mathf.Lerp(1f, 1.2f / stride * Stride, pace) : Mathf.Min(speed / stride * Stride, MostRate));
            Choose();
            LeanOnTheGround();
        }

        void Measure()
        {
            float seconds = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            // A jump to another place isn't speed.
            float now = step.magnitude > 1.5f ? speed : step.magnitude / seconds;
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-12f * seconds));
        }

        void Choose()
        {
            if (Time.time - barkedAt < BarkTime)
            {
                return;
            }

            int wanted = speed > MovesOver ? Move : self.State switch
            {
                DogState.Eat => Eat,
                DogState.Play => Play,
                DogState.Wait => IsPetted ? Petted : Wait,
                _ => Move,
            };
            if (playing != wanted)
            {
                playing = wanted;
                animator.CrossFadeInFixedTime(wanted, 0.18f);
            }
        }

        static bool IsPetted
        {
            get
            {
                BigFoot master = BigFoot.Current;
                return master != null && master.State == BigFootState.PetDog && master.Since is > HandArrives and < BigFootTricks.PetDog - HandArrives;
            }
        }

        /// <summary>
        /// On a hill all of it leans, so that no paw hangs in the air. The surface it walks on is flatter than the ground, and up to
        /// some 20 cm over it, so it also goes down to the real one.
        /// </summary>
        void LeanOnTheGround()
        {
            Camera view = Camera.main;
            if (view == null || (view.transform.position - transform.position).sqrMagnitude > CareDistance * CareDistance)
            {
                return;
            }

            Vector3 up = Vector3.up;
            float wanted = 0f;
            if (Physics.Raycast(transform.position + 0.5f * Vector3.up, Vector3.down, out RaycastHit ground, 1.2f, 1 << Layers.World, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(ground.normal, Vector3.up) < MostSlope)
            {
                up = ground.normal;
                wanted = ground.point.y - transform.position.y;
            }

            float share = 1f - Mathf.Exp(-10f * Time.deltaTime);
            slope = Quaternion.Slerp(slope, Quaternion.FromToRotation(Vector3.up, up), share);
            lift = Mathf.Lerp(lift, wanted, share);
            animator.transform.SetPositionAndRotation(transform.position + lift * Vector3.up, slope * transform.rotation);
        }
    }
}
