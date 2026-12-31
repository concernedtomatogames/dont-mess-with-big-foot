using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Writes what this computer believes about the match to sync.jsonl: positions on every server tick, facts when they
    /// change, and events as they happen.
    /// </summary>
    [DefaultExecutionOrder(10000)] // After everything has moved in this frame.
    public sealed class SyncRecorder : MonoBehaviour
    {
        // How -BreakSync damages a client. The comparison must notice each one.
        const double BreakAfter = 3.0;

        readonly Dictionary<string, string> facts = new();
        readonly Dictionary<string, string> reported = new();
        readonly Dictionary<string, string> before = new();
        readonly List<string> gone = new();
        readonly Dictionary<ulong, Vector3> frozen = new();
        readonly SyncLine moves = new() { kind = SyncLine.Moves };
        readonly List<IReportsFacts> reporters = new();

        StreamWriter file;
        string path;
        bool away;
        string breaks;
        int lastTick = -1;
        double connectedAt = -1;

        public void Begin(string folder, string whatToBreak)
        {
            path = Path.Combine(folder, "sync.jsonl");
            file = new StreamWriter(path);
            breaks = whatToBreak;
            SyncEvents.Raised += OnEvent;
        }

        void OnDestroy() => Finish();

        /// <summary>Nothing that comes after this is compared.</summary>
        public void Finish()
        {
            SyncEvents.Raised -= OnEvent;
            file?.Dispose();
            file = null;
        }

        void LateUpdate()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (file == null || manager == null || !manager.IsConnectedClient || manager.ShutdownInProgress)
            {
                away = connectedAt >= 0;
                return;
            }

            if (away)
            {
                StartOver();
            }

            double time = manager.ServerTime.Time;
            if (connectedAt < 0)
            {
                connectedAt = time;
            }

            if (IsBroken(manager, "moves"))
            {
                Freeze(manager);
            }

            if (manager.ServerTime.Tick == lastTick)
            {
                return;
            }

            lastTick = manager.ServerTime.Tick;
            Record(manager, time);
        }

        // Back in the match. Nobody can know what happened while they were away, so only what comes now is compared.
        void StartOver()
        {
            away = false;
            file.Dispose();
            file = new StreamWriter(path);
            before.Clear();
            frozen.Clear();
            lastTick = -1;
            connectedAt = -1;
        }

        bool IsBroken(NetworkManager manager, string what) =>
            breaks == what && !manager.IsServer && manager.ServerTime.Time - connectedAt > BreakAfter;

        // Pretends that no more movement arrives from the others.
        void Freeze(NetworkManager manager)
        {
            foreach (NetworkObject one in manager.SpawnManager.SpawnedObjectsList)
            {
                if (one.IsOwner)
                {
                    continue;
                }

                if (!frozen.TryGetValue(one.NetworkObjectId, out Vector3 position))
                {
                    frozen[one.NetworkObjectId] = position = one.transform.position;
                }

                one.transform.position = position;
            }
        }

        void Record(NetworkManager manager, double time)
        {
            facts.Clear();
            moves.time = time;
            moves.clock = Time.unscaledTimeAsDouble;
            moves.moves.Clear();
            foreach (NetworkObject one in manager.SpawnManager.SpawnedObjectsList)
            {
                string id = one.NetworkObjectId + " " + one.name.Replace("(Clone)", "");
                moves.moves.Add(new SyncMove { id = id, position = one.transform.position });
                facts[id + ".owner"] = one.OwnerClientId.ToString();

                one.GetComponents(reporters);
                foreach (IReportsFacts reporter in reporters)
                {
                    reported.Clear();
                    reporter.ReportFacts(reported);
                    foreach (KeyValuePair<string, string> fact in reported)
                    {
                        facts[id + "." + fact.Key] = fact.Value;
                    }
                }
            }

            Write(moves);
            if (IsBroken(manager, "facts"))
            {
                // Pretends that one update was wrong and the rest never came.
                foreach (string key in new List<string>(facts.Keys))
                {
                    facts[key] = "broken";
                }
            }

            WriteChangedFacts(time);
        }

        void WriteChangedFacts(double time)
        {
            foreach (KeyValuePair<string, string> fact in facts)
            {
                if (!before.TryGetValue(fact.Key, out string old) || old != fact.Value)
                {
                    before[fact.Key] = fact.Value;
                    Write(new SyncLine { kind = SyncLine.Fact, time = time, key = fact.Key, value = fact.Value });
                }
            }

            gone.Clear();
            foreach (string key in before.Keys)
            {
                if (!facts.ContainsKey(key))
                {
                    gone.Add(key);
                }
            }

            foreach (string key in gone)
            {
                before.Remove(key);
                Write(new SyncLine { kind = SyncLine.Fact, time = time, key = key, value = "" });
            }
        }

        void OnEvent(string description)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (file == null || manager == null || !manager.IsListening || IsBroken(manager, "events"))
            {
                return;
            }

            Write(new SyncLine { kind = SyncLine.Event, time = manager.ServerTime.Time, key = description });
        }

        void Write(SyncLine line) => file.WriteLine(JsonUtility.ToJson(line));
    }
}
