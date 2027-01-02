using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>The boxes of the diagram "How he behaves" in GDD.md, and the moment in which he notices someone.</summary>
    public enum BigFootState : byte
    {
        /// <summary>His own life: he walks from place to place and rests. The things of his routine are at the end of this list.</summary>
        Wander,
        Suspicious,
        Notice,
        Chase,
        Throw,
        Celebrate,
        /// <summary>Ruins a photo that he found on the ground.</summary>
        Stomp,
        // What he does in his own life. For the mind they are all Wander. BigFootLife tells everyone which one it is.
        Watering,
        MakingYogurt,
        WatchingTv,
        Dancing,
        Sleeping,
        // With a cardboard Bigfoot or with his dog. For the mind they are Wander too.
        /// <summary>A cardboard Bigfoot is so handsome.</summary>
        Admire,
        /// <summary>A cardboard Bigfoot doesn't answer.</summary>
        Argue,
        PetDog,
        /// <summary>He stepped on a banana.</summary>
        Slip,
        /// <summary>Also a thing of his routine: he takes berries, honey or mushrooms for his yogurt.</summary>
        Gathering,
        /// <summary>He ran into a pit.</summary>
        InPit,
        /// <summary>They have the proof, so he goes berserk.</summary>
        Rage,
        // On the first walks of the day, at the edge of the lake. For the mind they are Wander too.
        WashFeet,
        SkipStone,
    }

    /// <summary>A photographer that Bigfoot could go after now.</summary>
    public struct Sighting
    {
        public ulong Id;
        public Vector3 Position;
        /// <summary>From <see cref="BigFootSenses.ShareSeen"/>.</summary>
        public float ShareSeen;
        /// <summary>From <see cref="BigFootSenses.Suspicion"/>.</summary>
        public float Suspicion;
        /// <summary>Nothing would stop a yogurt on its way there.</summary>
        public bool CanHit;
    }

    /// <summary>
    /// Decides what Bigfoot does. It doesn't touch the scene: it gets what he perceives and says where he goes, so it can
    /// be tested without one. Only the host has one.
    /// </summary>
    public sealed partial class BigFootMind
    {
        public const float ThrowRange = 14f;
        /// <summary>He doesn't get closer than this to anyone.</summary>
        public const float CloseEnough = 3.5f;
        /// <summary>He still knows where someone is for this long after they get out of sight.</summary>
        public const float Memory = 1.2f;
        /// <summary>His <see cref="Patience"/> with someone who plays alone, because nobody else can distract him.</summary>
        public const float PatienceWithOne = 0.6f;
        /// <summary>A glimpse of someone makes him look. At 1 he is sure.</summary>
        public const float Glimpse = 0.3f;

        /// <summary>He starts to stomp on a photo from this far.</summary>
        public const float StompReach = 1.3f;
        /// <summary>If he can't get to a photo in this time, he leaves it.</summary>
        public const float LongestPhotoWalk = 12f;

        const float Forgets = 0.2f;
        const float ThrowPause = 1.6f;
        const float ListenTime = 1.3f;
        const float LookTime = BigFootMoves.Search;
        const float LongestSearch = 14f;
        const float LongestChaseUnseen = 7f;
        const float LongestFlight = 2.5f;
        /// <summary>After he celebrates he is in a good mood, and pays less attention for a while.</summary>
        const float GoodMood = 5f;

        readonly Func<Vector3> nextPlace;
        readonly Func<float> restTime;
        readonly Dictionary<ulong, float> suspicion = new();
        readonly List<ulong> forgotten = new();
        readonly HashSet<ulong> donePhotos = new();

        float unseen;
        float pause;
        float mood;
        float rest;
        float lookingSince;
        bool searching;
        bool released;
        bool? hit;
        bool angry;
        float photoWalk;
        bool stomped;

        /// <param name="nextPlace">Where he wants to go next, when nothing worries him.</param>
        /// <param name="restTime">How many seconds he stays there.</param>
        public BigFootMind(Func<Vector3> nextPlace, Func<float> restTime)
        {
            this.nextPlace = nextPlace;
            this.restTime = restTime;
            Goal = nextPlace();
        }

        public BigFootState State { get; private set; } = BigFootState.Wander;

        /// <summary>Seconds since he started what he does now.</summary>
        public float Since { get; private set; }

        /// <summary>How long he looks for someone that he doesn't see any more, compared with usual.</summary>
        public float Patience { get; set; } = 1f;

        /// <summary>Who he is after, if <see cref="HasTarget"/>.</summary>
        public ulong Target { get; private set; }

        public bool HasTarget => State is BigFootState.Notice or BigFootState.Chase or BigFootState.Throw or BigFootState.Celebrate;

        /// <summary>Where he goes, or looks if he stands still.</summary>
        public Vector3 Goal { get; private set; }

        /// <summary>How fast he goes there. 0 is standing still.</summary>
        public float Speed { get; private set; }

        /// <summary>How sure he is that this person is there, from 0 to 1.</summary>
        public float SuspicionOf(ulong id) => suspicion.TryGetValue(id, out float value) ? value : 0f;

        /// <summary>Raised when the yogurt leaves his hand. Answer with <see cref="Landed"/>.</summary>
        public event Action Released;

        /// <summary>The photo on the ground that he goes to, or stomps on. 0 is none.</summary>
        public ulong Photo { get; private set; }

        /// <summary>Raised when his foot hits <see cref="Photo"/>.</summary>
        public event Action Stomped;

        /// <summary>True if he would go to this photo if he saw it now.</summary>
        public bool WantsPhoto(ulong id) => State == BigFootState.Wander && Photo == 0 && !IsBerserk && !IsCaptivated && !donePhotos.Contains(id);

        /// <summary>He sees a photo on the ground.</summary>
        public void FindPhoto(ulong id, Vector3 place)
        {
            if (WantsPhoto(id))
            {
                Photo = id;
                Goal = place;
                photoWalk = 0f;
                rest = 0f;
            }
        }

        /// <summary>Someone was faster and took it.</summary>
        public void LosePhoto()
        {
            if (State == BigFootState.Wander && Photo != 0)
            {
                GoHome();
            }
        }

        /// <summary>There is something better to do, so he asks again where to go. Not while he is busy with someone.</summary>
        /// <param name="evenAngry">Also if he is running after someone.</param>
        public bool ChangePlans(bool evenAngry)
        {
            if (State is not (BigFootState.Wander or BigFootState.Suspicious) && !(evenAngry && State == BigFootState.Chase))
            {
                return false;
            }

            suspicion.Clear();
            GoHome();
            return true;
        }

        /// <summary>Something made a noise at this place, or so he thinks.</summary>
        public void Hear(Vector3 place)
        {
            if (IsCaptivated)
            {
                return;
            }

            if (State == BigFootState.Wander || (State == BigFootState.Suspicious && searching))
            {
                Investigate(place);
            }
            else if (State == BigFootState.Suspicious)
            {
                // He was already on his way.
                Goal = place;
            }
        }

        /// <summary>The yogurt ended its flight.</summary>
        public void Landed(bool onSomeone)
        {
            if (State == BigFootState.Throw && released)
            {
                hit = onSomeone;
            }
        }

        /// <param name="position">Where he is.</param>
        /// <param name="arrived">True if he can't get any closer to <see cref="Goal"/>.</param>
        /// <param name="sightings">Everyone he could go after, seen or not.</param>
        public void Think(float seconds, Vector3 position, bool arrived, IReadOnlyList<Sighting> sightings)
        {
            Since += seconds;
            pause -= seconds;
            mood -= seconds;
            Watch(seconds, sightings);
            switch (State)
            {
                case BigFootState.Wander:
                    if (Photo != 0)
                    {
                        GoToPhoto(seconds, position);
                    }
                    else
                    {
                        Wander(seconds, arrived);
                    }

                    if (State == BigFootState.Wander && !Ignores(position, sightings))
                    {
                        LookForSomeone(position, sightings);
                    }

                    break;
                case BigFootState.Stomp:
                    StompOnPhoto();
                    break;
                case BigFootState.Slip:
                    LieThere();
                    break;
                case BigFootState.InPit:
                    SitInThePit();
                    break;
                case BigFootState.Rage:
                    if (Since >= BigFootTricks.Rage)
                    {
                        GoHome();
                    }

                    break;
                case BigFootState.Suspicious:
                    Search(seconds, arrived);
                    LookForSomeone(position, sightings);
                    break;
                case BigFootState.Notice:
                    Follow(sightings);
                    if (Since >= BigFootMoves.Notice)
                    {
                        Chase(Target);
                    }

                    break;
                case BigFootState.Chase:
                    RunAfter(seconds, position, arrived, sightings);
                    break;
                case BigFootState.Throw:
                    ThrowYogurt(sightings);
                    break;
                case BigFootState.Celebrate:
                    if (Since >= BigFootMoves.Celebrate)
                    {
                        suspicion.Clear();
                        mood = GoodMood;
                        GoHome();
                    }

                    break;
            }
        }

        void Watch(float seconds, IReadOnlyList<Sighting> sightings)
        {
            forgotten.Clear();
            forgotten.AddRange(suspicion.Keys);
            foreach (Sighting one in sightings)
            {
                forgotten.Remove(one.Id);
                float change = one.ShareSeen > 0f ? one.Suspicion * (mood > 0f ? 0.4f : 1f) : -Forgets / Patience;
                suspicion[one.Id] = Mathf.Clamp01(SuspicionOf(one.Id) + change * seconds);
            }

            // They left the match, or are covered in yogurt.
            foreach (ulong id in forgotten)
            {
                suspicion.Remove(id);
            }
        }

        void LookForSomeone(Vector3 position, IReadOnlyList<Sighting> sightings)
        {
            if (!TryFindNearest(position, sightings, out Sighting nearest))
            {
                return;
            }

            float sure = SuspicionOf(nearest.Id);
            if (sure >= 1f)
            {
                Goal = nearest.Position;
                if (angry)
                {
                    // He was after someone a moment ago, so this is no surprise.
                    Chase(nearest.Id);
                }
                else
                {
                    Target = nearest.Id;
                    Enter(BigFootState.Notice);
                    Speed = 0f;
                }
            }
            else if (sure >= Glimpse)
            {
                if (State == BigFootState.Wander || searching)
                {
                    Investigate(nearest.Position);
                }
                else
                {
                    Goal = nearest.Position;
                }
            }
        }

        bool TryFindNearest(Vector3 position, IReadOnlyList<Sighting> sightings, out Sighting nearest)
        {
            nearest = default;
            float best = float.PositiveInfinity;
            foreach (Sighting one in sightings)
            {
                // Someone he is sure about matters more than someone closer.
                float distance = Vector3.Distance(position, one.Position) + (SuspicionOf(one.Id) >= 1f ? 0f : 1000f);
                if (one.ShareSeen > 0f && distance < best)
                {
                    best = distance;
                    nearest = one;
                }
            }

            return best < float.PositiveInfinity;
        }

        void Wander(float seconds, bool arrived)
        {
            if (rest > 0f)
            {
                rest -= seconds;
                Speed = 0f;
                if (rest <= 0f)
                {
                    Goal = nextPlace();
                    Since = 0f;
                }

                return;
            }

            Speed = IsBerserk ? Speeds.BigFootRun : IsCaptivated ? Speeds.BigFootSearch : Speeds.BigFootWalk;
            // The first moments may still be about the place before.
            if (arrived && Since > 0.5f)
            {
                rest = Mathf.Max(restTime(), 0.1f);
            }
        }

        void GoToPhoto(float seconds, Vector3 position)
        {
            Speed = Speeds.BigFootSearch;
            photoWalk += seconds;
            Vector3 way = Goal - position;
            way.y = 0f;
            if (way.magnitude <= StompReach)
            {
                Enter(BigFootState.Stomp);
                Speed = 0f;
                stomped = false;
            }
            else if (photoWalk > LongestPhotoWalk)
            {
                donePhotos.Add(Photo);
                GoHome();
            }
        }

        void StompOnPhoto()
        {
            if (!stomped && Since >= BigFootMoves.StompHit)
            {
                stomped = true;
                donePhotos.Add(Photo);
                Stomped?.Invoke();
            }

            if (Since >= BigFootMoves.Stomp)
            {
                GoHome();
            }
        }

        void Investigate(Vector3 place)
        {
            Goal = place;
            Enter(BigFootState.Suspicious);
            Speed = 0f;
            searching = false;
            lookingSince = 0f;
        }

        // First he stops and looks from there, then he goes, and then he looks around.
        void Search(float seconds, bool arrived)
        {
            lookingSince += seconds;
            if (searching)
            {
                Speed = 0f;
                if (lookingSince >= LookTime * Patience)
                {
                    GoHome();
                }

                return;
            }

            if (Speed == 0f)
            {
                if (IsBerserk || lookingSince >= ListenTime)
                {
                    Speed = IsBerserk ? Speeds.BigFootRun : Speeds.BigFootSearch;
                    lookingSince = 0f;
                }

                return;
            }

            if ((arrived && lookingSince > 0.5f) || Since > LongestSearch * Patience)
            {
                LookAround();
            }
        }

        void LookAround()
        {
            searching = true;
            lookingSince = 0f;
            Speed = 0f;
        }

        void GoHome()
        {
            angry = false;
            rest = 0f;
            Photo = 0;
            Goal = nextPlace();
            Enter(BigFootState.Wander);
        }

        void Chase(ulong who)
        {
            Target = who;
            unseen = 0f;
            angry = true;
            Enter(BigFootState.Chase);
            Speed = Speeds.BigFootRun;
        }

        bool Follow(IReadOnlyList<Sighting> sightings) => Follow(sightings, out _);

        bool Follow(IReadOnlyList<Sighting> sightings, out Sighting target)
        {
            foreach (Sighting one in sightings)
            {
                if (one.Id == Target)
                {
                    target = one;
                    Goal = one.Position;
                    return true;
                }
            }

            target = default;
            return false;
        }

        void RunAfter(float seconds, Vector3 position, bool arrived, IReadOnlyList<Sighting> sightings)
        {
            Vector3 lastPlace = Goal;
            bool isThere = Follow(sightings, out Sighting target);
            if (!isThere || target.ShareSeen <= 0f)
            {
                // Someone else in front of him is better than someone who hides.
                if (TryFindNearest(position, sightings, out Sighting other) && SuspicionOf(other.Id) >= 1f)
                {
                    Chase(other.Id);
                    Goal = other.Position;
                    return;
                }

                unseen += seconds;
                if (!isThere || unseen > Memory * Patience)
                {
                    Goal = lastPlace;
                }

                if (!isThere || (unseen > Memory * Patience && arrived) || unseen > LongestChaseUnseen * Patience)
                {
                    Enter(BigFootState.Suspicious);
                    LookAround();
                    return;
                }

                Speed = Speeds.BigFootRun;
                return;
            }

            unseen = 0f;
            float distance = Vector3.Distance(position, target.Position);
            Speed = distance > CloseEnough ? Speeds.BigFootRun : 0f;
            if (pause <= 0f && target.CanHit && distance <= ThrowRange)
            {
                Enter(BigFootState.Throw);
                Speed = 0f;
                released = false;
                hit = null;
            }
        }

        void ThrowYogurt(IReadOnlyList<Sighting> sightings)
        {
            if (!released)
            {
                Follow(sightings);
                if (Since >= BigFootMoves.ThrowRelease)
                {
                    released = true;
                    Released?.Invoke();
                }

                return;
            }

            if (Since < BigFootMoves.Throw)
            {
                return;
            }

            if (hit == true)
            {
                Enter(BigFootState.Celebrate);
            }
            else if (hit == false || Since > BigFootMoves.ThrowRelease + LongestFlight)
            {
                pause = ThrowPause;
                Chase(Target);
            }
        }

        void Enter(BigFootState state)
        {
            if (state != BigFootState.Stomp)
            {
                // Someone matters more than a photo. If it is still there later, he finds it again.
                Photo = 0;
            }

            State = state;
            Since = 0f;
        }
    }
}
