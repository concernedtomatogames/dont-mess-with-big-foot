using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess
{
    /// <summary>
    /// Yogurt, Bigfoot's dog: a small and cute alarm. The host's one decides and walks; the others copy its place and what it
    /// does. How that looks is in <see cref="DogBody"/>. The class isn't called like the dog, because a yogurt is something
    /// else here.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(DogBody))]
    public sealed class Dog : NetworkBehaviour, IReportsFacts
    {
        /// <summary>How far Bigfoot hears it, in meters.</summary>
        public const float BarkReach = 32f;

        const float SenseEvery = 0.2f;
        const float EyeHeight = 0.45f;
        const float TreatRange = 25f;
        const float TurnSpeed = 420f;
        // From the middle of Bigfoot to its own.
        const float PettingDistance = 1.75f;
        const float StepBackSpeed = 1f;

        struct Doing : INetworkSerializeByMemcpy
        {
            public DogState State;
            /// <summary>Server time.</summary>
            public double StartedAt;
        }

        /// <summary>The one in the match, or null.</summary>
        public static Dog Current { get; private set; }

        [SerializeField] DistractionArt art;

        readonly NetworkVariable<Doing> doing = new();
        // One bit for each place in the group.
        readonly NetworkVariable<int> friends = new();
        readonly DogMind mind = new();
        readonly List<Stranger> strangers = new();
        readonly HashSet<ulong> badTreats = new();

        NavMeshAgent agent;
        DogBody body;
        Distraction treat;
        float nextSense;
        bool hasPath;
        Vector3 wanted;

        public DogState State => doing.Value.State;

        /// <summary>Seconds since it started what it does now, on this computer's clock of the match.</summary>
        public float Since => (float)(NetworkManager.ServerTime.Time - doing.Value.StartedAt);

        /// <summary>Bigfoot could pet it now. Only the host knows.</summary>
        public bool IsFree => IsSpawned && !IsPuppet && mind.State is DogState.Follow or DogState.Wait;

        /// <inheritdoc cref="DogBody.Figure"/>
        public Transform Figure => body.Figure;

        /// <summary>How many times it barked in this match.</summary>
        public int Barks { get; private set; }

        /// <summary>For playtests: it stays where it is and notices nobody. Only on the host.</summary>
        public bool IsPuppet { get; private set; }

        /// <summary>How far it notices someone who moves like this, in meters. It has a good nose, so it doesn't have to look.</summary>
        public static float ReachFor(Stance stance) => stance switch
        {
            Stance.Crouching => 4.5f,
            Stance.Sprinting => 13f,
            _ => 9f,
        };

        /// <summary>It doesn't bark at this player.</summary>
        public bool IsFriendOf(Photographer who) => who.Slot >= 0 && (friends.Value & (1 << who.Slot)) != 0;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            body = GetComponent<DogBody>();
            agent.enabled = false;
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            friends.OnValueChanged += OnFriend;
            doing.OnValueChanged += OnDoing;
            if (!IsServer)
            {
                return;
            }

            agent.enabled = true;
            agent.updateRotation = false;
            mind.Barked += Bark;
            mind.Ate += FinishTreat;
        }

        public override void OnNetworkDespawn()
        {
            friends.OnValueChanged -= OnFriend;
            doing.OnValueChanged -= OnDoing;
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["state"] = State.ToString();
            facts["friends"] = friends.Value.ToString();
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || IsPuppet)
            {
                return;
            }

            if (Time.time >= nextSense)
            {
                nextSense = Time.time + SenseEvery;
                Sense();
                LookForTreat();
            }

            BigFoot master = BigFoot.Current;
            Transform home = master != null ? master.transform : transform;
            bool isBusy = master != null && master.State is BigFootState.Notice or BigFootState.Chase or BigFootState.Throw or BigFootState.Celebrate;
            DogState before = mind.State;
            mind.Think(Time.deltaTime, transform.position, home.position, home.rotation, master != null && master.WantsTheDog, isBusy, strangers);
            if (treat != null && before == DogState.Fetch && mind.State == DogState.Follow)
            {
                // It can't get there.
                badTreats.Add(treat.NetworkObjectId);
                treat = null;
            }

            Go();
            Tell(mind.State);
        }

        // --- What it perceives ---

        void Sense()
        {
            strangers.Clear();
            Vector3 eyes = transform.position + Vector3.up * EyeHeight;
            foreach (Photographer one in Photographer.All)
            {
                Vector3 feet = one.transform.position;
                if (one.Stun.CanBeHit && Vector3.Distance(transform.position, feet) < ReachFor(one.Movement.Stance)
                    && BigFootSenses.IsClear(eyes, feet + Vector3.up * 0.8f))
                {
                    strangers.Add(new Stranger { Id = one.OwnerClientId, Position = feet });
                }
            }
        }

        void LookForTreat()
        {
            if (treat != null && !treat.HasLanded)
            {
                treat = null;
                mind.LoseTreat();
            }

            if (treat != null || !mind.IsHungry)
            {
                return;
            }

            float best = TreatRange;
            foreach (Distraction one in Distraction.All)
            {
                float distance = Vector3.Distance(transform.position, one.transform.position);
                if (one.Kind == DistractionKind.Treat && one.HasLanded && distance < best && !badTreats.Contains(one.NetworkObjectId))
                {
                    best = distance;
                    treat = one;
                }
            }

            if (treat != null)
            {
                mind.SmellTreat(OnNavMesh(treat.transform.position));
            }
        }

        /// <summary>A toy squeaks there.</summary>
        public void HearToy(Vector3 place)
        {
            if (!IsPuppet && BigFootSenses.Hears(transform.position, place, Distraction.ToyReach))
            {
                mind.HearToy(OnNavMesh(place));
            }
        }

        // --- What it does ---

        void Bark(Vector3 at)
        {
            BarkRpc(Barks + 1);
            // Bigfoot understands where it points.
            Noises.Make(Vector3.Lerp(transform.position, at, 0.8f), BarkReach);
        }

        [Rpc(SendTo.Everyone)]
        void BarkRpc(int number)
        {
            Barks = number;
            body.Bark();
            SyncEvents.Raise("the dog barks, " + Barks);
            Effects.PlayAt(art.bark, transform.position, 1f);
        }

        void FinishTreat()
        {
            if (treat == null)
            {
                return;
            }

            mind.Befriend(treat.By);
            Photographer giver = Photographer.Of(treat.By);
            if (giver != null && giver.Slot >= 0)
            {
                friends.Value |= 1 << giver.Slot;
            }

            treat.Eaten();
            treat = null;
        }

        // Every computer notices it once.
        void OnFriend(int before, int now) => SyncEvents.Raise("the friends of the dog are " + now);

        void OnDoing(Doing before, Doing now)
        {
            if (now.State == DogState.Eat)
            {
                Effects.PlayAt(art.munch, transform.position, 0.9f);
            }
        }

        void Go()
        {
            if (mind.Speed > 0f)
            {
                agent.isStopped = false;
                agent.speed = mind.Speed;
                if (!hasPath || (wanted - mind.Goal).sqrMagnitude > 0.25f)
                {
                    wanted = mind.Goal;
                    hasPath = agent.SetDestination(OnNavMesh(mind.Goal));
                }
            }
            else
            {
                agent.isStopped = true;
                agent.velocity = Vector3.MoveTowards(agent.velocity, Vector3.zero, 30f * Time.deltaTime);
                hasPath = false;
                if (mind.State == DogState.Wait)
                {
                    MakeRoom(mind.Goal);
                }
            }

            Vector3 way = agent.velocity.sqrMagnitude > 0.2f ? agent.velocity : mind.Goal - transform.position;
            way.y = 0f;
            // At the heel it just stands there. Otherwise it looks at what it cares about.
            bool turns = way.sqrMagnitude > 0.04f && (mind.State != DogState.Follow || mind.Speed > 0f);
            if (turns)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), TurnSpeed * Time.deltaTime);
            }
        }

        /// <summary>At his heel it is too near to be petted, so it steps back until its head is under his hand.</summary>
        void MakeRoom(Vector3 master)
        {
            Vector3 away = transform.position - master;
            away.y = 0f;
            float missing = PettingDistance - away.magnitude;
            if (missing > 0.02f)
            {
                Vector3 way = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
                agent.Move(way * Mathf.Min(missing, StepBackSpeed * Time.deltaTime));
            }
        }

        void Tell(DogState state)
        {
            if (doing.Value.State != state)
            {
                doing.Value = new Doing { State = state, StartedAt = NetworkManager.ServerTime.Time };
            }
        }

        Vector3 OnNavMesh(Vector3 place)
        {
            foreach (float reach in new[] { 1.5f, 6f })
            {
                if (NavMesh.SamplePosition(place, out NavMeshHit hit, reach, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return transform.position;
        }

        // --- For playtests ---

        /// <summary>Takes its will away, or gives it back. Only on the host.</summary>
        public void MakePuppet(bool puppet)
        {
            IsPuppet = puppet;
            agent.isStopped = puppet;
            agent.velocity = Vector3.zero;
            hasPath = false;
            if (puppet)
            {
                Tell(DogState.Follow);
            }
        }

        /// <summary>Appears somewhere else.</summary>
        public void PutAt(Vector3 place, float turn)
        {
            agent.Warp(OnNavMesh(place));
            // Without this, the others would see it glide there.
            GetComponent<NetworkTransform>().Teleport(transform.position, Quaternion.Euler(0f, turn, 0f), transform.localScale);
            hasPath = false;
        }
    }
}
