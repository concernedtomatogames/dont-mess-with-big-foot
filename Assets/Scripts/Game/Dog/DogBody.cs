using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// How the dog looks while it does things, on every computer. Its model has no bones yet, so the whole dog hops, nods and
    /// wiggles like a toy.
    /// </summary>
    public sealed class DogBody : MonoBehaviour
    {
        // Beyond this nobody sees the difference, in meters.
        const float CareDistance = 60f;
        const float HopLength = 0.75f;
        const float HopHeight = 0.13f;
        const float BarkTime = 0.28f;

        [Tooltip("The model, with its feet at the origin.")]
        [SerializeField] Transform figure;

        Dog self;
        Vector3 lastPosition;
        float speed;
        float phase;
        float barkedAt = float.NegativeInfinity;

        /// <summary>How fast it goes, measured on this computer.</summary>
        public float Speed => speed;

        /// <summary>One bark: it jumps a little with each one.</summary>
        public void Bark() => barkedAt = Time.time;

        void Awake() => self = GetComponent<Dog>();

        void OnEnable() => lastPosition = transform.position;

        void LateUpdate()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            float seconds = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            // A jump to another place isn't speed.
            float now = step.magnitude > 1.5f ? speed : step.magnitude / seconds;
            speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-12f * seconds));
            phase = Mathf.Repeat(phase + speed * seconds / HopLength, 2f);
            Camera view = Camera.main;
            if (view != null && (view.transform.position - transform.position).sqrMagnitude < CareDistance * CareDistance)
            {
                Pose();
            }
        }

        void Pose()
        {
            float moves = Mathf.Clamp01(speed / 1.5f);
            float hop = Mathf.Sin(Mathf.Repeat(phase, 1f) * Mathf.PI);
            float height = hop * HopHeight * moves * Mathf.Lerp(0.6f, 1.3f, speed / Speeds.DogRun);
            // Nose up when it leaves the ground, and down when it lands.
            float pitch = -Mathf.Cos(Mathf.Repeat(phase, 1f) * Mathf.PI) * 9f * moves;
            float roll = Mathf.Sin(phase * Mathf.PI) * 4f * moves;
            float yaw = 0f;
            float squash = Mathf.Sin(Time.time * 3.2f) * 0.012f * (1f - moves);

            float bark = (Time.time - barkedAt) / BarkTime;
            if (bark < 1f)
            {
                float jump = Mathf.Sin(bark * Mathf.PI);
                height += jump * 0.09f;
                pitch -= jump * 16f;
                squash += jump * 0.05f;
            }

            switch (self.State)
            {
                case DogState.Eat:
                    pitch += 14f + Mathf.Sin(Time.time * 14f) * 6f;
                    break;
                case DogState.Play when moves < 0.5f:
                    // Pounces on it.
                    height += Mathf.Abs(Mathf.Sin(self.Since * 6f)) * 0.1f;
                    pitch += Mathf.Sin(self.Since * 6f) * 12f;
                    break;
                case DogState.Wait:
                    // So happy that everything moves with its tail.
                    yaw += Mathf.Sin(Time.time * 17f) * 7f;
                    roll += Mathf.Sin(Time.time * 17f + 1f) * 3f;
                    break;
            }

            figure.localPosition = new Vector3(0f, height, 0f);
            figure.localRotation = Quaternion.Euler(pitch, yaw, roll);
            figure.localScale = new Vector3(1f - squash * 0.5f, 1f + squash, 1f - squash * 0.5f);
        }
    }
}
