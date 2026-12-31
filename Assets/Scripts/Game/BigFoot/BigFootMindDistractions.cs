using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>What Bigfoot does at a place that interests him, once he is there.</summary>
    public enum Interest : byte
    {
        /// <summary>Looks around, like after a noise.</summary>
        Look,
        /// <summary>The cardboard Bigfoot is so handsome.</summary>
        Admire,
        /// <summary>The cardboard Bigfoot doesn't answer.</summary>
        Argue,
        PetDog,
    }

    /// <summary>What pulls him out of a search or a chase: the distractions of the photographers, and his own dog.</summary>
    public sealed partial class BigFootMind
    {
        /// <summary>For this long, nobody else gets his attention.</summary>
        public const float Absorbed = 2f;
        /// <summary>After that, only someone who comes this close to him does, in meters.</summary>
        public const float TooClose = 5f;

        const float LongestVisit = 25f;

        Interest interest;

        /// <summary>He goes to his dog, or pets it. The dog waits for him.</summary>
        public bool WantsTheDog => interest == Interest.PetDog && State is BigFootState.Drawn or BigFootState.PetDog;

        /// <summary>From how far he does it, in meters.</summary>
        public static float ReachOf(Interest what) => what switch
        {
            Interest.PetDog => 1.6f,
            Interest.Look => 1.8f,
            _ => 2.8f,
        };

        /// <summary>
        /// He forgets everything else and goes to that place. False if he has something better to do, like throwing a yogurt.
        /// </summary>
        public bool GoSee(Vector3 place, Interest what)
        {
            bool isFree = what == Interest.PetDog
                ? State == BigFootState.Wander && Photo == 0
                : State is BigFootState.Wander or BigFootState.Suspicious or BigFootState.Notice or BigFootState.Chase
                    or BigFootState.Drawn or BigFootState.PetDog;
            if (!isFree)
            {
                return false;
            }

            if (what != Interest.PetDog)
            {
                Forget();
            }

            interest = what;
            Goal = place;
            Enter(BigFootState.Drawn);
            Speed = what == Interest.PetDog ? Speeds.BigFootWalk : Speeds.BigFootSearch;
            return true;
        }

        /// <summary>He stepped on something slippery. False if he can't fall now.</summary>
        /// <param name="position">Where he is.</param>
        public bool Slip(Vector3 position)
        {
            if (State is BigFootState.Slip or BigFootState.Throw or BigFootState.Celebrate or BigFootState.Stomp)
            {
                return false;
            }

            Goal = position;
            Enter(BigFootState.Slip);
            Speed = 0f;
            return true;
        }

        /// <summary>True if this is about a distraction, so the rest of his mind has to wait.</summary>
        bool Distracted(Vector3 position, bool arrived, IReadOnlyList<Sighting> sightings)
        {
            switch (State)
            {
                case BigFootState.Drawn:
                    if (!Interrupted(position, sightings))
                    {
                        Visit(position, arrived);
                    }

                    return true;
                case BigFootState.Admire:
                case BigFootState.Argue:
                case BigFootState.PetDog:
                    if (!Interrupted(position, sightings) && Since >= BigFootTricks.LengthOf(State))
                    {
                        Forget();
                        GoHome();
                    }

                    return true;
                case BigFootState.Slip:
                    if (Since >= BigFootTricks.Slip)
                    {
                        // Whoever he was after is gone by now, or should be.
                        Forget();
                        Enter(BigFootState.Suspicious);
                        LookAround();
                    }

                    return true;
                default:
                    return false;
            }
        }

        void Visit(Vector3 position, bool arrived)
        {
            Vector3 way = Goal - position;
            way.y = 0f;
            // The first moments may still be about the place before.
            if (way.magnitude > ReachOf(interest) && !(arrived && Since > 0.5f))
            {
                if (Since > LongestVisit)
                {
                    GoHome();
                }

                return;
            }

            switch (interest)
            {
                case Interest.Look:
                    Forget();
                    Enter(BigFootState.Suspicious);
                    LookAround();
                    break;
                case Interest.Admire:
                    Enter(BigFootState.Admire);
                    break;
                case Interest.Argue:
                    Enter(BigFootState.Argue);
                    break;
                case Interest.PetDog:
                    Enter(BigFootState.PetDog);
                    break;
            }

            Speed = 0f;
        }

        // His dog doesn't stop him from noticing people, but a toy does.
        bool Interrupted(Vector3 position, IReadOnlyList<Sighting> sightings)
        {
            if (!TryFindNearest(position, sightings, out Sighting nearest))
            {
                return false;
            }

            float sure = SuspicionOf(nearest.Id);
            bool cares = interest == Interest.PetDog
                ? sure >= Glimpse
                : Since > Absorbed && sure >= 1f && Vector3.Distance(position, nearest.Position) < TooClose;
            if (cares)
            {
                State = BigFootState.Wander;
                LookForSomeone(position, sightings);
            }

            return cares;
        }

        void Forget()
        {
            suspicion.Clear();
            angry = false;
        }
    }
}
