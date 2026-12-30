using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Everything yogurt leaves behind: drops in the air, puddles on the ground, empty cups and the blobs on whoever got it.
    /// It is only for show, so every computer makes its own.
    /// </summary>
    public sealed class YogurtSplash : MonoBehaviour
    {
        const float PuddleTime = 25f;
        const float CupTime = 20f;
        const float CupGravity = -14f;
        const float CupRadius = 0.1f;
        const float TrailDrops = 45f;

        sealed class Cup
        {
            public Transform Body;
            public Vector3 Velocity;
            public Vector3 Axis;
            public float Spin;
            public float Age = float.PositiveInfinity;
            public bool Lies;
        }

        /// <summary>The one in the scene, or null.</summary>
        public static YogurtSplash Current { get; private set; }

        [SerializeField] ParticleSystem drops;
        [Tooltip("One for each picture of a puddle.")]
        [SerializeField] ParticleSystem[] puddles;
        [SerializeField] Transform[] emptyCups;
        [Tooltip("The blobs that stick to someone.")]
        [SerializeField] ParticleSystem blobs;

        readonly List<Cup> cups = new();
        float trail;
        int nextCup;

        /// <summary>How many yogurts splashed since the scene started.</summary>
        public int Count { get; private set; }

        void Awake()
        {
            foreach (Transform one in emptyCups)
            {
                one.gameObject.SetActive(false);
                cups.Add(new Cup { Body = one });
            }
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Drops that fall behind a yogurt in the air. Call it every frame.</summary>
        public void Trail(Vector3 at, float seconds)
        {
            trail += seconds * TrailDrops;
            while (trail >= 1f)
            {
                trail--;
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.08f,
                    velocity = Random.insideUnitSphere * 0.7f,
                    startSize = Random.Range(0.05f, 0.13f),
                    startLifetime = Random.Range(0.3f, 0.55f),
                }, 1);
            }
        }

        /// <param name="way">Where it was going: flat, and one meter long.</param>
        /// <param name="number">Each yogurt has its own. It chooses the picture, so everyone sees the same puddle.</param>
        public void Splash(Vector3 point, Vector3 normal, Vector3 way, bool onSomeone, int number)
        {
            Count++;
            int amount = onSomeone ? 34 : 26;
            for (int i = 0; i < amount; i++)
            {
                Vector3 out_ = Vector3.ProjectOnPlane(Random.onUnitSphere, normal) * Random.Range(1.2f, 4.2f);
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.1f + Random.insideUnitSphere * 0.18f,
                    velocity = out_ + normal * Random.Range(1.5f, 5.5f) + way * (onSomeone ? 1.8f : 0.6f),
                    startSize = Random.Range(0.08f, 0.27f),
                    startLifetime = Random.Range(0.55f, 1f),
                }, 1);
            }

            var random = new System.Random(number * 7919);
            MakePuddle(point, normal, random, 1.7f);
            if (onSomeone)
            {
                // Some of it goes past them.
                MakePuddle(point + way * 1.6f, Vector3.up, random, 1.1f);
            }

            DropCup(point + normal * 0.15f, normal * 1.6f + Vector3.up * 3f - way * 1.4f + Random.insideUnitSphere * 0.8f);
        }

        void MakePuddle(Vector3 point, Vector3 normal, System.Random random, float size)
        {
            // What hits a body, or the air, ends on the ground below.
            Vector3 from = point + Vector3.up * 0.4f;
            bool isWall = normal.y < 0.5f;
            if (!isWall)
            {
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 6f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                {
                    return;
                }

                (point, normal) = (hit.point, hit.normal);
            }

            Quaternion turn = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up)
                * Quaternion.Euler(0f, 0f, (float)random.NextDouble() * 360f);
            puddles[random.Next(puddles.Length)].Emit(new ParticleSystem.EmitParams
            {
                position = point + normal * 0.045f,
                rotation3D = turn.eulerAngles,
                // A tree is narrow and round.
                startSize = size * (isWall ? 0.6f : 1f) * (0.85f + 0.3f * (float)random.NextDouble()),
                startLifetime = PuddleTime,
            }, 1);
        }

        void DropCup(Vector3 from, Vector3 velocity)
        {
            if (cups.Count == 0)
            {
                return;
            }

            Cup cup = cups[nextCup++ % cups.Count];
            cup.Body.gameObject.SetActive(true);
            cup.Body.SetPositionAndRotation(from, Random.rotation);
            cup.Velocity = velocity;
            cup.Axis = Random.onUnitSphere;
            cup.Spin = Random.Range(500f, 900f);
            cup.Age = 0f;
            cup.Lies = false;
        }

        void Update()
        {
            foreach (Cup cup in cups)
            {
                if (cup.Age > CupTime)
                {
                    continue;
                }

                cup.Age += Time.deltaTime;
                if (cup.Age > CupTime)
                {
                    cup.Body.gameObject.SetActive(false);
                }
                else if (!cup.Lies)
                {
                    Fall(cup, Time.deltaTime);
                }
            }
        }

        static void Fall(Cup cup, float seconds)
        {
            cup.Velocity += Vector3.up * (CupGravity * seconds);
            Vector3 step = cup.Velocity * seconds;
            cup.Body.Rotate(cup.Axis, cup.Spin * seconds, Space.World);
            if (step.sqrMagnitude > 0f && Physics.SphereCast(cup.Body.position, CupRadius, step.normalized, out RaycastHit hit, step.magnitude,
                1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                cup.Body.position = hit.point + hit.normal * (CupRadius + 0.005f);
                cup.Velocity = Vector3.Reflect(cup.Velocity, hit.normal) * 0.38f;
                cup.Spin *= 0.5f;
                if (hit.normal.y > 0.5f && cup.Velocity.magnitude < 1.1f)
                {
                    cup.Lies = true;
                    // It ends on its side.
                    Vector3 along = Vector3.ProjectOnPlane(cup.Body.up, hit.normal);
                    along = along.sqrMagnitude > 0.01f ? along.normalized : Vector3.Cross(hit.normal, Vector3.right).normalized;
                    cup.Body.SetPositionAndRotation(hit.point + hit.normal * (CupRadius * 0.95f) - along * CupRadius, Quaternion.LookRotation(hit.normal, along));
                }
            }
            else
            {
                cup.Body.position += step;
            }
        }

        /// <summary>Sticks blobs all over someone. Whoever asks destroys them.</summary>
        /// <param name="holder">They move with it.</param>
        /// <param name="feet">Where they stand.</param>
        public GameObject Cover(Transform holder, Transform feet, int seed)
        {
            ParticleSystem own = Instantiate(blobs, feet.position, feet.rotation);
            own.name = "YogurtBlobs";
            own.transform.SetParent(holder, true);
            own.Play();
            var random = new System.Random(seed);
            for (int i = 0; i < own.main.maxParticles; i++)
            {
                float height = Mathf.Lerp(0.35f, 1.62f, (i + (float)random.NextDouble()) / own.main.maxParticles);
                float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                float width = height > 1.4f ? 0.12f : height > 0.9f ? 0.19f : 0.13f;
                own.Emit(new ParticleSystem.EmitParams
                {
                    position = new Vector3(Mathf.Cos(angle) * width * 1.15f, height, Mathf.Sin(angle) * width),
                    startSize = Mathf.Lerp(0.12f, 0.26f, (float)random.NextDouble()),
                    startLifetime = 10000f,
                }, 1);
            }

            return own.gameObject;
        }
    }
}
