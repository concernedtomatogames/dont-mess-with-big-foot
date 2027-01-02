using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DontMess
{
    /// <summary>
    /// Bigfoot's own life: walks him through his <see cref="Routine"/>, and back to it after something bothers him. His
    /// <see cref="BigFootMind"/> still decides everything about people. It only asks here where to go when it is calm. Only the
    /// host uses it: the others see what he does in <see cref="BigFoot.State"/>.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class BigFootLife : MonoBehaviour
    {
        /// <summary>He is up again this long before he leaves.</summary>
        const float GetsUp = 0.8f;
        const float SitsDown = 0.7f;
        // Fast, because someone may have scared him.
        const float StandsUp = 0.28f;
        // A small hop, so his feet don't go through the front of the couch.
        const float Hop = 0.25f;
        const float TurnSpeed = 200f;
        const float StepSpeed = 1.3f;
        // He starts even if he couldn't get to the exact place.
        const float LongestSettling = 2f;
        // If his path ended further than this from the place, he can't get there.
        const float MostMiss = 2f;
        // When he is berserk he hardly stops between two runs.
        const float ShortestRest = 0.4f;
        // How often he goes back to something that was interrupted, and for how long at least.
        const int MostTries = 2;
        const float ShortestReturn = 8f;
        const float WalkCloseness = 1.2f;
        const float ExactCloseness = 0.45f;
        const float InterestCloseness = 1.7f;
        // So that the head of his dog is under his hand and not between his feet.
        const float DogCloseness = 2.1f;
        // A place to gather may be this many times further than the nearest one.
        const float MostWhim = 3f;
        /// <summary>
        /// The day starts with this many walks around the lake, about a minute and a half, so whoever comes from the van has time
        /// to find him there.
        /// </summary>
        public const int FirstWalks = 4;
        // He washes his feet in the water, and throws stones from the shore.
        const float InTheWater = -0.5f;
        const float OnTheShore = 0.5f;
        const int Stones = 3;
        const int Washes = 2;

        /// <summary>One thing that he does, with the walk to its place.</summary>
        sealed class Outing
        {
            public BigFootState Activity;
            public Vector3 Place;
            /// <summary>Where he does it, or null if anywhere around the place is good.</summary>
            public RoutineSpot Spot;
            /// <summary>He looks at the place itself, because there is something in it.</summary>
            public bool IsInterest;
            /// <summary>What he looks at while he does it, if it isn't in the place itself.</summary>
            public Vector3? Faces;
            /// <summary>Someone wants him to do it, so the hour doesn't matter.</summary>
            public bool IsAsked;
            public float Closeness;
            public float Seconds;
            public float Done;
            public int Tries;
            /// <summary>He got there.</summary>
            public bool IsThere;
            /// <summary>He is in the right place, and looks to the right side.</summary>
            public bool IsReady;
            public bool GaveUp;

            public float Left => Seconds - Done;

            public bool IsDone => GaveUp || Left < 0.5f;
        }

        readonly Routine routine = new();
        NavMeshAgent agent;
        BigFootMind mind;
        Func<bool, Vector3> walks;
        Func<Vector3, Vector3> onGround;
        Outing now;
        Outing next;
        RoutineSpot lastGathered;
        Transform seat;
        float seated;
        bool onlyWalks;
        int firstWalks = FirstWalks;
        BigFootState nextAtTheLake;

        /// <summary>He has already got one of these for his next batch.</summary>
        public bool Has(Ingredient what) => routine.Has(what);

        /// <summary>He finished at the yogurt machine. For the ones that he carries.</summary>
        public event Action MadeYogurt;

        /// <summary>For playtests: he lives his life as if there were nobody around.</summary>
        public bool MindsNobody { get; set; }

        /// <summary>How close to his goal he wants to be.</summary>
        public float Closeness => now?.Closeness ?? WalkCloseness;

        /// <summary>He is in the place of the thing he does now, and does it.</summary>
        public bool IsBusy => now != null && IsThere() && now.IsReady && now.Left > GetsUp && !now.GaveUp;

        /// <summary>He just walks around, so this is a good moment for something small.</summary>
        public bool IsOnlyWalking => next == null && now is { Activity: BigFootState.Wander, IsInterest: false };

        /// <summary>How much of his sight is left for people, from 0 to 1.</summary>
        public float Eyes => MindsNobody ? 0f : !IsBusy ? 1f : now.IsInterest ? 0.5f : EyesWhile(now.Activity);

        /// <summary>How much of his hearing is left for people, from 0 to 1.</summary>
        public float Ears => MindsNobody ? 0f : !IsBusy ? 1f : now.IsInterest ? 0.5f : EarsWhile(now.Activity);

        public static float EyesWhile(BigFootState activity) => activity switch
        {
            BigFootState.Watering => 0.9f,
            BigFootState.MakingYogurt => 0.6f,
            BigFootState.WatchingTv => 0.4f,
            BigFootState.Dancing => 0.5f,
            BigFootState.Sleeping => 0f,
            // He only has eyes for the honey.
            BigFootState.Gathering => 0.7f,
            BigFootState.WashFeet or BigFootState.SkipStone => 0.7f,
            _ => 1f,
        };

        public static float EarsWhile(BigFootState activity) => activity switch
        {
            // The machine and the TV are loud.
            BigFootState.MakingYogurt => 0.5f,
            BigFootState.WatchingTv => 0.5f,
            BigFootState.Dancing => 0.6f,
            // Whoever crouches can get as close as they dare, but the shutter wakes him.
            BigFootState.Sleeping => 0.35f,
            _ => 1f,
        };

        void Awake() => agent = GetComponent<NavMeshAgent>();

        /// <summary>The mind that lives this life.</summary>
        /// <param name="walk">A place where he likes to go for a walk. It gets true for the first ones of the day.</param>
        /// <param name="ground">The nearest place where he can stand.</param>
        public BigFootMind MakeMind(Func<bool, Vector3> walk, Func<Vector3, Vector3> ground)
        {
            walks = walk;
            nextAtTheLake = Random.value < 0.5f ? BigFootState.WashFeet : BigFootState.SkipStone;
            onGround = ground;
            mind = new BigFootMind(NextPlace, RestTime);
            return mind;
        }

        /// <summary>
        /// He goes to this place and is interested in what is there for a while. If he is after someone he goes later, when he
        /// is calm again. Only for the host.
        /// </summary>
        /// <param name="how">What everyone sees him do there. <see cref="BigFootState.Wander"/> is standing and looking at it.</param>
        /// <param name="evenAngry">True if it is better than whoever he chases.</param>
        /// <returns>True if he goes now.</returns>
        public bool GoSee(Vector3 place, float seconds, BigFootState how = BigFootState.Wander, bool evenAngry = false) =>
            Begin(new Outing { Activity = how, Place = onGround(place), IsInterest = true,
                Closeness = how == BigFootState.PetDog ? DogCloseness : InterestCloseness, Seconds = seconds + GetsUp },
                evenAngry);

        /// <summary>What he went to see isn't there any more.</summary>
        public void LoseInterest()
        {
            if (next is { IsInterest: true })
            {
                next = null;
            }

            if (now is { IsInterest: true })
            {
                now.GaveUp = true;
                mind.ChangePlans(false);
            }
        }

        /// <summary>He goes to do one of the things of his routine, whatever the hour is. Only for the host.</summary>
        /// <returns>True if he goes now.</returns>
        public bool GoDo(BigFootState activity) => GoDo(activity, Routine.Seconds(activity, Random.value));

        public bool GoDo(BigFootState activity, float seconds)
        {
            if (now != null && now.Activity == activity && !now.IsInterest && !now.IsDone)
            {
                return true;
            }

            return GoDo(activity == BigFootState.Gathering ? NextToGather() : RoutineSpot.Nearest(activity, transform.position), seconds);
        }

        /// <summary>He does the thing of this place.</summary>
        public bool GoDo(RoutineSpot spot, float seconds)
        {
            if (spot == null)
            {
                return false;
            }

            Outing one = At(spot, seconds);
            one.IsAsked = true;
            return Begin(one, false);
        }

        /// <summary>His routine ends here: from now on he runs from place to place until he finds someone. Only for the host.</summary>
        public void GoBerserk()
        {
            next = null;
            Leave();
            now = Plan(true);
            mind.GoBerserk();
        }

        /// <summary>For playtests: he has done what he does now for long enough.</summary>
        public void Finish()
        {
            if (now != null)
            {
                now.Done = now.Seconds;
                mind.ChangePlans(false);
            }
        }

        /// <summary>For playtests: no activities, only walks.</summary>
        public void OnlyWalk()
        {
            onlyWalks = true;
            now = next = null;
            mind.ChangePlans(true);
        }

        bool Begin(Outing one, bool evenAngry)
        {
            next = one;
            return mind.ChangePlans(evenAngry);
        }

        Outing At(RoutineSpot spot, float seconds) => new()
        {
            Activity = spot.Activity, Spot = spot, Place = onGround(spot.transform.position), Closeness = ExactCloseness,
            Seconds = seconds + GetsUp,
        };

        // --- What the mind asks ---

        // Also after each interruption, so this is where he goes back to what he was doing.
        Vector3 NextPlace()
        {
            if (next != null)
            {
                Leave();
                (now, next) = (next, null);
                return now.Place;
            }

            if (now != null && GoesBack())
            {
                now.Tries++;
                now.Seconds = Mathf.Max(now.Left, ShortestReturn);
                now.Done = 0f;
                now.IsThere = now.IsReady = false;
                return now.Place;
            }

            Leave();
            now = Plan(mind is { IsBerserk: true });
            return now.Place;
        }

        float RestTime()
        {
            now.IsThere = true;
            Vector3 miss = now.Place - transform.position;
            miss.y = 0f;
            if (miss.magnitude > now.Closeness + MostMiss)
            {
                now.GaveUp = true;
                return 1f;
            }

            return now.Left;
        }

        bool GoesBack() =>
            !now.IsDone && now.Tries < MostTries && (now.Spot != null || now.IsInterest)
            && (now.IsInterest || now.IsAsked || Routine.IsTimeFor(now.Activity, Hour));

        /// <summary>He is done with it, for good.</summary>
        void Leave()
        {
            if (now == null)
            {
                return;
            }

            if (now.IsThere && !now.GaveUp && !now.IsInterest)
            {
                routine.Did(now.Activity);
                // Whoever scares him away in time saves someone from a special yogurt.
                if (now.Activity == BigFootState.Gathering && now.IsDone)
                {
                    routine.Gathered(now.Spot.Ingredient);
                    lastGathered = now.Spot;
                }
                else if (now.Activity == BigFootState.MakingYogurt && now.IsDone)
                {
                    routine.UsedEverything();
                    MadeYogurt?.Invoke();
                }
            }

            // Unless someone has just turned it on again for him.
            bool returns = next is { Activity: BigFootState.WatchingTv };
            if (now.Activity == BigFootState.WatchingTv && !returns && Television.Current != null)
            {
                Television.Current.TurnOff();
            }

            now = null;
        }

        Outing Plan(bool isBerserk)
        {
            if (isBerserk)
            {
                return new Outing { Activity = BigFootState.Wander, Place = walks(false), Closeness = WalkCloseness, Seconds = ShortestRest };
            }

            bool isEarly = firstWalks > 0 && !onlyWalks;
            firstWalks--;
            // On every second one. On the others he just walks, and then he may pet his dog.
            if (isEarly && firstWalks % 2 == 1 && AtTheLake(nextAtTheLake) is { } play)
            {
                nextAtTheLake = nextAtTheLake == BigFootState.WashFeet ? BigFootState.SkipStone : BigFootState.WashFeet;
                return play;
            }

            BigFootState activity = onlyWalks || isEarly ? BigFootState.Wander : routine.Next(Hour, DistanceTo, Random.value);
            float seconds = Routine.Seconds(activity, Random.value);
            return activity == BigFootState.Wander
                ? new Outing { Activity = activity, Place = walks(isEarly), Closeness = WalkCloseness, Seconds = seconds }
                : At(activity == BigFootState.Gathering ? NextToGather() : RoutineSpot.Nearest(activity, transform.position), seconds);
        }

        /// <summary>Something at the edge of the water, near one of the places of his first walks. Null if there is no lake.</summary>
        Outing AtTheLake(BigFootState activity)
        {
            bool washes = activity == BigFootState.WashFeet;
            if (Lake.Current == null || !Lake.Current.TryFindEdge(walks(true), washes ? InTheWater : OnTheShore, out Vector3 edge))
            {
                return null;
            }

            return new Outing
            {
                Activity = activity, Place = onGround(edge), Faces = Lake.Current.transform.position, Closeness = ExactCloseness,
                Seconds = (washes ? Washes * BigFootMoves.WashFeet : Stones * BigFootMoves.SkipStone) + GetsUp,
            };
        }

        /// <summary>For playtests: he goes to the lake and does this there.</summary>
        public void PlayAtTheLake(BigFootState activity) => Begin(AtTheLake(activity), false);

        /// <summary>
        /// Where he goes for something that he doesn't have yet. Not always the same place, because whoever knows where he goes
        /// can wait for him there.
        /// </summary>
        RoutineSpot NextToGather()
        {
            RoutineSpot best = null;
            float least = float.PositiveInfinity;
            foreach (RoutineSpot one in RoutineSpot.All)
            {
                if (one.Activity != BigFootState.Gathering || one == lastGathered || routine.Has(one.Ingredient))
                {
                    continue;
                }

                float effort = Vector3.Distance(one.transform.position, transform.position) * Random.Range(1f, MostWhim);
                if (effort < least)
                {
                    (best, least) = (one, effort);
                }
            }

            return best;
        }

        float DistanceTo(BigFootState activity)
        {
            RoutineSpot spot = activity == BigFootState.Gathering ? NextToGather() : RoutineSpot.Nearest(activity, transform.position);
            return spot != null ? Vector3.Distance(spot.transform.position, transform.position) : float.PositiveInfinity;
        }

        static float Hour => MatchClock.Current != null ? MatchClock.Current.Hour : DayTime.Start;

        // --- In the place ---

        bool IsThere() => now.IsThere && mind.State == BigFootState.Wander && mind.Photo == 0 && mind.Speed == 0f;

        /// <summary>Every frame, after he has moved.</summary>
        /// <returns>What everyone sees him do.</returns>
        public BigFootState Live(float seconds)
        {
            if (now != null && IsThere())
            {
                now.Done += seconds;
                // At the end of a walk he just rests, wherever he looks.
                if (!now.IsReady && !now.GaveUp && (now.IsInterest || now.Spot != null || now.Faces != null))
                {
                    Settle(seconds);
                }
            }

            bool busy = IsBusy;
            if (busy && now.Activity == BigFootState.WatchingTv && Television.Current != null)
            {
                Television.Current.TurnOn();
            }

            Transform sitsOn = busy && now.Spot != null ? now.Spot.Seat : null;
            seat = sitsOn != null ? sitsOn : seat;
            Sit(sitsOn != null, seconds);
            return busy ? now.Activity : mind.State;
        }

        /// <summary>The last small steps, and he turns to what he will do.</summary>
        void Settle(float seconds)
        {
            Vector3 off = now.IsInterest ? Vector3.zero : now.Place - transform.position;
            off.y = 0f;
            agent.Move(Vector3.ClampMagnitude(off, StepSpeed * seconds));
            Vector3 way = now.IsInterest ? now.Place - transform.position : now.Faces is { } seen ? seen - transform.position : now.Spot.transform.forward;
            way.y = 0f;
            Quaternion facing = way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : transform.rotation;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, TurnSpeed * seconds);
            now.IsReady = (off.magnitude < 0.08f && Quaternion.Angle(transform.rotation, facing) < 3f) || now.Done > LongestSettling;
        }

        // The couch isn't on his map of the ground, so his agent waits in front of it.
        void Sit(bool sits, float seconds)
        {
            if (seat == null)
            {
                return;
            }

            seated = Mathf.MoveTowards(seated, sits ? 1f : 0f, seconds / (sits ? SitsDown : StandsUp));
            if (seated <= 0f)
            {
                StandUp();
                return;
            }

            agent.updatePosition = false;
            float share = Mathf.SmoothStep(0f, 1f, seated);
            transform.position = Vector3.Lerp(agent.nextPosition, seat.position, share) + Hop * Mathf.Sin(share * Mathf.PI) * Vector3.up;
            if (sits)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, seat.rotation, share);
            }
        }

        /// <summary>At once, for whoever moves him to another place.</summary>
        public void StandUp()
        {
            if (seat == null)
            {
                return;
            }

            seat = null;
            seated = 0f;
            transform.position = agent.nextPosition;
            agent.updatePosition = true;
        }
    }
}
