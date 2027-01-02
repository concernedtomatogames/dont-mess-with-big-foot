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
        // An explosion is many drops, and sticky puddles are made of several pictures.
        const int MostDrops = 420;
        const int MostPuddles = 40;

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

        static readonly RaycastHit[] Below = new RaycastHit[8];

        readonly List<Cup> cups = new();
        float trail;
        int nextCup;

        /// <summary>How many yogurts splashed since the scene started.</summary>
        public int Count { get; private set; }

        void Awake()
        {
            SetMost(drops, MostDrops);
            foreach (ParticleSystem one in puddles)
            {
                SetMost(one, MostPuddles);
            }

            foreach (Transform one in emptyCups)
            {
                one.gameObject.SetActive(false);
                cups.Add(new Cup { Body = one });
            }
        }

        static void SetMost(ParticleSystem system, int most)
        {
            ParticleSystem.MainModule main = system.main;
            main.maxParticles = most;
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
        /// <param name="tint">White leaves the color of plain yogurt.</param>
        public void Trail(Vector3 at, float seconds, Color tint)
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
                    startColor = tint,
                    startLifetime = Random.Range(0.3f, 0.55f),
                }, 1);
            }
        }

        /// <param name="way">Where it was going: flat, and one meter long.</param>
        /// <param name="number">Each yogurt has its own. It chooses the picture, so everyone sees the same puddle.</param>
        public void Splash(Vector3 point, Vector3 normal, Vector3 way, bool onSomeone, int number, YogurtKind kind, Color tint)
        {
            Count++;
            var random = new System.Random(number * 7919);
            if (YogurtRecipe.HitsEveryone(kind))
            {
                Explode(point, normal, random, tint, YogurtRecipe.Reach(kind) / YogurtRecipe.Reach(YogurtKind.Explosive));
                return;
            }

            int amount = onSomeone ? 34 : 26;
            for (int i = 0; i < amount; i++)
            {
                Vector3 out_ = Vector3.ProjectOnPlane(Random.onUnitSphere, normal) * Random.Range(1.2f, 4.2f);
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.1f + Random.insideUnitSphere * 0.18f,
                    velocity = out_ + normal * Random.Range(1.5f, 5.5f) + way * (onSomeone ? 1.8f : 0.6f),
                    startSize = Random.Range(0.08f, 0.27f),
                    startColor = tint,
                    startLifetime = Random.Range(0.55f, 1f),
                }, 1);
            }

            // A sticky one has its own puddle, see Spread.
            if (kind == YogurtKind.Plain)
            {
                MakePuddle(point, normal, random, 1.7f, tint);
                if (onSomeone)
                {
                    // Some of it goes past them.
                    MakePuddle(point + way * 1.6f, Vector3.up, random, 1.1f, tint);
                }
            }

            DropCup(point + normal * 0.15f, normal * 1.6f + Vector3.up * 3f - way * 1.4f + Random.insideUnitSphere * 0.8f);
        }

        /// <param name="size">Compared with an explosive yogurt.</param>
        void Explode(Vector3 point, Vector3 normal, System.Random random, Color tint, float size)
        {
            // A ball of yogurt that opens at once, and drops that fly far.
            for (int i = 0; i < 26; i++)
            {
                Vector3 out_ = Random.onUnitSphere;
                out_.y = Mathf.Abs(out_.y);
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.3f + out_ * 0.4f,
                    velocity = out_ * (Random.Range(4f, 8f) * size),
                    startSize = Random.Range(0.7f, 1.3f) * size,
                    startLifetime = Random.Range(0.3f, 0.55f),
                    startColor = i % 3 == 0 ? Color.white : tint,
                }, 1);
            }

            for (int i = 0; i < 120; i++)
            {
                Vector3 out_ = Random.onUnitSphere;
                out_.y = Mathf.Abs(out_.y) * 1.3f;
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = point + normal * 0.2f + out_ * 0.3f,
                    velocity = out_ * (Random.Range(3f, 11f) * size),
                    startSize = Random.Range(0.1f, 0.4f) * size,
                    startLifetime = Random.Range(0.7f, 1.4f),
                    startColor = tint,
                }, 1);
            }

            // On the ground, also when it hit the side of a stone or a tree.
            MakePuddle(point, Vector3.up, random, 2.6f * size, tint);
            for (int i = 0; i < 7; i++)
            {
                Vector3 away = Quaternion.Euler(0f, (i + (float)random.NextDouble()) * 360f / 7f, 0f) * Vector3.forward;
                MakePuddle(point + away * (size * Mathf.Lerp(1.6f, 3.6f, (float)random.NextDouble())), Vector3.up, random, size, tint, layer: 1 + i);
            }

            DropCup(point + normal * 0.15f, Vector3.up * 8f + Random.insideUnitSphere * 2f);
        }

        /// <summary>Someone comes out of the lake: a ring of drops, and a jet that follows them.</summary>
        /// <param name="way">Where they fly: flat, and one meter long.</param>
        /// <param name="tint">Turns the yogurt of the pictures into water.</param>
        public void SplashWater(Vector3 surface, Vector3 way, Color tint)
        {
            for (int i = 0; i < 110; i++)
            {
                bool isJet = i % 3 == 0;
                Vector3 out_ = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = surface + out_ * Random.Range(0f, 0.5f),
                    velocity = isJet
                        ? way * Random.Range(1f, 4f) + Vector3.up * Random.Range(5f, 9.5f) + out_ * 0.6f
                        : out_ * Random.Range(1.5f, 4f) + Vector3.up * Random.Range(2.5f, 6f),
                    startSize = Random.Range(0.08f, 0.34f),
                    startLifetime = Random.Range(0.6f, 1.2f),
                    // Darker, never lighter: white would be the pink of plain yogurt.
                    startColor = Color.Lerp(tint, tint * new Color(0.55f, 0.75f, 0.9f, 1f), Random.value),
                }, 1);
            }
        }

        /// <summary>A few drops of water, where a stone touches the lake or a foot comes out of it.</summary>
        public void Drip(Vector3 surface, Color tint, int amount)
        {
            for (int i = 0; i < amount; i++)
            {
                Vector3 out_ = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                drops.Emit(new ParticleSystem.EmitParams
                {
                    position = surface + out_ * 0.08f,
                    velocity = out_ * Random.Range(0.3f, 1.1f) + Vector3.up * Random.Range(1f, 2.8f),
                    startSize = Random.Range(0.06f, 0.17f),
                    startLifetime = Random.Range(0.3f, 0.6f),
                    startColor = Color.Lerp(tint, tint * new Color(0.55f, 0.75f, 0.9f, 1f), Random.value),
                }, 1);
            }
        }

        /// <summary>A big puddle of sticky yogurt.</summary>
        /// <param name="number">The one of its yogurt.</param>
        public void Spread(Vector3 middle, float radius, float seconds, int number, Color tint)
        {
            const int around = 8;
            var random = new System.Random(number * 7919);
            MakePuddle(middle, Vector3.up, random, radius * 1.5f, tint, seconds);
            for (int i = 0; i < around; i++)
            {
                Vector3 away = Quaternion.Euler(0f, (i + 0.4f * (float)random.NextDouble()) * 360f / around, 0f) * Vector3.forward;
                MakePuddle(middle + away * (radius * 0.62f), Vector3.up, random, radius * 0.75f, tint, seconds, 1 + i);
            }
        }

        /// <param name="layer">Pictures that lie on top of each other need different ones, or they flicker.</param>
        void MakePuddle(Vector3 point, Vector3 normal, System.Random random, float size, Color tint, float seconds = PuddleTime, int layer = 0)
        {
            // What hits a body, or the air, ends on the ground below.
            Vector3 from = point + Vector3.up * 0.4f;
            bool isWall = normal.y < 0.5f;
            if (!isWall)
            {
                if (!FindGround(from, size, out point, out normal))
                {
                    return;
                }
            }

            Quaternion turn = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up)
                * Quaternion.Euler(0f, 0f, (float)random.NextDouble() * 360f);
            puddles[random.Next(puddles.Length)].Emit(new ParticleSystem.EmitParams
            {
                position = point + normal * (0.045f + layer * 0.006f),
                rotation3D = turn.eulerAngles,
                // A tree is narrow and round.
                startSize = size * (isWall ? 0.6f : 1f) * (0.85f + 0.3f * (float)random.NextDouble()),
                startLifetime = seconds,
                startColor = tint,
            }, 1);
        }

        /// <summary>
        /// The ground below something wide. It asks in the middle and around it, because with only the slope of its middle, a
        /// puddle on a bump would stand out of the ground.
        /// </summary>
        public static bool FindGround(Vector3 from, float size, out Vector3 point, out Vector3 normal)
        {
            (point, normal) = (from, Vector3.up);
            if (!FindFlatGround(from, out RaycastHit middle))
            {
                return false;
            }

            (point, normal) = (middle.point, middle.normal);
            float reach = size * 0.35f;
            var around = new Vector3[4];
            var heights = new List<float> { point.y };
            for (int i = 0; i < around.Length; i++)
            {
                Vector3 away = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * reach;
                // An edge, like the one of the porch. There the middle has to be enough.
                if (!FindFlatGround(from + away, out RaycastHit hit) || Mathf.Abs(hit.point.y - point.y) > 0.6f + reach * 0.5f)
                {
                    return true;
                }

                around[i] = hit.point;
                heights.Add(hit.point.y);
            }

            normal = Vector3.Cross(around[0] - around[2], around[1] - around[3]).normalized;
            heights.Sort();
            // A stone in the middle sticks out of the puddle.
            point.y = heights[heights.Count / 2];
            return true;
        }

        /// <summary>
        /// The first thing below that is flat enough. On the steep side of a small stone, a puddle would stand up like a wall.
        /// </summary>
        static bool FindFlatGround(Vector3 from, out RaycastHit ground)
        {
            const float flat = 0.8f;
            ground = default;
            bool found = false;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, Below, 6f, 1 << Layers.World, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Below[i];
                bool isFlat = hit.normal.y >= flat;
                bool wasFlat = found && ground.normal.y >= flat;
                if (!found || (isFlat && !wasFlat) || (isFlat == wasFlat && hit.distance < ground.distance))
                {
                    (ground, found) = (hit, true);
                }
            }

            return found;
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
