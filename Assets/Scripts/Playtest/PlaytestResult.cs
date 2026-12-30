using System;
using System.Collections.Generic;

namespace DontMess.Playtest
{
    /// <summary>What a run writes to result.json. Tools/playtest.ps1 reads these names.</summary>
    [Serializable]
    public sealed class PlaytestResult
    {
        public string scenario;
        public bool passed;
        public string failure = "";
        public int checks;
        public float seconds;
        public string quality;
        public int width;
        public int height;
        public string gpu;
        public FrameTimes frames;

        /// <summary>When and where each frame over the budget of 33 ms happened, in order.</summary>
        public List<string> slowFrames = new();
        public List<string> screenshots = new();
        public List<string> errors = new();
    }

    [Serializable]
    public struct FrameTimes
    {
        public int count;
        public float averageMs;
        public float p50Ms;
        public float p95Ms;
        public float p99Ms;
        public float worstMs;

        public static FrameTimes From(List<float> milliseconds)
        {
            if (milliseconds.Count == 0)
            {
                return default;
            }

            var sorted = new List<float>(milliseconds);
            sorted.Sort();
            float total = 0f;
            foreach (float frame in sorted)
            {
                total += frame;
            }

            // The slowest frame that the given percentage of all frames stays under or at.
            float Percentile(int percent) => sorted[(percent * sorted.Count + 99) / 100 - 1];

            return new FrameTimes
            {
                count = sorted.Count,
                averageMs = total / sorted.Count,
                p50Ms = Percentile(50),
                p95Ms = Percentile(95),
                p99Ms = Percentile(99),
                worstMs = sorted[sorted.Count - 1],
            };
        }
    }
}
