using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// A distraction that someone threw, in the air or on the ground. Every computer moves it along the same path, like a
    /// <see cref="Yogurt"/>. The host decides where it lands and what it does there.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class Distraction : NetworkBehaviour, IReportsFacts
    {
        /// <summary>How far Bigfoot and his dog hear the toy, in meters.</summary>
        public const float ToyReach = 38f;
        /// <summary>The toy squeaks this many times.</summary>
        public const int Squeaks = 4;
        public const float SqueakEvery = 1.3f;

        const float LongestFlight = 4f;
        const float ToyStays = 30f;
        // Long enough for the news to reach everyone.
        const float GoneAfter = 1.5f;
        // It is in the way of whoever threw it at their own feet for a moment.
        const float SlipperyAfter = 0.4f;
        const float FootOfPhotographer = 0.45f;
        const float FootOfBigFoot = 1.3f;
        const float StepHeight = 0.6f;
        const float SettleSpeed = 9f;
        const float GrowTime = 0.35f;
        const float SpinSpeed = 540f;

        struct Start : INetworkSerializeByMemcpy
        {
            public DistractionKind Kind;
            public ulong By;
            public Vector3 From;
            public Vector3 Velocity;
            /// <summary>Server time.</summary>
            public double At;
        }

        struct Rest : INetworkSerializeByMemcpy
        {
            public bool IsThere;
            public Vector3 Place;
            public float Turn;
        }

        static readonly List<Distraction> Everything = new();

        [SerializeField] DistractionArt art;

        readonly NetworkVariable<Start> start = new();
        readonly NetworkVariable<Rest> rest = new();
        Transform model;
        ParticleSystem glint;
        float handScale = 1f;
        double leftAt;
        float flown;
        float landedAt;
        int squeaked;
        bool isGone;

        /// <summary>Everything that was thrown and is still there.</summary>
        public static IReadOnlyList<Distraction> All => Everything;

        public DistractionKind Kind => start.Value.Kind;

        /// <summary>Who threw it.</summary>
        public ulong By => start.Value.By;

        public bool HasLanded => IsSpawned && rest.Value.IsThere && !isGone;

        /// <summary>How fast it leaves the hand of someone who looks that way. It goes up a bit, so it falls in an arc.</summary>
        public static Vector3 VelocityOf(DistractionKind kind, Vector3 looks)
        {
            // The cardboard is big and light, so it doesn't go far.
            float speed = kind == DistractionKind.Cutout ? 7f : 12.5f;
            return looks.normalized * speed + Vector3.up * 3.2f;
        }

        /// <summary>Only for the host, before it is spawned.</summary>
        public void Launch(DistractionKind kind, ulong by, Vector3 from, Vector3 velocity, double at) =>
            start.Reset(new Start { Kind = kind, By = by, From = from, Velocity = velocity, At = at });

        public override void OnNetworkSpawn()
        {
            Everything.Add(this);
            DistractionArt.Look look = art.Of(Kind);
            model = Instantiate(look.model, transform).transform;
            handScale = look.inHand;
            rest.OnValueChanged += OnLanded;
            SyncEvents.Raise(Kind + " " + NetworkObjectId + " thrown by player " + By);
            if (rest.Value.IsThere)
            {
                // Whoever joins later finds it on the ground.
                transform.SetPositionAndRotation(rest.Value.Place, Quaternion.Euler(0f, rest.Value.Turn, 0f));
                Shine();
                return;
            }

            transform.position = start.Value.From;
            model.localScale = Vector3.one * handScale;
            // See Yogurt: the clock of a client is behind, and the news of its landing would find it a meter away.
            double behind = IsServer ? 0 : NetworkManager.NetworkTimeSystem.ServerBufferSec;
            leftAt = System.Math.Min(start.Value.At - behind, NetworkManager.ServerTime.Time);
            Effects.PlayAt(art.toss, transform.position, 0.5f);
        }

        public override void OnNetworkDespawn()
        {
            rest.OnValueChanged -= OnLanded;
            Everything.Remove(this);
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["kind"] = Kind.ToString();
            facts["landed"] = rest.Value.IsThere ? Describe(rest.Value.Place) : "no";
        }

        static string Describe(Vector3 place) => Mathf.RoundToInt(place.x * 10f) + " " + Mathf.RoundToInt(place.z * 10f);

        void Update()
        {
            if (!IsSpawned || isGone)
            {
                return;
            }

            if (!rest.Value.IsThere)
            {
                Fly();
            }
            else
            {
                Settle();
                if (IsServer)
                {
                    Act();
                }
            }
        }

        // --- In the air ---

        void Fly()
        {
            Start path = start.Value;
            float time = Mathf.Clamp((float)(NetworkManager.ServerTime.Time - leftAt), flown, LongestFlight);
            Vector3 before = YogurtFlight.At(path.From, path.Velocity, flown);
            Vector3 now = YogurtFlight.At(path.From, path.Velocity, time);
            model.localScale = Vector3.one * Mathf.Lerp(handScale, 1f, time / GrowTime);
            RaycastHit hit = default;
            bool hits = now != before && YogurtFlight.Hits(before, now, out hit);
            if (hits)
            {
                // Not inside of what it hits. On the other computers it waits there until the host says where it stays.
                transform.position = hit.point;
                if (IsServer)
                {
                    Land(hit.point + hit.normal * 0.3f);
                }

                return;
            }

            flown = time;
            transform.position = now;
            var way = new Vector3(path.Velocity.x, 0f, path.Velocity.z);
            transform.rotation = (way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : Quaternion.identity)
                * Quaternion.Euler(flown * SpinSpeed, 0f, 0f);
            if (IsServer && time >= LongestFlight)
            {
                Land(now);
            }
        }

        /// <param name="near">Where it hit something. If that isn't the ground, it falls from there.</param>
        void Land(Vector3 near)
        {
            Vector3 place = near;
            if (Physics.Raycast(near + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, 30f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                place = ground.point;
            }

            // It looks away from whoever threw it, so the cardboard Bigfoot shows them its back.
            Vector3 way = start.Value.Velocity;
            rest.Value = new Rest { IsThere = true, Place = place, Turn = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg };
        }

        // Every computer notices it once.
        void OnLanded(Rest before, Rest now)
        {
            landedAt = Time.time;
            model.localScale = Vector3.one;
            SyncEvents.Raise(Kind + " " + NetworkObjectId + " landed at " + Describe(now.Place));
            Shine();
            if (Kind != DistractionKind.Toy)
            {
                Effects.PlayAt(art.land, now.Place, 0.7f);
            }
        }

        // --- On the ground ---

        /// <summary>For the people, who would step on it. Bigfoot doesn't look at the ground.</summary>
        void Shine()
        {
            if (Kind == DistractionKind.Banana)
            {
                // It settles together with the banana, which is still turning.
                glint = Instantiate(art.glint, transform);
            }
        }

        void Settle()
        {
            Rest there = rest.Value;
            if (transform.position != there.Place)
            {
                transform.position = Vector3.MoveTowards(transform.position, there.Place, SettleSpeed * Time.deltaTime);
            }

            transform.rotation = Quaternion.Slerp(Quaternion.Euler(0f, there.Turn, 0f), transform.rotation, Mathf.Exp(-16f * Time.deltaTime));
        }

        void Act()
        {
            float since = Time.time - landedAt;
            if (Kind == DistractionKind.Toy)
            {
                if (squeaked < Squeaks && since >= squeaked * SqueakEvery)
                {
                    squeaked++;
                    Squeak();
                }
                else if (since > ToyStays)
                {
                    NetworkObject.Despawn();
                }
            }
            else if (Kind == DistractionKind.Banana && since > SlipperyAfter)
            {
                CheckSteps();
            }
        }

        void Squeak()
        {
            SqueakRpc(squeaked);
            if (BigFoot.Current != null)
            {
                BigFoot.Current.HearToy(NetworkObjectId, rest.Value.Place);
            }

            if (Dog.Current != null)
            {
                Dog.Current.HearToy(rest.Value.Place);
            }
        }

        [Rpc(SendTo.Everyone)]
        void SqueakRpc(int number)
        {
            SyncEvents.Raise(Kind + " " + NetworkObjectId + " squeaks, " + number);
            Effects.PlayAt(art.squeak, transform.position, 1f);
        }

        void CheckSteps()
        {
            foreach (Photographer one in Photographer.All)
            {
                // Someone who jumps over it is safe.
                if (one.Stun.CanBeHit && one.Movement.Stance != Stance.Airborne && IsUnder(one.transform.position, FootOfPhotographer))
                {
                    Vector3 way = one.Movement.Velocity;
                    way.y = 0f;
                    one.Stun.Slip(way.sqrMagnitude > 0.1f ? way.normalized : one.transform.forward);
                    Slipped(one.Slot);
                    return;
                }
            }

            if (BigFoot.Current != null && IsUnder(BigFoot.Current.transform.position, FootOfBigFoot) && BigFoot.Current.Slip())
            {
                Slipped(-1);
            }
        }

        bool IsUnder(Vector3 feet, float reach)
        {
            Vector3 way = feet - rest.Value.Place;
            return Mathf.Abs(way.y) < StepHeight && new Vector2(way.x, way.z).sqrMagnitude < reach * reach;
        }

        void Slipped(int who)
        {
            SlippedRpc(who);
            Invoke(nameof(Leave), GoneAfter);
        }

        [Rpc(SendTo.Everyone)]
        void SlippedRpc(int who)
        {
            SyncEvents.Raise(Kind + " " + NetworkObjectId + (who < 0 ? " made Bigfoot slip" : " made player " + who + " slip"));
            Effects.PlayAt(art.slip, transform.position, 1f);
            Hide();
        }

        /// <summary>The dog ate it. Only on the host.</summary>
        public void Eaten()
        {
            EatenRpc();
            Invoke(nameof(Leave), GoneAfter);
        }

        [Rpc(SendTo.Everyone)]
        void EatenRpc()
        {
            SyncEvents.Raise(Kind + " " + NetworkObjectId + " eaten");
            Hide();
        }

        void Hide()
        {
            isGone = true;
            model.gameObject.SetActive(false);
            if (glint != null)
            {
                glint.gameObject.SetActive(false);
            }
        }

        void Leave()
        {
            if (IsSpawned)
            {
                NetworkObject.Despawn();
            }
        }
    }
}
