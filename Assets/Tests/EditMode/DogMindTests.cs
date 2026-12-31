using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DontMess.Tests
{
    public class DogMindTests
    {
        const float Frame = 1f / 30f;

        DogMind mind;
        List<Stranger> strangers;
        Vector3 position;
        Vector3 master;
        bool isCalled;
        bool isBusy;
        int barks;
        int meals;

        [SetUp]
        public void Wake()
        {
            mind = new DogMind();
            mind.Barked += _ => barks++;
            mind.Ate += () => meals++;
            strangers = new List<Stranger>();
            position = master = Vector3.zero;
            isCalled = isBusy = false;
            barks = meals = 0;
        }

        /// <param name="walks">False if something holds it where it is.</param>
        void Live(float seconds, bool walks = true)
        {
            for (float time = 0f; time < seconds; time += Frame)
            {
                mind.Think(Frame, position, master, Quaternion.identity, isCalled, isBusy, strangers);
                if (walks)
                {
                    position = Vector3.MoveTowards(position, mind.Goal, mind.Speed * Frame);
                }
            }
        }

        static Stranger Someone(ulong id = 1) => new() { Id = id, Position = new Vector3(5f, 0f, 0f) };

        [Test]
        public void StaysNextToHim()
        {
            master = new Vector3(0f, 0f, 30f);
            Live(0.1f);
            Assert.AreEqual(Speeds.DogRun, mind.Speed, "runs when it is far behind");
            Live(6f);
            Assert.Less(Vector3.Distance(position, master), 3f);
            Assert.AreEqual(0f, mind.Speed, "and rests at his side");
            Vector3 there = position;
            master += new Vector3(0.4f, 0f, 0f);
            Live(1f);
            Assert.AreEqual(there, position, "it doesn't follow every small step");
        }

        [Test]
        public void KeepsUpWithBigFoot() => Assert.Greater(Speeds.DogRun, Speeds.BigFootRun);

        [Test]
        public void BarksAtAStrangerAndThenLeavesThemAloneForAWhile()
        {
            Live(3f);
            strangers.Add(Someone());
            Live(DogMind.BarkTime - 0.2f);
            Assert.AreEqual(DogState.Bark, mind.State);
            Assert.AreEqual(strangers[0].Position, mind.Goal, "it looks at them");
            Assert.That(barks, Is.InRange(4, 6));
            int before = barks;
            Live(DogMind.BarkPause - 0.5f);
            Assert.AreEqual(DogState.Follow, mind.State);
            Assert.LessOrEqual(barks, before + 1);
            Live(2f);
            Assert.AreEqual(DogState.Bark, mind.State, "they are still there");
        }

        [Test]
        public void ThePauseIsOnlyForTheOneItBarkedAt()
        {
            strangers.Add(Someone());
            Live(DogMind.BarkTime + 0.5f);
            strangers.Add(Someone(2));
            Live(0.2f);
            Assert.AreEqual(DogState.Bark, mind.State);
            Assert.AreEqual(2, mind.Target);
        }

        [Test]
        public void SaysNothingWhenHeAlreadyKnows()
        {
            isBusy = true;
            strangers.Add(Someone());
            Live(5f);
            Assert.AreEqual(0, barks);
        }

        [Test]
        public void NeverBarksAtAFriend()
        {
            strangers.Add(Someone());
            Live(1f);
            Assert.AreEqual(DogState.Bark, mind.State);
            int before = barks;
            mind.Befriend(1);
            Live(30f);
            Assert.AreEqual(before, barks);
            Assert.IsTrue(mind.IsFriend(1));
            Assert.IsFalse(mind.IsFriend(2));
        }

        [Test]
        public void RunsToAToyAlsoWhileItBarks()
        {
            strangers.Add(Someone());
            Live(1f);
            var toy = new Vector3(0f, 0f, -10f);
            mind.HearToy(toy);
            Assert.AreEqual(DogState.Fetch, mind.State);
            Assert.AreEqual(Speeds.DogRun, mind.Speed);
            Live(1.5f);
            Assert.AreEqual(DogState.Play, mind.State);
            Assert.Less(Vector3.Distance(position, toy), 1f);
            strangers.Clear();
            Live(DogMind.PlayTime);
            Assert.AreEqual(DogState.Follow, mind.State);
        }

        [Test]
        public void ATreatIsBetterThanAToy()
        {
            mind.HearToy(new Vector3(0f, 0f, -20f));
            var treat = new Vector3(0f, 0f, 4f);
            mind.SmellTreat(treat);
            Assert.AreEqual(treat, mind.Goal);
            mind.HearToy(new Vector3(0f, 0f, -20f));
            Assert.AreEqual(treat, mind.Goal);
            Assert.IsFalse(mind.IsHungry, "one at a time");
            Live(1f);
            Assert.AreEqual(DogState.Eat, mind.State);
            Assert.AreEqual(0, meals);
            Live(DogMind.EatTime);
            Assert.AreEqual(1, meals);
        }

        [Test]
        public void ComesBackIfTheTreatIsGone()
        {
            mind.SmellTreat(new Vector3(0f, 0f, 20f));
            mind.LoseTreat();
            Assert.AreEqual(DogState.Follow, mind.State);
            mind.SmellTreat(new Vector3(0f, 0f, 20f));
            Live(20f, false);
            Assert.AreEqual(DogState.Follow, mind.State, "it can't get there");
        }

        [Test]
        public void HoldsStillWhileHeComesToPetIt()
        {
            Live(3f);
            isCalled = true;
            master = new Vector3(8f, 0f, 0f);
            Vector3 there = position;
            Live(3f);
            Assert.AreEqual(DogState.Wait, mind.State);
            Assert.AreEqual(there, position);
            Assert.AreEqual(master, mind.Goal, "it looks at him");
            isCalled = false;
            Live(0.1f);
            Assert.AreEqual(DogState.Follow, mind.State);
        }
    }
}
