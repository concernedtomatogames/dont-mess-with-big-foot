using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    [Serializable]
    public sealed class SyncReport
    {
        public bool passed;
        public int moveSamples;
        public int facts;
        public int events;
        public List<string> movement = new();
        public List<string> differences = new();
    }

    /// <summary>
    /// Compares what the host and a client believed. The limits come from "Two-instance sync test" in TO-DO.md.
    /// </summary>
    public static class SyncComparison
    {
        public const float UsualDistance = 0.3f;
        public const float WorstDistance = 1.5f;
        public const double SettleTime = 0.5;
        // With 100 ms and 2% loss, news that is lost twice in a row arrives after 0.505 s. That is rare, but a match has hundreds of them.
        const double FactSettleTime = 0.6;
        /// <summary>
        /// Someone who has just come in hears what their arrival changed after one more trip there and back than of anything else.
        /// </summary>
        const double JoinTime = 1.0;

        // An object is drawn a little in the past everywhere except on the computer that moves it. More than this
        // and players would notice.
        const double MaxDelay = 0.5;
        const double DelayStep = 1.0 / 60.0;
        // Netcode corrects a client's clock little by little, so the delay changes slowly during a match. Each window of
        // time may have its own, close to the usual one.
        const double DelayDrift = 0.1;
        const double FineDelayStep = 0.005;
        const double Window = 2.0;
        // Fewer samples than this can't tell a delay from an error.
        const int MinWindowSamples = 15;
        const double FactStep = 0.05;
        // Nothing in the game moves this far, this fast, between two samples.
        const float JumpDistance = 3f;
        const float JumpSpeed = 40f;
        // Too few samples can't prove anything.
        const int MinSamples = 30;
        // A yogurt flies at 18 m/s and exists for a second or two. The news that it touched someone takes a moment, about 0.2 s or
        // this many samples, and in one slow frame of 0.1 s it flies 1.8 m. Who it hits is a fact, and that must match exactly.
        const int ShortLife = 100;
        const int ShortMoment = 6;
        const float WorstOfShort = 2f;

        public static SyncReport Compare(SyncTrack host, SyncTrack client)
        {
            var report = new SyncReport();
            double start = Math.Max(host.Start, client.Start) + JoinTime;
            double end = Math.Min(host.End, client.End);
            if (end - start < 1.0)
            {
                report.differences.Add("The two recordings share less than a second, there is nothing to compare");
                return report;
            }

            CompareMoves(host, client, start, end, report);
            CompareFacts(host, client, start, end, report);
            CompareEvents(host, client, start, end, report);
            report.passed = report.differences.Count == 0;
            return report;
        }

        static void CompareMoves(SyncTrack host, SyncTrack client, double start, double end, SyncReport report)
        {
            foreach (string id in host.Moves.Keys.Intersect(client.Moves.Keys))
            {
                List<(double time, Vector3 position)> truth = host.Moves[id];
                // A jump to another place arrives at once, without the delay of the moves. It has the same time to settle as a
                // fact.
                double[] jumps = Jumps(truth);
                List<(double time, Vector3 position)> seen = client.Moves[id]
                    .Where(one => one.time >= start && one.time <= end)
                    .Where(one => !jumps.Any(jump => Math.Abs(one.time - jump) < SettleTime))
                    .ToList();

                (List<float> all, double usualDelay) = Closest(truth, seen, -MaxDelay, MaxDelay, DelayStep, MinSamples);
                if (all == null)
                {
                    continue;
                }

                // The same by the server time of that moment. It explains the windows in which Netcode was still correcting it.
                List<(double time, Vector3 position)> byServerTime = seen
                    .Select(one => (one.time + client.ClockErrorAt(one.time), one.position)).OrderBy(one => one.Item1).ToList();
                (List<float> allByServerTime, double serverDelay) = Closest(truth, byServerTime, -MaxDelay, MaxDelay, DelayStep, MinSamples);

                var best = new List<float>();
                double leastDelay = double.PositiveInfinity;
                double mostDelay = double.NegativeInfinity;
                foreach (var window in seen.GroupBy(one => (int)((one.time - start) / Window)))
                {
                    List<(double time, Vector3 position)> samples = window.ToList();
                    (List<float> distances, double delay) = ClosestTo(usualDelay, 0, truth, samples);
                    if (allByServerTime != null)
                    {
                        double error = client.ClockErrorAt(samples[samples.Count / 2].time);
                        (List<float> others, double otherDelay) = ClosestTo(serverDelay, error, truth, samples);
                        if (distances != null && others != null && others.Count >= distances.Count && Score(others) < Score(distances))
                        {
                            (distances, delay) = (others, otherDelay);
                        }
                    }

                    if (distances == null)
                    {
                        // Too short to have its own.
                        best.AddRange(Distances(truth, samples, usualDelay));
                        continue;
                    }

                    best.AddRange(distances);
                    leastDelay = Math.Min(leastDelay, delay);
                    mostDelay = Math.Max(mostDelay, delay);
                }

                if (double.IsInfinity(leastDelay))
                {
                    leastDelay = mostDelay = usualDelay;
                }

                best.Sort();
                bool isShort = best.Count < ShortLife;
                float usual = best[best.Count - 1 - (isShort ? ShortMoment : best.Count * 5 / 100)];
                float worst = best[best.Count - 1];
                report.moveSamples += best.Count;
                string summary = FormattableString.Invariant(
                    $"{id}: 95% within {usual:0.00} m, worst {worst:0.00} m, {leastDelay * 1000:0} to {mostDelay * 1000:0} ms behind, {best.Count} samples");
                report.movement.Add(summary);
                if (usual > UsualDistance || worst > (isShort ? WorstOfShort : WorstDistance))
                {
                    report.differences.Add("Position of " + summary);
                }
            }

            if (report.moveSamples == 0)
            {
                report.differences.Add("No object was recorded long enough on both computers");
            }
        }

        static double[] Jumps(List<(double time, Vector3 position)> truth) =>
            Enumerable.Range(1, Math.Max(truth.Count - 1, 0))
                .Where(i => Vector3.Distance(truth[i - 1].position, truth[i].position)
                    > Math.Max(JumpDistance, JumpSpeed * (truth[i].time - truth[i - 1].time)))
                .Select(i => truth[i].time)
                .ToArray();

        /// <summary>The same for a short time, in which the delay is close to the usual one.</summary>
        /// <param name="clockError">From <see cref="SyncTrack.ClockErrorAt"/>, if the usual delay is by the server time.</param>
        static (List<float> distances, double delay) ClosestTo(
            double usual, double clockError, List<(double time, Vector3 position)> truth, List<(double time, Vector3 position)> seen) =>
            Closest(truth, seen, Math.Max(usual - DelayDrift, -MaxDelay) - clockError, Math.Min(usual + DelayDrift, MaxDelay) - clockError,
                FineDelayStep, MinWindowSamples);

        static double Score(List<float> distances) => distances.Average(one => (double)one * one);

        /// <summary>The delay that explains the differences best, and what is left of them. Null with too few samples.</summary>
        static (List<float> distances, double delay) Closest(
            List<(double time, Vector3 position)> truth, List<(double time, Vector3 position)> seen,
            double from, double to, double step, int minSamples)
        {
            List<float> best = null;
            double bestDelay = 0;
            double bestScore = double.PositiveInfinity;
            for (double delay = from; delay <= to; delay += step)
            {
                List<float> distances = Distances(truth, seen, delay);
                if (distances.Count < minSamples)
                {
                    continue;
                }

                double score = Score(distances);
                // A still object fits every delay, so prefer the smallest one.
                if (score < bestScore - 1e-6 || (score < bestScore + 1e-6 && Math.Abs(delay) < Math.Abs(bestDelay)))
                {
                    (best, bestDelay, bestScore) = (distances, delay, Math.Min(score, bestScore));
                }
            }

            return (best, bestDelay);
        }

        static List<float> Distances(
            List<(double time, Vector3 position)> truth, List<(double time, Vector3 position)> seen, double delay)
        {
            var distances = new List<float>(seen.Count);
            int next = 1;
            foreach ((double time, Vector3 position) in seen)
            {
                double wanted = time - delay;
                while (next < truth.Count && truth[next].time < wanted)
                {
                    next++;
                }

                if (next >= truth.Count)
                {
                    break;
                }

                (double time, Vector3 position) before = truth[next - 1];
                (double time, Vector3 position) after = truth[next];
                if (wanted < before.time)
                {
                    continue;
                }

                var share = (float)((wanted - before.time) / Math.Max(after.time - before.time, 1e-6));
                distances.Add(Vector3.Distance(position, Vector3.Lerp(before.position, after.position, share)));
            }

            return distances;
        }

        static void CompareFacts(SyncTrack host, SyncTrack client, double start, double end, SyncReport report)
        {
            foreach (string key in host.Facts.Keys.Union(client.Facts.Keys))
            {
                report.facts++;
                double differentSince = double.NaN;
                for (double time = start; time <= end; time += FactStep)
                {
                    string expected = host.FactAt(key, time);
                    string actual = client.FactAt(key, time);
                    if (expected == actual)
                    {
                        differentSince = double.NaN;
                        continue;
                    }

                    if (double.IsNaN(differentSince))
                    {
                        differentSince = time;
                    }
                    // Two quick changes in a row may each arrive in time and still leave no moment in which both agree. So one of
                    // them may show what the other one showed a moment ago.
                    else if (time - differentSince > FactSettleTime
                        && !host.HadFact(key, actual, time - FactSettleTime, time)
                        && !client.HadFact(key, expected, time - FactSettleTime, time))
                    {
                        report.differences.Add(FormattableString.Invariant(
                            $"Fact {key} at {differentSince:0.0} s: the host has {expected ?? "nothing"}, the client {actual ?? "nothing"}"));
                        break;
                    }
                }
            }
        }

        static void CompareEvents(SyncTrack host, SyncTrack client, double start, double end, SyncReport report)
        {
            Dictionary<string, int> hostCounts = Count(host.Events);
            Dictionary<string, int> clientCounts = Count(client.Events);
            foreach (string name in hostCounts.Keys.Union(clientCounts.Keys))
            {
                report.events++;
                hostCounts.TryGetValue(name, out int onHost);
                clientCounts.TryGetValue(name, out int onClient);
                // An event at the very edge of the recording may have been on its way to the other computer.
                double time = host.Events.Concat(client.Events).First(one => one.name == name).time;
                bool atTheEdge = time < start || time > end - SettleTime;
                if (onHost > 1 || onClient > 1 || (onHost != onClient && !atTheEdge))
                {
                    report.differences.Add(FormattableString.Invariant(
                        $"Event \"{name}\" at {time:0.0} s: {onHost} on the host, {onClient} on the client"));
                }
            }
        }

        static Dictionary<string, int> Count(List<(double time, string name)> events) =>
            events.GroupBy(one => one.name).ToDictionary(group => group.Key, group => group.Count());
    }
}
