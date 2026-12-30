using System;
using System.Collections.Generic;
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

        public double Start { get; private set; } = double.PositiveInfinity;
        public double End { get; private set; } = double.NegativeInfinity;

        public static SyncTrack Parse(IEnumerable<string> lines)
        {
            var track = new SyncTrack();
            foreach (string line in lines)
            {
                if (line.Length > 0)
                {
                    track.Add(JsonUtility.FromJson<SyncLine>(line));
                }
            }

            return track;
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
