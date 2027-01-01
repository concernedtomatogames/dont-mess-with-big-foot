using System;
using System.Collections.Generic;
using DontMess.Playtest;
using NUnit.Framework;
using UnityEngine;

namespace DontMess.Tests
{
    public class SyncComparisonTests
    {
        const double Length = 10.0;
        const double Tick = 1.0 / 30.0;

        // Someone walking in circles at 3 m/s.
        static Vector3 Walk(double time) => new(3f * Mathf.Cos((float)time), 0f, 3f * Mathf.Sin((float)time));

        static SyncTrack Track(Func<double, Vector3> path, double length = Length)
        {
            var track = new SyncTrack();
            for (double time = 0; time < length; time += Tick)
            {
                var line = new SyncLine { kind = SyncLine.Moves, time = time };
                line.moves.Add(new SyncMove { id = "1 Walker", position = path(time) });
                track.Add(line);
            }

            return track;
        }

        static void AddFact(SyncTrack track, double time, string value) =>
            track.Add(new SyncLine { kind = SyncLine.Fact, time = time, key = "meter", value = value });

        static void AddEvent(SyncTrack track, double time, string name) =>
            track.Add(new SyncLine { kind = SyncLine.Event, time = time, key = name });

        static void AssertFails(SyncReport report, string about)
        {
            Assert.IsFalse(report.passed);
            Assert.AreEqual(1, report.differences.Count);
            StringAssert.Contains(about, report.differences[0]);
        }

        [Test]
        public void PassesWhenBothAgree()
        {
            SyncReport report = SyncComparison.Compare(Track(Walk), Track(Walk));

            Assert.IsTrue(report.passed, string.Join("\n", report.differences));
            Assert.Greater(report.moveSamples, 200);
        }

        [Test]
        public void AllowsForInterpolationDelay()
        {
            Assert.IsTrue(SyncComparison.Compare(Track(Walk), Track(time => Walk(time - 0.2))).passed);
            // The host is the one who sees a client's own photographer late.
            Assert.IsTrue(SyncComparison.Compare(Track(time => Walk(time - 0.2)), Track(Walk)).passed);
        }

        [Test]
        public void AllowsForAClockThatIsCorrectedSlowly()
        {
            static Vector3 Run(double time) => Walk(time * 2);

            SyncReport report = SyncComparison.Compare(Track(Run), Track(time => Run(time - 0.25 + 0.01 * time)));

            Assert.IsTrue(report.passed, string.Join("\n", report.differences));
        }

        // Written and read like a real recording. Between the seconds 4 and 6 the server time of this computer is set back.
        static SyncTrack TrackWithAClockThatJumps(Func<double, Vector3> path)
        {
            var lines = new List<string>();
            for (double time = 0; time < Length; time += Tick)
            {
                var line = new SyncLine { kind = SyncLine.Moves, time = time is > 4 and < 6 ? time - 0.4 : time, clock = time + 70 };
                line.moves.Add(new SyncMove { id = "1 Walker", position = path(time) });
                lines.Add(JsonUtility.ToJson(line));
            }

            return SyncTrack.Parse(lines);
        }

        [Test]
        public void AClockThatJumpsDoesntMoveAnyone()
        {
            static Vector3 Run(double time) => Walk(time * 2);

            SyncReport report = SyncComparison.Compare(Track(time => Run(time - 0.2)), TrackWithAClockThatJumps(Run));

            Assert.IsTrue(report.passed, string.Join("\n", report.differences));
        }

        [Test]
        public void FailsWhenAnObjectJumpsWithTheClock()
        {
            static Vector3 Run(double time) => Walk(time * 2);

            AssertFails(
                SyncComparison.Compare(Track(Run), TrackWithAClockThatJumps(time => Run(time is > 4 and < 6 ? time - 0.4 : time))),
                "Position of 1 Walker");
        }

        // Bigfoot can be put somewhere else. That arrives at once, but his steps arrive with a delay.
        [Test]
        public void AJumpToAnotherPlaceDoesntHideTheDelayOfTheSteps()
        {
            static Vector3 After(double time, double jump) => Walk(time * 2) + (time < jump ? Vector3.zero : 80f * Vector3.right);

            SyncReport report = SyncComparison.Compare(
                Track(time => After(time, 5)), Track(time => After(time - 0.2, 4.8)));

            Assert.IsTrue(report.passed, string.Join("\n", report.differences));
        }

        [Test]
        public void FailsWhenAJumpNeverArrives()
        {
            AssertFails(
                SyncComparison.Compare(Track(time => Walk(time) + (time < 5 ? Vector3.zero : 80f * Vector3.right)), Track(Walk)),
                "Position of 1 Walker");
        }

        [Test]
        public void FailsWhenTheDelayChangesALot()
        {
            static Vector3 Run(double time) => Walk(time * 2);

            AssertFails(
                SyncComparison.Compare(Track(Run), Track(time => Run(time - (time < 5 ? 0.05 : 0.45)))), "Position of 1 Walker");
        }

        [Test]
        public void FailsWhenTheDelayIsTooLong()
        {
            AssertFails(SyncComparison.Compare(Track(Walk), Track(time => Walk(time - 0.9))), "Position of 1 Walker");
        }

        [Test]
        public void FailsWhenAnObjectStopsMoving()
        {
            AssertFails(SyncComparison.Compare(Track(Walk), Track(time => Walk(Math.Min(time, 5)))), "Position of 1 Walker");
        }

