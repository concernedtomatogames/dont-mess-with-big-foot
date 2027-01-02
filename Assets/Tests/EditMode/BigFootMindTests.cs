using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DontMess.Tests
{
    public class BigFootMindTests
    {
        const float Frame = 1f / 30f;
        static readonly Vector3 Place = new(0f, 0f, 50f);

        BigFootMind mind;
        List<Sighting> sightings;
        Vector3 position;
        bool arrived;
        int thrown;

        [SetUp]
        public void Wake()
        {
            mind = new BigFootMind(() => Place, () => 3f);
            mind.Released += () => thrown++;
            sightings = new List<Sighting>();
            position = Vector3.zero;
            arrived = false;
            thrown = 0;
        }

        static Sighting Someone(Vector3 at, float suspicion = 5f, bool canHit = false, ulong id = 1, float share = 1f) =>
            new() { Id = id, Position = at, ShareSeen = share, Suspicion = suspicion, CanHit = canHit };

        void Live(float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame)
            {
                mind.Think(Frame, position, arrived, sightings);
            }
        }

        void LiveUntil(BigFootState state, float limit)
        {
            for (float time = 0f; time < limit; time += Frame)
            {
                if (mind.State == state)
                {
                    return;
                }

                mind.Think(Frame, position, arrived, sightings);
            }

            Assert.AreEqual(state, mind.State, "after " + limit + " s");
        }

        void StartChase(bool canHit = false)
        {
            sightings.Add(Someone(new Vector3(0f, 0f, 20f), canHit: canHit));
            LiveUntil(BigFootState.Chase, 3f);
        }

        [Test]
        public void StompsOnAPhotoThatHeFinds()
        {
            int stomps = 0;
            mind.Stomped += () => stomps++;
            var photo = new Vector3(0f, 0f, 6f);
            mind.FindPhoto(7, photo);
            Live(0.5f);
            Assert.AreEqual(BigFootState.Wander, mind.State);
            Assert.AreEqual(photo, mind.Goal);
            Assert.Greater(mind.Speed, 0f);
            position = new Vector3(0f, 0f, 5f);
            LiveUntil(BigFootState.Stomp, 0.2f);
            Live(BigFootMoves.StompHit - 0.2f);
            Assert.AreEqual(0, stomps, "his foot is still in the air");
            Live(0.3f);
            Assert.AreEqual(1, stomps);
            LiveUntil(BigFootState.Wander, BigFootMoves.Stomp);
            Assert.AreEqual(1, stomps);
            Assert.AreEqual(Place, mind.Goal, "goes on with his life");
            Assert.IsFalse(mind.WantsPhoto(7), "once is enough");
            Assert.IsTrue(mind.WantsPhoto(8));
        }

        [Test]
        public void GoesBerserkWithATantrumAndThenRunsEverywhere()
        {
            mind.GoBerserk();
            Assert.AreEqual(BigFootState.Rage, mind.State);
            Live(1f);
            Assert.AreEqual(0f, mind.Speed);
            LiveUntil(BigFootState.Wander, BigFootTricks.Rage);
            Live(0.5f);
            Assert.AreEqual(Speeds.BigFootRun, mind.Speed);
            Assert.IsFalse(mind.WantsPhoto(7), "the photos on the ground don't matter any more");
            mind.GoBerserk();
            Assert.AreEqual(BigFootState.Wander, mind.State, "one tantrum is enough");
        }

        [Test]
        public void RunsToANoiseAtOnceWhenHeIsBerserk()
        {
            mind.GoBerserk();
            LiveUntil(BigFootState.Wander, BigFootTricks.Rage + 0.5f);
            var van = new Vector3(80f, 0f, 0f);
            mind.Hear(van);
            Live(0.1f);
            Assert.AreEqual(van, mind.Goal);
            Assert.AreEqual(Speeds.BigFootRun, mind.Speed);
        }

        [Test]
        public void FinishesHisThrowBeforeHeGoesBerserk()
        {
            StartChase();
            sightings[0] = Someone(new Vector3(0f, 0f, 12f), canHit: true);
            LiveUntil(BigFootState.Throw, 3f);
            mind.GoBerserk();
            Assert.AreEqual(BigFootState.Throw, mind.State);
            LiveUntil(BigFootState.Throw, 0.1f);
            Live(BigFootMoves.Throw);
            Assert.AreEqual(1, thrown);
        }

        [Test]
        public void SomeoneMattersMoreThanAPhoto()
        {
            mind.FindPhoto(7, new Vector3(0f, 0f, 6f));
            StartChase();
            Assert.AreEqual(0, mind.Photo);
            Assert.IsFalse(mind.WantsPhoto(8), "not now");
        }

        [Test]
        public void LeavesAPhotoThatSomeoneTookOrThatHeCanNotReach()
        {
            mind.FindPhoto(7, new Vector3(0f, 0f, 6f));
            mind.LosePhoto();
            Assert.AreEqual(Place, mind.Goal);
            Assert.IsTrue(mind.WantsPhoto(7), "it may fall again");
            mind.FindPhoto(7, new Vector3(0f, 0f, 6f));
            Live(BigFootMind.LongestPhotoWalk + 0.5f);
            Assert.AreEqual(Place, mind.Goal);
            Assert.IsFalse(mind.WantsPhoto(7));
        }

        [Test]
        public void WandersAndRestsWhenNothingHappens()
        {
            Live(1f);
            Assert.AreEqual(BigFootState.Wander, mind.State);
            Assert.AreEqual(Speeds.BigFootWalk, mind.Speed);
            Assert.AreEqual(Place, mind.Goal);
            arrived = true;
            Live(1f);
            Assert.AreEqual(0f, mind.Speed, "rests");
            arrived = false;
            Live(3f);
            Assert.AreEqual(Speeds.BigFootWalk, mind.Speed, "goes on");
        }

        [Test]
        public void ANoiseMakesHimListenThenGoThenSearchThenForget()
        {
            var noise = new Vector3(10f, 0f, 0f);
            mind.Hear(noise);
            Assert.AreEqual(BigFootState.Suspicious, mind.State);
            Assert.AreEqual(noise, mind.Goal);
            Live(0.5f);
            Assert.AreEqual(0f, mind.Speed, "listens first");
            Live(1.5f);
            Assert.AreEqual(Speeds.BigFootSearch, mind.Speed, "goes there");
            arrived = true;
            Live(0.5f);
            Assert.AreEqual(0f, mind.Speed, "looks around");
            LiveUntil(BigFootState.Wander, BigFootMoves.Search + 0.5f);
        }

        [Test]
        public void SomeoneInSightGetsHisAttentionAndThenAChase()
        {
            sightings.Add(Someone(new Vector3(0f, 0f, 20f), 1f));
            LiveUntil(BigFootState.Suspicious, 0.6f);
            LiveUntil(BigFootState.Notice, 1.2f);
            Assert.AreEqual(0f, mind.Speed);
            LiveUntil(BigFootState.Chase, BigFootMoves.Notice + 0.1f);
            Assert.AreEqual(Speeds.BigFootRun, mind.Speed);
            Assert.AreEqual(1ul, mind.Target);
        }

        [Test]
        public void AShortGlimpseIsForgotten()
        {
            sightings.Add(Someone(new Vector3(0f, 0f, 30f), 0.2f));
            Live(1f);
            sightings[0] = Someone(new Vector3(0f, 0f, 30f), 0f, share: 0f);
            Live(2f);
            Assert.AreEqual(BigFootState.Wander, mind.State);
            Assert.AreEqual(0f, mind.SuspicionOf(1));
        }

        [Test]
        public void LosingSightEndsInASearchWhereHeLastSawThem()
        {
            StartChase();
            sightings[0] = Someone(new Vector3(8f, 0f, 20f), 0f, share: 0f);
            Live(BigFootMind.Memory + 0.2f);
            Vector3 last = mind.Goal;
            sightings[0] = Someone(new Vector3(60f, 0f, 20f), 0f, share: 0f);
            Live(0.5f);
            Assert.AreEqual(last, mind.Goal, "he can't know where they went");
            arrived = true;
            LiveUntil(BigFootState.Suspicious, 0.2f);
            LiveUntil(BigFootState.Wander, BigFootMoves.Search + 0.5f);
        }

        [Test]
        public void LosesInterestSoonerInSomeoneWhoPlaysAlone()
        {
            float usual = SecondsOfAnger(1f);
            float alone = SecondsOfAnger(BigFootMind.PatienceWithOne);
            Assert.AreEqual(usual * BigFootMind.PatienceWithOne, alone, 0.3f);

            // From the moment they hide until he goes on with his life.
            float SecondsOfAnger(float patience)
            {
                Wake();
                mind.Patience = patience;
                StartChase();
                sightings[0] = Someone(new Vector3(8f, 0f, 20f), 0f, share: 0f);
                float time = 0f;
                for (; mind.State != BigFootState.Wander && time < 30f; time += Frame)
                {
                    mind.Think(Frame, position, arrived, sightings);
                }

                return time;
            }
        }

        [Test]
        public void ThrowsOnlyWithAClearWayAndCloseEnough()
        {
            StartChase();
            sightings[0] = Someone(new Vector3(0f, 0f, 12f));
            Live(1f);
            Assert.AreEqual(BigFootState.Chase, mind.State, "something in between");
            sightings[0] = Someone(new Vector3(0f, 0f, 12f), canHit: true);
            LiveUntil(BigFootState.Throw, 0.2f);
            Live(BigFootMoves.ThrowRelease - 0.1f);
            Assert.AreEqual(0, thrown, "winds up");
            Live(0.2f);
            Assert.AreEqual(1, thrown);
            Live(1f);
            Assert.AreEqual(1, thrown, "only one");
        }

        [Test]
        public void AHitEndsInACelebrationAndThenPeace()
        {
            StartChase();
            sightings[0] = Someone(new Vector3(0f, 0f, 12f), canHit: true);
            LiveUntil(BigFootState.Throw, 0.2f);
            Live(BigFootMoves.ThrowRelease + 0.1f);
            mind.Landed(true);
            // Whoever is on the ground is no target.
            sightings.Clear();
            LiveUntil(BigFootState.Celebrate, 1.2f);
            Live(BigFootMoves.Celebrate - 0.2f);
            Assert.AreEqual(BigFootState.Celebrate, mind.State);
            LiveUntil(BigFootState.Wander, 0.4f);
        }

        [Test]
        public void AMissMeansMoreChaseAndAPauseBeforeTheNextOne()
        {
            StartChase();
            sightings[0] = Someone(new Vector3(0f, 0f, 12f), canHit: true);
            LiveUntil(BigFootState.Throw, 0.2f);
            Live(BigFootMoves.ThrowRelease + 0.1f);
            mind.Landed(false);
            LiveUntil(BigFootState.Chase, 1.2f);
            Live(1f);
            Assert.AreEqual(BigFootState.Chase, mind.State);
            LiveUntil(BigFootState.Throw, 1f);
        }

        [Test]
        public void ALostYogurtDoesntStopHimForever()
        {
            StartChase();
            sightings[0] = Someone(new Vector3(0f, 0f, 12f), canHit: true);
            LiveUntil(BigFootState.Throw, 0.2f);
            Live(BigFootMoves.ThrowRelease + 0.1f);
            LiveUntil(BigFootState.Chase, 4f);
        }

        [Test]
        public void GoesAfterSomeoneElseWhenTheFirstOneHides()
        {
            StartChase();
            sightings.Add(Someone(new Vector3(5f, 0f, 15f), id: 2));
            Live(0.5f);
            Assert.AreEqual(1ul, mind.Target, "one at a time");
            sightings[0] = Someone(new Vector3(0f, 0f, 20f), 0f, share: 0f);
            Live(0.1f);
            Assert.AreEqual(2ul, mind.Target);
        }

        [Test]
        public void SomeoneWhoLeavesTheMatchIsNoProblem()
        {
            StartChase();
            sightings.Clear();
            Live(0.1f);
            Assert.AreEqual(BigFootState.Suspicious, mind.State);
            LiveUntil(BigFootState.Wander, BigFootMoves.Search + 0.5f);
        }

        [Test]
        public void NoStateLastsForeverEvenIfHeCantMove()
        {
            var random = new System.Random(5);
            float since = 0f;
            BigFootState before = mind.State;
            for (float time = 0f; time < 400f; time += Frame)
            {
                if (random.NextDouble() < 0.01)
                {
                    sightings.Clear();
                    if (random.NextDouble() < 0.6)
                    {
                        sightings.Add(Someone(new Vector3(random.Next(-20, 20), 0f, random.Next(-20, 20)), (float)random.NextDouble() * 3f,
                            random.NextDouble() < 0.5, share: random.NextDouble() < 0.6 ? 1f : 0f));
                    }
                }

                if (random.NextDouble() < 0.005)
                {
                    mind.Hear(new Vector3(random.Next(-20, 20), 0f, 5f));
                }

                mind.Think(Frame, position, false, sightings);
                since = mind.State == before ? since + Frame : 0f;
                before = mind.State;
                if (mind.State is BigFootState.Suspicious or BigFootState.Notice or BigFootState.Throw or BigFootState.Celebrate)
                {
                    Assert.Less(since, 40f, mind.State.ToString());
                }
            }
        }
    }
}
