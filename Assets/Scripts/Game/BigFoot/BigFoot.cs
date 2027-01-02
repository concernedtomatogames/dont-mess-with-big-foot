using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess
{
    /// <summary>
    /// Bigfoot. The host's one perceives, decides and walks; the others copy his place and what he is doing. How that looks
    /// is in <see cref="BigFootAnimation"/>.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(BigFootAnimation), typeof(BigFootLife))]
    public sealed partial class BigFoot : NetworkBehaviour, IReportsFacts
    {
        const float SenseEvery = 0.1f;
        const float TurnSpeed = 170f;
        const float TurnSpeedAngry = 330f;
        // A noise sounds the same to him for a while, so he doesn't turn at every step.
        const float ListenPause = 0.6f;
        // He aims at the chest of someone who stands.
        const float Chest = 0.95f;
        // Places closer than this are not worth the walk.
        const float ShortestWalk = 14f;
        // His foot is huge, but a photo further from its middle than this is safe.
        const float MostMiss = 0.6f;

        /// <summary>What he does now, for everyone.</summary>
        struct Doing : INetworkSerializeByMemcpy
        {
            public BigFootState State;
            /// <summary>Server time.</summary>
            public double StartedAt;
            public ulong Target;
            public bool HasTarget;
        }

        /// <summary>The one in the match, or null.</summary>
        public static BigFoot Current { get; private set; }

        [SerializeField] Yogurt yogurtPrefab;

        readonly NetworkVariable<Doing> doing = new();
        readonly NetworkVariable<Vector3> attention = new();
        readonly List<Sighting> sightings = new();
        readonly Dictionary<ulong, (Vector3 position, Vector3 velocity)> followed = new();
        readonly List<Vector3> places = new();
        readonly List<Vector3> firstPlaces = new();

        readonly YogurtSupply supply = new();

        NavMeshAgent agent;
        BigFootMind mind;
        BigFootAnimation figure;
        float nextSense;
        float nextListen;
        float lastSense;
        int thrown;
        // How fast he wants to go. Sticky yogurt slows him down.
        float pace;
        bool hasPath;
        Vector3 wanted;

        public BigFootState State => doing.Value.State;

        /// <summary>Seconds since he started what he does now, on this computer's clock of the match.</summary>
        public float Since => (float)(NetworkManager.ServerTime.Time - doing.Value.StartedAt);

        /// <summary>What he looks at.</summary>
        public Vector3 Attention => attention.Value;

        /// <summary>Who he is after, or null.</summary>
        public Photographer Target => doing.Value.HasTarget ? Photographer.Of(doing.Value.Target) : null;

        /// <summary>How fast he goes, measured on this computer.</summary>
        public float Speed => figure.Speed;

        /// <summary>What he does when nobody bothers him. Only on the host.</summary>
        public BigFootLife Life { get; private set; }

        float Sight => BigFootSenses.SightAt(MatchClock.Current != null ? MatchClock.Current.Hour : DayTime.Start) * Life.Eyes;

        /// <summary>The special yogurts that he carries, ready or not. Only on the host.</summary>
        public int SpecialYogurts => supply.Sticky + supply.Explosive + supply.Waiting;

        /// <summary>The photographers have all the proof and want to leave, so he only throws giant yogurts.</summary>
        public bool IsBerserk => MatchFlow.Current != null && MatchFlow.Current.IsSpawned && MatchFlow.Current.Stage == MatchStage.Finale;

        /// <summary>For playtests: he stays where he is and notices nobody. Only on the host.</summary>
        public bool IsPuppet { get; private set; }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            figure = GetComponent<BigFootAnimation>();
            Life = GetComponent<BigFootLife>();
            agent.enabled = false;
        }

        /// <summary>The places he likes, before he is spawned.</summary>
        /// <param name="first">The ones for the start of the day.</param>
        public void Knows(IEnumerable<Vector3> favorites, IEnumerable<Vector3> first)
        {
            places.AddRange(favorites);
            firstPlaces.AddRange(first);
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            if (!IsServer)
            {
                return;
            }

            agent.enabled = true;
            agent.updateRotation = false;
            attention.Value = transform.position + transform.forward * 5f;
            mind = Life.MakeMind(NextPlace, OnNavMesh);
            mind.Released += ThrowYogurt;
            mind.Stomped += RuinPhoto;
            Life.MadeYogurt += supply.Make;
            Noises.Made += OnNoise;
            lastSense = Time.time;
        }

        public override void OnNetworkDespawn()
        {
            Noises.Made -= OnNoise;
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["state"] = State.ToString();
            facts["target"] = Target != null ? Target.Slot.ToString() : "nobody";
        }

        void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            // What he has at the start depends on the hour, so it can't wait until he moves.
            if (MatchClock.Current != null)
            {
                supply.Reach(MatchClock.Current.Hour);
            }

            agent.speed = pace * (Yogurt.IsSticky(transform.position) ? Speeds.InStickyYogurt : 1f);
            if (IsPuppet)
            {
                return;
            }

            if (IsBerserk && !mind.IsBerserk)
            {
                Life.GoBerserk();
            }

            if (Time.time >= nextSense)
            {
                nextSense = Time.time + SenseEvery;
                Sense();
                LookForPhotos();
                LookForDistractions();
            }

            mind.Think(Time.deltaTime, transform.position, HasArrived(), sightings);
            Go();
            LookForPits();
            if (mind.State == BigFootState.Stomp && mind.Since < BigFootMoves.StompHit)
            {
                StepTowards(mind.Goal);
            }

            Tell(Life.Live(Time.deltaTime), mind.HasTarget, mind.Target);
        }

        // --- What he perceives ---

        void Sense()
        {
            float seconds = Mathf.Max(Time.time - lastSense, 0.01f);
            lastSense = Time.time;
            sightings.Clear();
            Vector3 eyes = transform.position + Vector3.up * BigFootSenses.EyeHeight;
            Vector3 looks = figure.Looks;
            float sight = Sight;
            mind.Patience = Photographer.All.Count == 1 ? BigFootMind.PatienceWithOne : 1f;
            // Which one he takes is only known when he throws it, but a slower one isn't worth another look.
            YogurtKind kind = IsBerserk ? YogurtKind.Giant : YogurtKind.Plain;
            foreach (Photographer one in Photographer.All)
            {
                Vector3 feet = one.transform.position;
                Vector3 velocity = followed.TryGetValue(one.OwnerClientId, out var before) ? (feet - before.position) / seconds : Vector3.zero;
                // The network moves them in small jumps.
                followed[one.OwnerClientId] = (feet, Vector3.Lerp(before.velocity, velocity, 0.5f));
                if (!one.Stun.CanBeHit)
                {
                    continue;
                }

                Stance stance = one.Movement.Stance;
                float speed = new Vector2(velocity.x, velocity.z).magnitude;
                float steps = Noises.OfSteps(stance, speed);
                if (steps > 0f)
                {
                    OnNoise(feet, steps);
                }

                float height = stance == Stance.Crouching ? PhotographerMovement.CrouchingEyes : PhotographerMovement.StandingEyes;
                float share = BigFootSenses.ShareSeen(eyes, looks, feet, height, sight);
                float distance = Vector3.Distance(transform.position, feet);
                sightings.Add(new Sighting
                {
                    Id = one.OwnerClientId,
                    Position = feet,
                    ShareSeen = share,
                    Suspicion = BigFootSenses.Suspicion(share, distance, stance, sight) * Life.Eyes,
                    CanHit = !HoldsFire && share > 0f && distance <= BigFootMind.ThrowRange && FacesTo(feet, 35f)
                        && YogurtFlight.IsClear(HandAtRelease(), Aim(one, kind, 0f, Vector2.zero), kind),
                });
            }
        }

        void LookForPhotos()
        {
            if (mind.Photo != 0)
            {
                DroppedPhoto wantedPhoto = DroppedPhoto.Find(mind.Photo);
                if (wantedPhoto == null || wantedPhoto.IsRuined)
                {
                    mind.LosePhoto();
                }

                return;
            }

            Vector3 eyes = transform.position + Vector3.up * BigFootSenses.EyeHeight;
            DroppedPhoto nearest = null;
            float best = float.PositiveInfinity;
            foreach (DroppedPhoto one in DroppedPhoto.All)
            {
                Vector3 place = one.transform.position;
                float distance = Vector3.Distance(transform.position, place);
                // Not the ones where his feet can't go, like on top of a rock.
                if (distance < best && !one.IsRuined && !one.IsFalling && mind.WantsPhoto(one.Photo.Id)
                    && BigFootSenses.SeesPhoto(eyes, figure.Looks, place, Sight) && NavMesh.SamplePosition(place, out _, 0.8f, NavMesh.AllAreas))
                {
                    (nearest, best) = (one, distance);
                }
            }

            if (nearest != null)
            {
                mind.FindPhoto(nearest.Photo.Id, nearest.transform.position);
            }
        }

        void OnNoise(Vector3 place, float reach)
        {
            if (!IsPuppet && Time.time >= nextListen && BigFootSenses.Hears(transform.position, place, reach * Life.Ears))
            {
                nextListen = Time.time + ListenPause;
                mind.Hear(OnNavMesh(BigFootSenses.Guess(transform.position, place, Random.insideUnitCircle)));
            }
        }

        bool FacesTo(Vector3 place, float degrees)
        {
            Vector3 way = place - transform.position;
            way.y = 0f;
            return Vector3.Angle(transform.forward, way) < degrees;
        }

        // --- Where he goes ---

        void Go()
        {
            if (mind.Speed > 0f)
            {
                agent.isStopped = false;
                pace = mind.Speed;
                bool runs = mind.Speed >= Speeds.BigFootRun;
                agent.acceleration = runs ? 16f : 6f;
                agent.autoBraking = !runs;
                // Compared with what he wanted before, because the agent's own destination may be a bit off.
                Vector3 goal = Goal;
                if (!hasPath || (wanted - goal).sqrMagnitude > 0.25f)
                {
                    wanted = goal;
                    hasPath = agent.SetDestination(OnNavMesh(goal));
                }
            }
            else
            {
                // Slides to a stop instead of freezing.
                agent.isStopped = true;
                agent.velocity = Vector3.MoveTowards(agent.velocity, Vector3.zero, 22f * Time.deltaTime);
                hasPath = false;
            }

            Vector3 looksAt = mind.Goal;
            Vector3 way = mind.Speed > 0f && agent.velocity.sqrMagnitude > 0.3f ? agent.velocity : looksAt - transform.position;
            way.y = 0f;
            // A rest is a rest: he doesn't turn to where he will go later.
            bool turns = way.sqrMagnitude > 0.04f && (mind.State != BigFootState.Wander || mind.Speed > 0f);
            if (turns && mind.State is not (BigFootState.Celebrate or BigFootState.Stomp or BigFootState.Slip or BigFootState.InPit))
            {
                float speed = mind.State is BigFootState.Chase or BigFootState.Notice or BigFootState.Throw ? TurnSpeedAngry : TurnSpeed;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), speed * Time.deltaTime);
            }

            Vector3 interest = mind.State == BigFootState.Wander ? transform.position + transform.forward * 8f : looksAt;
            if ((attention.Value - interest).sqrMagnitude > 0.09f)
            {
                attention.Value = interest;
            }
        }

        /// <summary>While his foot is in the air, he moves so that it comes down on the photo.</summary>
        void StepTowards(Vector3 photo)
        {
            Vector3 foot = figure.StompPoint;
            Vector3 way = photo - transform.position;
            way.y = 0f;
            // His foot isn't in the middle, so he doesn't look exactly at it.
            Quaternion facing = way.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(way) * Quaternion.Euler(0f, -Mathf.Atan2(foot.x, foot.z) * Mathf.Rad2Deg, 0f)
                : transform.rotation;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, TurnSpeedAngry * Time.deltaTime);
            Vector3 off = photo - transform.TransformPoint(foot);
            off.y = 0f;
            agent.Move(Vector3.ClampMagnitude(off, 1.8f * Time.deltaTime));
        }

        bool HasArrived() => hasPath && !agent.pathPending && agent.remainingDistance < Life.Closeness;

        Vector3 NextPlace(bool isEarly)
        {
            List<Vector3> places = isEarly && firstPlaces.Count > 0 ? firstPlaces : this.places;
            if (places.Count == 0)
            {
                return transform.position;
            }

            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector3 place = OnNavMesh(places[Random.Range(0, places.Count)] + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 4f);
                // Mostly not on the other side of the forest: whoever finds him wants to watch him for a while.
                float distance = Vector3.Distance(place, transform.position);
                if (distance > ShortestWalk && Random.value < Mathf.Lerp(1f, 0.15f, distance / 150f))
                {
                    return place;
                }
            }

            return OnNavMesh(places[Random.Range(0, places.Count)]);
        }

        Vector3 OnNavMesh(Vector3 place)
        {
            foreach (float reach in new[] { 1.5f, 6f, 20f })
            {
                if (NavMesh.SamplePosition(place, out NavMeshHit hit, reach, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return transform.position;
        }

        // --- What he does ---

        void Tell(BigFootState state, bool hasTarget, ulong target)
        {
            Doing now = doing.Value;
            if (now.State != state || now.HasTarget != hasTarget || (hasTarget && now.Target != target))
            {
                bool isNew = now.State != state;
                doing.Value = new Doing
                {
                    State = state,
                    HasTarget = hasTarget,
                    Target = hasTarget ? target : 0,
                    StartedAt = isNew ? NetworkManager.ServerTime.Time : now.StartedAt,
                };
            }
        }

        Vector3 HandAtRelease() => transform.TransformPoint(figure.ReleasePoint);

        /// <summary>Where someone will be when the yogurt gets there. He isn't perfect, so changing direction helps.</summary>
        Vector3 Aim(Photographer who, YogurtKind kind, float lead, Vector2 error)
        {
            Vector3 at = who.transform.position + Vector3.up * (who.Movement.Stance == Stance.Crouching ? 0.5f : Chest);
            Vector3 velocity = followed.TryGetValue(who.OwnerClientId, out var one) ? one.velocity : Vector3.zero;
            velocity.y = 0f;
            float time = YogurtFlight.Duration(HandAtRelease(), at, kind);
            time = YogurtFlight.Duration(HandAtRelease(), at + velocity * (time * lead), kind);
            return at + velocity * (time * lead) + new Vector3(error.x, 0f, error.y);
        }

        void ThrowYogurt()
        {
            Photographer target = Photographer.Of(mind.Target);
            if (target == null)
            {
                mind.Landed(false);
                return;
            }

            YogurtKind kind = IsBerserk ? YogurtKind.Giant : supply.Take(Random.value);
            Throw(Aim(target, kind, Random.Range(0.75f, 1.05f), Random.insideUnitCircle * 0.3f), kind);
        }

        void RuinPhoto()
        {
            DroppedPhoto photo = DroppedPhoto.Find(mind.Photo);
            // Someone may have taken it from under his foot.
            if (photo != null)
            {
                Vector3 off = photo.transform.position - transform.TransformPoint(figure.StompPoint);
                off.y = 0f;
                if (off.magnitude < MostMiss)
                {
                    photo.Ruin();
                }
            }
        }

        void Throw(Vector3 aim, YogurtKind kind)
        {
            Vector3 hand = HandAtRelease();
            Yogurt yogurt = Instantiate(yogurtPrefab, hand, transform.rotation);
            thrown++;
            yogurt.Launch(thrown, kind, hand, YogurtFlight.Velocity(hand, aim, kind), NetworkManager.ServerTime.Time);
            yogurt.Landed += mind.Landed;
            yogurt.NetworkObject.Spawn(true);
        }

        // --- For playtests ---

        /// <summary>
        /// Takes his will away, or gives it back. A puppet only does what <see cref="Perform"/> says. Only on the host.
        /// </summary>
        public void MakePuppet(bool puppet)
        {
            IsPuppet = puppet;
            Life.StandUp();
            agent.isStopped = puppet;
            agent.updateRotation = false;
            agent.velocity = Vector3.zero;
            hasPath = false;
        }

        public void Perform(BigFootState state) => Tell(state, false, 0);

        /// <summary>The same, because of that photographer.</summary>
        public void Perform(BigFootState state, Photographer target) => Tell(state, true, target.OwnerClientId);

        /// <summary>Walks or runs there, as a puppet.</summary>
        public void WalkTo(Vector3 place, float speed)
        {
            agent.isStopped = false;
            pace = speed;
            agent.acceleration = 16f;
            agent.SetDestination(OnNavMesh(place));
            agent.updateRotation = true;
            agent.angularSpeed = TurnSpeedAngry;
        }

        /// <summary>Appears somewhere else.</summary>
        public void PutAt(Vector3 place, float turn)
        {
            agent.updateRotation = false;
            Life.StandUp();
            agent.Warp(OnNavMesh(place));
            // Without this, the others would see him glide there.
            GetComponent<NetworkTransform>().Teleport(transform.position, Quaternion.Euler(0f, turn, 0f), transform.localScale);
            attention.Value = transform.position + transform.forward * 8f;
        }

        public void ThrowAt(Vector3 point, YogurtKind kind) => Throw(point, kind);
    }
}
