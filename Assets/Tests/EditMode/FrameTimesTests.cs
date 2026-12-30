using System.Collections.Generic;
using DontMess.Playtest;
using NUnit.Framework;

namespace DontMess.Tests
{
    public class FrameTimesTests
    {
        [Test]
        public void SummarizesFrames()
        {
            var frames = new List<float>();
            for (int i = 100; i >= 1; i--)
            {
                frames.Add(i);
            }

            FrameTimes times = FrameTimes.From(frames);

            Assert.AreEqual(100, times.count);
            Assert.AreEqual(50.5f, times.averageMs, 0.001f);
            Assert.AreEqual(50f, times.p50Ms);
            Assert.AreEqual(95f, times.p95Ms);
            Assert.AreEqual(99f, times.p99Ms);
            Assert.AreEqual(100f, times.worstMs);
        }

        [Test]
        public void SurvivesNoFrames()
        {
            Assert.AreEqual(0, FrameTimes.From(new List<float>()).count);
        }
    }
}
