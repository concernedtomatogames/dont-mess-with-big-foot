using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>One line of sync.jsonl. Only the fields of its kind are used.</summary>
    [Serializable]
    public sealed class SyncLine
    {
        public const string Moves = "moves";
        public const string Fact = "fact";
        public const string Event = "event";

        public string kind;
        /// <summary>Server time in seconds. Every computer in a match agrees on it.</summary>
        public double time;
        /// <summary>Seconds on this computer's own clock, only for moves. Unlike the server time, it never jumps.</summary>
        public double clock;
        public List<SyncMove> moves = new();
        public string key;
        public string value;
    }

    [Serializable]
    public struct SyncMove
    {
        public string id;
        public Vector3 position;
    }

    /// <summary>What one computer believed during a match.</summary>
    public sealed class SyncTrack
    {
        public readonly Dictionary<string, List<(double time, Vector3 position)>> Moves = new();
        public readonly Dictionary<string, List<(double time, string value)>> Facts = new();
        public readonly List<(double time, string name)> Events = new();

        // How far the server time was from where it usually is, at the time of each line of moves.
        readonly List<(double time, double off)> clockErrors = new();

        public double Start { get; private set; } = double.PositiveInfinity;
        public double End { get; private set; } = double.NegativeInfinity;

        public static SyncTrack Parse(IEnumerable<string> lines)
        {
            List<SyncLine> all = lines.Where(line => line.Length > 0).Select(JsonUtility.FromJson<SyncLine>).ToList();
            var track = new SyncTrack();
            track.SteadyMoves(all);
            foreach (SyncLine line in all)
            {
                track.Add(line);
            }

            return track;
        }

        /// <summary>
        /// When packets get lost, Netcode may set a client's server time back or forward at once. Whoever walked at that moment
        /// didn't jump, so the moves get their time from the steady clock, moved to where the server time usually was.
        /// </summary>
        void SteadyMoves(List<SyncLine> lines)
        {
            List<SyncLine> moves = lines.Where(line => line.kind == SyncLine.Moves && line.clock > 0).ToList();
            if (moves.Count == 0)
            {
                return;
            }

            double usual = moves.Select(line => line.time - line.clock).OrderBy(one => one).ElementAt(moves.Count / 2);
            foreach (SyncLine line in moves)
            {
                double steady = line.clock + usual;
                clockErrors.Add((steady, line.time - steady));
                line.time = steady;
            }
        }

        /// <summary>
        /// How far this computer's server time was from where it usually is. After someone joins, Netcode corrects it by up to 0.3 s
        /// in the first 20 seconds.
        /// </summary>
        public double ClockErrorAt(double time)
        {
            int index = clockErrors.BinarySearch((time, double.NegativeInfinity));
            index = index < 0 ? ~index : index;
            return clockErrors.Count == 0 ? 0 : clockErrors[Math.Min(index, clockErrors.Count - 1)].off;
        }

        public void Add(SyncLine line)
        {
            Start = Math.Min(Start, line.time);
            End = Math.Max(End, line.time);
            switch (line.kind)
            {
                case SyncLine.Moves:
                    foreach (SyncMove move in line.moves)
                    {
                        ListFor(Moves, move.id).Add((line.time, move.position));
                    }

                    break;
                case SyncLine.Fact:
                    ListFor(Facts, line.key).Add((line.time, line.value));
                    break;
                case SyncLine.Event:
                    Events.Add((line.time, line.key));
                    break;
            }
        }

        /// <summary>The value at that moment, or null if the fact was unknown or gone.</summary>
        public string FactAt(string key, double time)
        {
            string value = null;
            if (Facts.TryGetValue(key, out List<(double time, string value)> changes))
            {
                foreach ((double changedAt, string changedTo) in changes)
                {
                    if (changedAt > time)
                    {
                        break;
                    }

                    value = changedTo.Length > 0 ? changedTo : null;
                }
            }

            return value;
        }

        /// <summary>True if the fact had this value at some moment between the two.</summary>
        public bool HadFact(string key, string value, double from, double to)
        {
            if (FactAt(key, from) == value)
            {
                return true;
            }

            return Facts.TryGetValue(key, out List<(double time, string value)> changes)
                && changes.Any(one => one.time > from && one.time <= to && (one.value.Length > 0 ? one.value : null) == value);
        }

        static List<T> ListFor<T>(Dictionary<string, List<T>> lists, string key)
        {
            if (!lists.TryGetValue(key, out List<T> list))
            {
                lists[key] = list = new List<T>();
            }

            return list;
        }
    }
}
