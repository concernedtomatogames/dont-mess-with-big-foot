using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DontMess.Tests
{
    public class BigFootMindDistractionsTests
    {
        const float Frame = 1f / 30f;
        static readonly Vector3 Place = new(0f, 0f, 50f);
        static readonly Vector3 Toy = new(12f, 0f, 0f);

        BigFootMind mind;
        List<Sighting> sightings;
        Vector3 position;
        Vector3 next;

        [SetUp]
        public void Wake()
        {
            next = Place;
            mind = new BigFootMind(() => next, () => 3f);
            sightings = new List<Sighting>();
            position = Vector3.zero;
        }

        void Live(float seconds, bool arrived = false)
        {
            for (float time = 0f; time < seconds; time += Frame)
            {
                mind.Think(Frame, position, arrived, sightings);
            }
        }

        void LiveUntil(BigFootState state, float limit)
        {
            for (float time = 0f; time < limit && mind.State != state; time += Frame)
            {
                mind.Think(Frame, position, false, sightings);
            }

            Assert.AreEqual(state, mind.State, "after " + limit + " s");
        }

        void See(Vector3 where, float suspicion = 5f)
        {
            sightings.Clear();
            sightings.Add(new Sighting { Id = 1, Position = where, ShareSeen = 1f, Suspicion = suspicion });
        }

        // What BigFootLife does when a toy squeaks.
        void GoToTheToy()
        {
            next = Toy;
            Assert.IsTrue(mind.CanBeDistracted);
            Assert.IsTrue(mind.ChangePlans(true));
            mind.Captivate();
            next = Place;
        }

        [Test]
        public void AToyPullsHimOutOfAChase()
        {
            See(new Vector3(0f, 0f, 20f));
            LiveUntil(BigFootState.Chase, 3f);
            GoToTheToy();
            // They are still there, but he only thinks of the toy.
            Live(4f);
            Assert.AreEqual(BigFootState.Wander, mind.State);
            Assert.IsTrue(mind.IsCaptivated);
            Assert.AreEqual(Toy, mind.Goal);
            Assert.AreEqual(Speeds.BigFootSearch, mind.Speed, "he is in a hurry");
            Assert.IsFalse(mind.HasTarget);

            Live(1f, true);
            Assert.AreEqual(0f, mind.Speed, "stays there for a while");
            Assert.IsTrue(mind.IsCaptivated);
        }

        [Test]
        public void ForgetsTheToyAndThePeopleWhenHeLeaves()
        {
            GoToTheToy();
            See(new Vector3(0f, 0f, 20f), 0.01f);
            Live(3.8f, true);
            Assert.IsFalse(mind.IsCaptivated);
            Assert.AreEqual(Place, mind.Goal);
            Assert.AreEqual(Speeds.BigFootWalk, mind.Speed);
            Assert.Less(mind.SuspicionOf(1), 0.02f);
            See(new Vector3(0f, 0f, 20f));
            LiveUntil(BigFootState.Notice, 1f);
        }

        [Test]
        public void SomeoneTooCloseIsMoreInteresting()
        {
            GoToTheToy();
            See(new Vector3(0f, 0f, 3f));
            Live(BigFootMind.Absorbed - 0.2f);
            Assert.AreEqual(BigFootState.Wander, mind.State, "at first nobody interrupts him");
            LiveUntil(BigFootState.Notice, 0.5f);
            Assert.AreEqual(1, mind.Target);
        }

        [Test]
        public void NoisesAndPhotosDoNotPullHimAway()
        {
            GoToTheToy();
            mind.Hear(Place);
            Assert.AreEqual(BigFootState.Wander, mind.State);
            Assert.IsFalse(mind.WantsPhoto(7));
            mind.FindPhoto(7, Place);
            Assert.AreEqual(Toy, mind.Goal);
        }

        [Test]
        public void AThrowComesFirst()
        {
            sightings.Add(new Sighting { Id = 1, Position = new Vector3(0f, 0f, 8f), ShareSeen = 1f, Suspicion = 5f, CanHit = true });
            LiveUntil(BigFootState.Throw, 4f);
            Assert.IsFalse(mind.CanBeDistracted);
            Assert.IsFalse(mind.Slip(position), "his feet don't move");
            Assert.AreEqual(BigFootState.Throw, mind.State);
        }

        [Test]
        public void HisDogDoesNotMakeHimDeafOrBlind()
        {
            // Without Captivate, a visit is like any other walk.
            next = Toy;
            mind.ChangePlans(false);
            Assert.IsFalse(mind.IsCaptivated);
            mind.Hear(Place);
            Assert.AreEqual(BigFootState.Suspicious, mind.State);
        }

        [Test]
        public void ABananaEndsAChase()
        {
            See(new Vector3(0f, 0f, 20f));
            LiveUntil(BigFootState.Chase, 3f);
            Assert.IsTrue(mind.Slip(position));
            Assert.AreEqual(BigFootState.Slip, mind.State);
            Assert.AreEqual(0f, mind.Speed);
            Assert.IsFalse(mind.Slip(position), "he already lies there");
            Assert.IsFalse(mind.CanBeDistracted);
            Live(BigFootTricks.Slip - 0.2f);
            Assert.AreEqual(BigFootState.Slip, mind.State);
            sightings.Clear();
            LiveUntil(BigFootState.Suspicious, 0.4f);
            Assert.AreEqual(0f, mind.SuspicionOf(1), "he forgot who he was after");
        }

        [TestCase(BigFootState.Admire, BigFootActivity.Celebrating)]
        [TestCase(BigFootState.PetDog, BigFootActivity.PettingDog)]
        public void APhotoOfItHasItsOwnPoints(BigFootState state, BigFootActivity expected) =>
            Assert.AreEqual(expected, BigFootStates.ActivityOf(state));

        [Test]
        public void StandsUpAgainAfterEveryTrick()
        {
            Assert.AreEqual(0f, BigFootTricks.DownAt(0f), 1e-4f);
            Assert.AreEqual(1f, BigFootTricks.DownAt(BigFootTricks.Slip / 2f), 1e-4f);
            Assert.AreEqual(0f, BigFootTricks.DownAt(BigFootTricks.Slip), 1e-4f);
            Assert.AreEqual(0f, BigFootTricks.BentAt(0f), 1e-4f);
            Assert.AreEqual(1f, BigFootTricks.BentAt(BigFootTricks.PetDog / 2f), 1e-4f);
            Assert.AreEqual(0f, BigFootTricks.BentAt(BigFootTricks.PetDog), 1e-4f);
        }
    }
}
