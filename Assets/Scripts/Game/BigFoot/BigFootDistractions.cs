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
        const float DogRange = 14f;
        const float PettingShortest = 45f;
        const float PettingLongest = 90f;

        /// <summary>The toys he already went to and the cardboard friends he already met.</summary>
        readonly HashSet<ulong> known = new();
        float nextPetting = -1f;

        /// <summary>He goes to his dog, or pets it. The dog waits for him. Only the host knows.</summary>
        public bool WantsTheDog => IsSpawned && IsServer && !IsPuppet && mind.WantsTheDog;

        /// <summary>A toy squeaks. He goes there once, and squeaking again doesn't fool him.</summary>
        public void HearToy(ulong toy, Vector3 place)
        {
            if (!IsPuppet && !known.Contains(toy) && BigFootSenses.Hears(transform.position, place, Distraction.ToyReach)
                && mind.GoSee(OnNavMesh(place), Interest.Look))
            {
                known.Add(toy);
            }
        }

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
                    && mind.GoSee(place, Random.value < 0.5f ? Interest.Admire : Interest.Argue))
                {
                    known.Add(one.NetworkObjectId);
                }
            }

            LookForDog();
        }

        void LookForDog()
        {
            if (nextPetting < 0f)
            {
                nextPetting = Time.time + Random.Range(PettingShortest, PettingLongest) * 0.5f;
            }

            Dog dog = Dog.Current;
            if (Time.time < nextPetting || dog == null || !dog.IsFree
                || (MatchClock.Current != null && MatchClock.Current.Phase == DayPhase.Night)
                || Vector3.Distance(transform.position, dog.transform.position) > DogRange)
            {
                return;
            }

            if (mind.GoSee(dog.transform.position, Interest.PetDog))
            {
                nextPetting = Time.time + Random.Range(PettingShortest, PettingLongest);
            }
        }

        // --- For playtests ---

        /// <summary>He wants to pet his dog now, if he has nothing better to do.</summary>
        public void MissTheDog() => nextPetting = 0f;
    }
}