        [Test]
        public void FailsOnASingleBigJump()
        {
            Vector3 Jump(double time) => Walk(time) + (Math.Abs(time - 5) < 0.05 ? 2f * Vector3.up : Vector3.zero);

            AssertFails(SyncComparison.Compare(Track(Walk), Track(Jump)), "Position of 1 Walker");
        }

        // Someone walks when they have just joined and flies at the end, and meanwhile Netcode corrects their clock.
        [TestCase(0.3, true)]
        [TestCase(0, false)]
        public void AClockThatIsBeingCorrectedIsNoDifference(double corrected, bool passes)
        {
            const double length = 20;
            Vector3 Path(double time) => new((float)(3 * Math.Min(time, 3) + 9 * Math.Max(time - 18, 0)), 0f, 0f);
            double Late(double time) => 0.3 * Math.Min(time / 18, 1);
            var lines = new List<string>();
            for (double time = 0; time < length; time += Tick)
            {
                double said = time - corrected * Math.Min(time / 18, 1);
                var line = new SyncLine { kind = SyncLine.Moves, time = said, clock = time + 70 };
                line.moves.Add(new SyncMove { id = "1 Walker", position = Path(corrected > 0 ? said : time - Late(time)) });
                lines.Add(JsonUtility.ToJson(line));
            }

            SyncReport report = SyncComparison.Compare(Track(Path, length), SyncTrack.Parse(lines));
            Assert.AreEqual(passes, report.passed, string.Join("\n", report.differences));
        }

        // Like a yogurt that touched someone: the other computers go on for a moment, until they hear about it.
        [TestCase(0.19, true)]
        [TestCase(0.4, false)]
        public void SomethingShortMayBeElsewhereForAMoment(double moment, bool passes)
        {
            const double length = 2.6;
            Vector3 Late(double time) => time > 1.5 && time < 1.5 + moment ? new Vector3(0.6f, 0f, 0f) : Vector3.zero;
            Assert.AreEqual(passes, SyncComparison.Compare(Track(_ => Vector3.zero, length), Track(Late, length)).passed);
        }

        [Test]
        public void FactsHaveAMomentToSettle()
        {
            SyncTrack host = Track(Walk);
            SyncTrack onTime = Track(Walk);
            SyncTrack late = Track(Walk);
            foreach (SyncTrack track in new[] { host, onTime, late })
            {
                AddFact(track, 0, "0");
            }

            AddFact(host, 5, "100");
            // Lost twice in a row.
            AddFact(onTime, 5.51, "100");
            AddFact(late, 5.7, "100");

            Assert.IsTrue(SyncComparison.Compare(host, onTime).passed);
            AssertFails(SyncComparison.Compare(host, late), "Fact meter");
        }

        [Test]
        public void EachQuickChangeHasItsOwnTimeToSettle()
        {
            SyncTrack host = Track(Walk);
            SyncTrack onTime = Track(Walk);
            SyncTrack late = Track(Walk);
            foreach (SyncTrack track in new[] { host, onTime, late })
            {
                AddFact(track, 0, "stands");
            }

            // Never the same at the same time between 5 and 5.7, but each change takes 0.35 s to arrive.
            AddFact(host, 5, "runs");
            AddFact(host, 5.35, "stands");
            AddFact(onTime, 5.35, "runs");
            AddFact(onTime, 5.7, "stands");
            // The second change takes 0.8 s.
            AddFact(late, 5.35, "runs");
            AddFact(late, 6.15, "stands");

            SyncReport report = SyncComparison.Compare(host, onTime);
            Assert.IsTrue(report.passed, string.Join("\n", report.differences));
            AssertFails(SyncComparison.Compare(host, late), "Fact meter");
        }

        [Test]
        public void FailsWhenAnObjectIsMissingItsFacts()
        {
            SyncTrack host = Track(Walk);
            AddFact(host, 2, "0");

            AssertFails(SyncComparison.Compare(host, Track(Walk)), "the client nothing");
        }

        [Test]
        public void EventsMustHappenExactlyOnce()
        {
            SyncTrack host = Track(Walk);
            SyncTrack same = Track(Walk);
            SyncTrack twice = Track(Walk);
            AddEvent(host, 5, "photo 1");
            AddEvent(same, 5.1, "photo 1");
            AddEvent(twice, 5.1, "photo 1");
            AddEvent(twice, 5.2, "photo 1");

            Assert.IsTrue(SyncComparison.Compare(host, same).passed);
            AssertFails(SyncComparison.Compare(host, twice), "Event \"photo 1\"");
            AssertFails(SyncComparison.Compare(host, Track(Walk)), "Event \"photo 1\"");
        }

        [Test]
        public void FailsWhenThereIsNothingToCompare()
        {
            Assert.IsFalse(SyncComparison.Compare(new SyncTrack(), new SyncTrack()).passed);
        }

        [Test]
        public void ReadsBackWhatItWrites()
        {
            var line = new SyncLine { kind = SyncLine.Moves, time = 1.25 };
            line.moves.Add(new SyncMove { id = "1 Walker", position = new Vector3(1f, 2f, 3f) });

            SyncTrack track = SyncTrack.Parse(new[] { JsonUtility.ToJson(line), "" });

            Assert.AreEqual(1.25, track.Moves["1 Walker"][0].time);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), track.Moves["1 Walker"][0].position);
        }
    }
}
