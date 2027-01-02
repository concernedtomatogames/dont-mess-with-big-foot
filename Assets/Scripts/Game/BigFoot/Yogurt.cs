using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// A yogurt in the air. Every computer moves it along the same path with the clock of the match, and the host decides
    /// what it hits. A sticky one stays as a puddle, also for whoever joins later.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class Yogurt : NetworkBehaviour, IReportsFacts
    {
        /// <summary>How far from its middle a puddle of sticky yogurt slows people, in meters.</summary>
        public const float PuddleRadius = 2f;
        /// <summary>How many seconds it stays.</summary>
        public const float PuddleTime = 30f;
        const float PuddleHeight = 0.8f;
        const float BlinksPerSecond = 7f;
        const float BodyRadius = 0.5f;
        const float LongestFlight = 2.2f;
        // Long enough for the news to reach everyone.
        const float GoneAfter = 1.5f;
        // How long a client waits for the host to say where it landed.
        const float Patience = 0.25f;
        // Short: if it missed, it has to jump ahead afterwards, and the news of a hit usually comes in time.
        const float PatienceAtPeople = 0.05f;

        struct Start : INetworkSerializeByMemcpy
        {
            public Vector3 From;
            public Vector3 Velocity;
            public double At;
            public int Number;
            public YogurtKind Kind;
        }

        struct Puddle : INetworkSerializeByMemcpy
        {
            public bool IsThere;
            public Vector3 Middle;
            /// <summary>Server time.</summary>
            public double At;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly List<Yogurt> Puddles = new();

        [SerializeField] Transform cup;
        [SerializeField] Renderer[] parts;
        [SerializeField] Color plain;
        [SerializeField] Color sticky;
        [SerializeField] Color explosive;

        readonly NetworkVariable<Start> start = new();
        readonly NetworkVariable<Puddle> puddle = new();
        MaterialPropertyBlock paint;
        // Server time, on this computer's clock.
        double leftAt;
        bool landed;
        float landedAt;
        float flown;
        float waits;
        bool waitedAtPeople;
        bool waitedAtGround;

        /// <summary>Only on the host: it ended, on someone or not.</summary>
        public event Action<bool> Landed;

        public YogurtKind Kind => start.Value.Kind;

        /// <summary>The puddles of sticky yogurt that are still there.</summary>
        public static IReadOnlyList<Yogurt> AllPuddles => Puddles;

        /// <summary>True if someone with their feet here is in a puddle of sticky yogurt.</summary>
        public static bool IsSticky(Vector3 feet)
        {
            foreach (Yogurt one in Puddles)
            {
                if (IsIn(one.puddle.Value.Middle, feet))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsIn(Vector3 puddle, Vector3 feet)
        {
            Vector3 way = feet - puddle;
            return Mathf.Abs(way.y) < PuddleHeight && new Vector2(way.x, way.z).sqrMagnitude < PuddleRadius * PuddleRadius;
        }

        /// <summary>Before it is spawned.</summary>
        public void Launch(int number, YogurtKind kind, Vector3 from, Vector3 velocity, double at) =>
            start.Reset(new Start { Number = number, Kind = kind, From = from, Velocity = velocity, At = at });

        public void ReportFacts(Dictionary<string, string> facts)
        {
            if (puddle.Value.IsThere)
            {
                Vector3 middle = puddle.Value.Middle;
                facts["puddle"] = $"{Mathf.RoundToInt(middle.x * 10f)} {Mathf.RoundToInt(middle.z * 10f)}";
            }
        }

        public override void OnNetworkSpawn()
        {
            puddle.OnValueChanged += OnPuddle;
            if (puddle.Value.IsThere)
            {
                // They joined after it landed.
                landed = true;
                HideCup();
                Spread();
                return;
            }

            Paint(ColorOf(Kind));
            cup.localScale = Vector3.one * YogurtRecipe.Size(Kind);
            transform.position = start.Value.From;
            // A client's clock of the match is always a bit behind the news, so that they arrive in time. If the yogurt followed that
            // clock, the news of its landing would find it a meter away. If this news is the one that came late, it starts further on.
            double behind = IsServer ? 0 : NetworkManager.NetworkTimeSystem.ServerBufferSec;
            leftAt = Math.Min(start.Value.At - behind, NetworkManager.ServerTime.Time);
            SyncEvents.Raise("yogurt " + start.Value.Number + " thrown");
        }

        public override void OnNetworkDespawn()
        {
            puddle.OnValueChanged -= OnPuddle;
            Puddles.Remove(this);
            if (IsServer && !landed)
            {
                Landed?.Invoke(false);
            }
        }

        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (landed)
            {
                if (IsServer && Time.time - landedAt > (puddle.Value.IsThere ? PuddleTime : GoneAfter))
                {
                    NetworkObject.Despawn();
                }

                return;
            }

            Start path = start.Value;
            float time = Mathf.Clamp((float)(NetworkManager.ServerTime.Time - leftAt), flown, LongestFlight);
            Vector3 before = YogurtFlight.At(path.From, path.Velocity, flown);
            Vector3 now = YogurtFlight.At(path.From, path.Velocity, time);
            if (IsServer)
            {
                flown = time;
                transform.position = now;
                CheckHits(before, now, time);
            }
            else if (waits > 0f)
            {
                waits -= Time.deltaTime;
            }
            else if (now != before && WaitsAt(before, now, out Vector3 stop))
            {
                transform.position = stop;
            }
            else
            {
                flown = time;
                transform.position = now;
            }

            // It turns forward while it flies.
            Vector3 way = path.Velocity;
            way.y = 0f;
            cup.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(40f + flown * 620f, 0f, 0f);
            if (Kind == YogurtKind.Explosive)
            {
                // A warning that everyone understands.
                Paint(Mathf.Repeat(flown * BlinksPerSecond, 1f) < 0.5f ? explosive : Color.white);
            }

            if (YogurtSplash.Current != null)
            {
                YogurtSplash.Current.Trail(transform.position, Time.deltaTime, Tint);
            }
        }

        /// <summary>
        /// Only the host knows what it hit. It would look odd to fly into the ground, or through someone, and splash a moment later, so
        /// the others wait there for the news. Only briefly at people: the host sees them a moment later than they see themselves, so
        /// it may say that they got away.
        /// </summary>
        bool WaitsAt(Vector3 before, Vector3 now, out Vector3 stop)
        {
            if (!waitedAtPeople && FindVictim(before, now, out stop) != null)
            {
                waitedAtPeople = true;
                waits = PatienceAtPeople;
                return true;
            }

            stop = now;
            if (!waitedAtGround && YogurtFlight.Hits(before, now, out RaycastHit hit))
            {
                waitedAtGround = true;
                waits = Patience;
                stop = hit.point;
                return true;
            }

            return false;
        }

        void CheckHits(Vector3 before, Vector3 now, float time)
        {
            Photographer victim = FindVictim(before, now, out Vector3 end);
            if (victim != null)
            {
                Land(end, Vector3.up, victim);
                return;
            }

            if (now != before && YogurtFlight.Hits(before, now, out RaycastHit hit))
            {
                Land(hit.point, hit.normal, null);
            }
            else if (time >= LongestFlight)
            {
                Land(now, Vector3.up, null);
            }
        }

        /// <param name="end">Where it touches them.</param>
        static Photographer FindVictim(Vector3 before, Vector3 now, out Vector3 end)
        {
            const int steps = 3;
            for (int i = 0; i <= steps; i++)
            {
                end = Vector3.Lerp(before, now, (float)i / steps);
                foreach (Photographer one in Photographer.All)
                {
                    if (one.Stun.CanBeHit && DistanceTo(one, end) < BodyRadius)
                    {
                        return one;
                    }
                }
            }

            end = now;
            return null;
        }

        /// <summary>Who gets it besides the one it touched, the nearest first.</summary>
        List<Photographer> FindNear(Vector3 splash)
        {
            var near = new List<Photographer>();
            foreach (Photographer one in Photographer.All)
            {
                if (one.Stun.CanBeHit && DistanceTo(one, splash) < YogurtRecipe.Reach(Kind) && BigFootSenses.IsClear(splash + Vector3.up * 0.2f, one.transform.position + Vector3.up * 0.5f))
                {
                    near.Add(one);
                }
            }

            near.Sort((one, other) => DistanceTo(one, splash).CompareTo(DistanceTo(other, splash)));
            return near;
        }

        /// <summary>From the middle of a person to a point.</summary>
        static float DistanceTo(Photographer who, Vector3 point)
        {
            float height = who.Movement.Stance == Stance.Crouching ? 0.9f : 1.6f;
            Vector3 way = point - who.transform.position;
            way.y -= Mathf.Clamp(way.y, 0.25f, height);
            return way.magnitude;
        }

        /// <param name="touched">Who it hit in the air, or null.</param>
        void Land(Vector3 point, Vector3 normal, Photographer touched)
        {
            landed = true;
            landedAt = Time.time;
            var victims = new List<Photographer>();
            if (touched != null)
            {
                victims.Add(touched);
            }

            if (touched == null || YogurtRecipe.HitsEveryone(Kind))
            {
                foreach (Photographer one in FindNear(point))
                {
                    if (one != touched && (victims.Count == 0 || YogurtRecipe.HitsEveryone(Kind)))
                    {
                        victims.Add(one);
                    }
                }
            }

            Vector3 way = Way;
            int slots = 0;
            foreach (Photographer one in victims)
            {
                one.Stun.Hit(YogurtRecipe.PushFrom(Kind, point, one.transform.position, way), Kind);
                slots |= 1 << one.Slot;
            }

            // What hits a body or a tree ends on the ground below.
            if (Kind == YogurtKind.Sticky && Physics.Raycast(point + normal * 0.3f + Vector3.up * 0.2f, Vector3.down, out RaycastHit ground, 6f,
                1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                puddle.Value = new Puddle { IsThere = true, Middle = ground.point, At = NetworkManager.ServerTime.Time };
            }

            if (MatchFlow.Current != null)
            {
                MatchFlow.Current.Splash(point);
            }

            SplashRpc(point, normal, slots);
            Landed?.Invoke(victims.Count > 0);
        }

        /// <summary>Where it was going: flat, and one meter long.</summary>
        Vector3 Way => new Vector3(start.Value.Velocity.x, 0f, start.Value.Velocity.z).normalized;

        void OnPuddle(Puddle before, Puddle now)
        {
            if (now.IsThere && !before.IsThere)
            {
                Spread();
            }
        }

        void Spread()
        {
            Puddles.Add(this);
            transform.position = puddle.Value.Middle;
            if (YogurtSplash.Current != null)
            {
                float left = PuddleTime - (float)(NetworkManager.ServerTime.Time - puddle.Value.At);
                YogurtSplash.Current.Spread(puddle.Value.Middle, PuddleRadius, Mathf.Clamp(left, 0.1f, PuddleTime), start.Value.Number, Tint);
            }
        }

        Color ColorOf(YogurtKind kind) => kind switch
        {
            YogurtKind.Sticky => sticky,
            YogurtKind.Explosive => explosive,
            _ => plain,
        };

        /// <summary>Turns the plain yogurt of the pictures into this kind.</summary>
        Color Tint => TintFor(ColorOf(Kind), plain);

        /// <summary>The tint that turns something painted in one color into another one.</summary>
        public static Color TintFor(Color wanted, Color painted)
        {
            (wanted, painted) = (wanted.linear, painted.linear);
            return new Color(Mathf.Min(wanted.r / painted.r, 1f), Mathf.Min(wanted.g / painted.g, 1f), Mathf.Min(wanted.b / painted.b, 1f)).gamma;
        }

        // Only the yogurt in the cup, not the cup.
        void Paint(Color color)
        {
            if (Kind == YogurtKind.Plain)
            {
                return;
            }

            paint ??= new MaterialPropertyBlock();
            paint.SetColor(BaseColor, color);
            foreach (Renderer part in parts)
            {
                Material[] materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i].name == "Yogurt")
                    {
                        part.SetPropertyBlock(paint, i);
                    }
                }
            }
        }

        void HideCup()
        {
            foreach (Renderer part in parts)
            {
                part.enabled = false;
            }
        }

        /// <param name="victims">One bit for the slot of each person it hit.</param>
        [Rpc(SendTo.Everyone)]
        void SplashRpc(Vector3 point, Vector3 normal, int victims)
        {
            landed = true;
            transform.position = puddle.Value.IsThere ? puddle.Value.Middle : point;
            HideCup();

            if (YogurtSplash.Current != null)
            {
                YogurtSplash.Current.Splash(point, normal, Way, victims != 0, start.Value.Number, Kind, Tint);
            }

            string who = "";
            for (int slot = 0; victims >> slot != 0; slot++)
            {
                who += (victims >> slot & 1) != 0 ? " " + slot : "";
            }

            SyncEvents.Raise(Kind + " yogurt " + start.Value.Number + (victims != 0 ? " hit player" + who : " missed"));
        }
    }
}
