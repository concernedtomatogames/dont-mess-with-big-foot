using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    // What he perceives of the distractions and of his dog. Only on the host.
    public sealed partial class BigFoot
    {
        /// <summary>He sees a cardboard Bigfoot from this far, in meters.</summary>
        const float CutoutRange = 28f;
        const float CutoutHeight = 1.7f;
        const float CutoutRoom = 1.2f;
        /// <summary>He may need a moment to turn to it, in seconds.</summary>
        const float Spare = 0.4f;
        const float DogRange = 14f;
        const float PettingShortest = 45f;
        const float PettingLongest = 90f;
        // The first time it is soon, while he still walks around the lake.
        const float FirstPettingFrom = 10f;
        const float FirstPettingUntil = 25f;

        /// <summary>The toys he already went to and the cardboard friends he already met.</summary>
        readonly HashSet<ulong> known = new();
        float nextPetting = -1f;
        Vector3? dogPlace;
        bool strayed;

        /// <summary>He goes to his dog, or pets it. The dog waits for him. Only the host knows.</summary>
        public bool WantsTheDog => IsSpawned && IsServer && !IsPuppet && dogPlace.HasValue && IsOnHisWayTo(dogPlace.Value);

        /// <summary>A toy squeaks. He goes there once, and squeaking again doesn't fool him.</summary>
        public void HearToy(ulong toy, Vector3 place)
        {
            if (!IsPuppet && !known.Contains(toy) && BigFootSenses.Hears(transform.position, place, Distraction.ToyReach * Life.Ears)
                && GoTo(place, BigFootMoves.Search, BigFootState.Suspicious))
            {
                known.Add(toy);
            }
        }

        // Better than whoever he chases. If he can't go now, he may notice it again later.
        bool GoTo(Vector3 place, float seconds, BigFootState how)
        {
            if (!mind.CanBeDistracted || !Life.GoSee(place, seconds, how, true))
            {
                return false;
            }

            mind.Captivate();
            return true;
        }

        bool IsOnHisWayTo(Vector3 place) => mind.State == BigFootState.Wander && mind.Goal == place;

        /// <summary>He stepped on a banana. False if he can't fall now.</summary>
        public bool Slip() => !IsPuppet && mind.Slip(transform.position);

        void LookForDistractions()
        {
            Vector3 eyes = transform.position + Vector3.up * BigFootSenses.EyeHeight;
            foreach (Distraction one in Distraction.All)
            {
                Vector3 place = one.transform.position;
                if (one.Kind == DistractionKind.Cutout && one.HasLanded && !known.Contains(one.NetworkObjectId)
                    && Vector3.Distance(transform.position, place) < CutoutRange
                    && BigFootSenses.ShareSeen(eyes, figure.Looks, place, CutoutHeight, Sight) > 0f
                    && Meet(place, Random.value < 0.5f ? BigFootState.Admire : BigFootState.Argue))
                {
                    known.Add(one.NetworkObjectId);
                }
            }

            LookForDog();
        }

        // Not too close, because his arms need room.
        bool Meet(Vector3 friend, BigFootState how)
        {
            Vector3 way = transform.position - friend;
            way.y = 0f;
            return GoTo(friend + Vector3.ClampMagnitude(way, CutoutRoom), BigFootTricks.LengthOf(how) + Spare, how);
        }

        void LookForDog()
        {
            if (dogPlace is { } place)
            {
                bool goes = IsOnHisWayTo(place);
                strayed |= !goes;
                if (goes && (strayed || Dog.Current == null || !Dog.Current.IsFree))
                {
                    // Something came between them, and the dog isn't there any more.
                    dogPlace = null;
                    Life.LoseInterest();
                }
            }

            if (nextPetting < 0f)
            {
                nextPetting = Time.time + Random.Range(FirstPettingFrom, FirstPettingUntil);
            }

            Dog dog = Dog.Current;
            if (Time.time < nextPetting || !Life.IsOnlyWalking || mind.State != BigFootState.Wander || mind.Photo != 0 || dog == null || !dog.IsFree
                || (MatchClock.Current != null && MatchClock.Current.Phase == DayPhase.Night)
                || Vector3.Distance(transform.position, dog.transform.position) > DogRange)
            {
                return;
            }

            if (Life.GoSee(dog.transform.position, BigFootTricks.PetDog + Spare, BigFootState.PetDog))
            {
                dogPlace = mind.Goal;
                strayed = false;
                nextPetting = Time.time + Random.Range(PettingShortest, PettingLongest);
            }
        }

        // --- For playtests ---

        /// <summary>He wants to pet his dog now, if he has nothing better to do.</summary>
        public void MissTheDog() => nextPetting = 0f;
    }
}
