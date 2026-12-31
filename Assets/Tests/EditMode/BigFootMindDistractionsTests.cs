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

        [SetUp]
        public void Wake()
        {
            mind = new BigFootMind(() => Place, () => 3f);
            sightings = new List<Sighting>();
            position = Vector3.zero;
        }

        void Live(float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame)
            {
                mind.Think(Frame, position, false, sightings);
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

        [Test]
        public void AToyPullsHimOutOfAChase()
        {
            See(new Vector3(0f, 0f, 20f));
            LiveUntil(BigFootState.Chase, 3f);
            Assert.IsTrue(mind.GoSee(Toy, Interest.Look));
            // They are still there, but he only thinks of the toy.
            Live(4f);
            Assert.AreEqual(BigFootState.Drawn, mind.State);
            Assert.AreEqual(Toy, mind.Goal);
            Assert.AreEqual(Speeds.BigFootSearch, mind.Speed);
            Assert.IsFalse(mind.HasTarget);

            sightings.Clear();
            position = Toy - Vector3.right;
            LiveUntil(BigFootState.Suspicious, 0.2f);
            Assert.AreEqual(0f, mind.Speed, "looks around there");
            LiveUntil(BigFootState.Wander, BigFootMoves.Search + 0.5f);
        }

        [Test]
        public void SomeoneTooCloseIsMoreInteresting()
        {
            mind.GoSee(Toy, Interest.Look);
            See(new Vector3(0f, 0f, 3f));
            Live(BigFootMind.Absorbed - 0.2f);
            Assert.AreEqual(BigFootState.Drawn, mind.State, "at first nobody interrupts him");
            LiveUntil(BigFootState.Notice, 0.5f);
            Assert.AreEqual(1, mind.Target);
        }

        [Test]
        public void GivesUpOnWhatHeCanNotReach()
        {
            mind.GoSee(Toy, Interest.Look);
            LiveUntil(BigFootState.Wander, 30f);
        }

        [Test]
        public void AThrowComesFirst()
        {
            sightings.Add(new Sighting { Id = 1, Position = new Vector3(0f, 0f, 8f), ShareSeen = 1f, Suspicion = 5f, CanHit = true });
            LiveUntil(BigFootState.Throw, 4f);
            Assert.IsFalse(mind.GoSee(Toy, Interest.Look));
            Assert.IsFalse(mind.Slip(position), "his feet don't move");
            Assert.AreEqual(BigFootState.Throw, mind.State);
        }

        [TestCase(Interest.Admire, BigFootState.Admire)]
        [TestCase(Interest.Argue, BigFootState.Argue)]
        public void StopsAtACardboardFriend(Interest interest, BigFootState expected)
        {
            mind.GoSee(Toy, interest);
            Live(1f);
            Assert.AreEqual(BigFootState.Drawn, mind.State);
            position = Toy - Vector3.right * 2f;
            LiveUntil(expected, 0.2f);
            Assert.AreEqual(0f, mind.Speed);
            Assert.AreEqual(Toy, mind.Goal, "he looks at it");
            See(new Vector3(0f, 0f, 20f));
            Live(BigFootTricks.LengthOf(expected) - 0.3f);
            Assert.AreEqual(expected, mind.State, "nobody interrupts him from far away");
            sightings.Clear();
            LiveUntil(BigFootState.Wander, 0.5f);
        }

        [Test]
        public void PetsHisDogOnlyWhenHeIsCalm()
        {
            Assert.IsTrue(mind.GoSee(Toy, Interest.PetDog));
            Assert.IsTrue(mind.WantsTheDog);
            position = Toy;
            LiveUntil(BigFootState.PetDog, 0.2f);
            Assert.IsTrue(mind.WantsTheDog);
            LiveUntil(BigFootState.Wander, BigFootTricks.PetDog + 0.2f);
            Assert.IsFalse(mind.WantsTheDog);

            mind.Hear(Place);
            Assert.AreEqual(BigFootState.Suspicious, mind.State);
            Assert.IsFalse(mind.GoSee(Toy, Interest.PetDog));
        }

        [Test]
        public void HisDogDoesNotMakeHimDeafOrBlind()
        {
            mind.GoSee(Toy, Interest.PetDog);
            mind.Hear(Place);
            Assert.AreEqual(BigFootState.Suspicious, mind.State);

            Wake();
            mind.GoSee(Toy, Interest.PetDog);
            See(new Vector3(0f, 0f, 25f));
            LiveUntil(BigFootState.Suspicious, 0.5f);
        }

        [Test]
        public void ANoiseDoesNotPullHimAwayFromAToy()
        {
            mind.GoSee(Toy, Interest.Look);
            mind.Hear(Place);
            Assert.AreEqual(BigFootState.Drawn, mind.State);
            Assert.AreEqual(Toy, mind.Goal);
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
            Assert.IsFalse(mind.GoSee(Toy, Interest.Look));
            Live(BigFootTricks.Slip - 0.2f);
            Assert.AreEqual(BigFootState.Slip, mind.State);
            sightings.Clear();
            LiveUntil(BigFootState.Suspicious, 0.4f);
            Assert.AreEqual(0f, mind.SuspicionOf(1), "he forgot who he was after");
        }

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
