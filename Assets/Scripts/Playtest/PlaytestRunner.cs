using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace DontMess.Playtest
{
    /// <summary>
    /// Plays the scenario named on the command line, writes result.json and closes the game with exit code 0 or 1.
    /// Without "-scenario" it does nothing.
    /// </summary>
    public sealed class PlaytestRunner : MonoBehaviour
    {
        const int MaxShotWidth = 1280;
        const string SharedShotMessage = "playtest.shot";
        // Loading and taking a screenshot are slow on purpose. They say nothing about how the game runs.
        const int FramesToSkipAfterHitch = 3;
        const float FrameBudget = 33f;
        // Before he has special yogurts, which would surprise the scenarios about other things.
        const float UsualHour = 8.5f;

        readonly PlaytestResult result = new();
        readonly List<float> frames = new(8192);
        readonly Stack<IEnumerator> steps = new();
        readonly Dictionary<string, int> sharedShots = new();
        readonly List<string> expectedErrors = new();

        Scenario scenario;
        BigFoot calmed;
        Dog calmedDog;
        MatchClock heldClock;
        FrameCauses causes;
        string folder;
        float startedAt;
        float timeLimit;
        int framesToSkip = FramesToSkipAfterHitch;
        bool listening;
        bool finished;

        public Bot Bot { get; private set; }

        /// <summary>0 is the host.</summary>
        public int Player { get; private set; }

        public int Players { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartFromCommandLine()
        {
            if (LaunchOptions.Current.Has("scenario"))
            {
                Mute();
                var holder = new GameObject("Playtest");
                DontDestroyOnLoad(holder);
                holder.AddComponent<PlaytestRunner>();
            }
        }

        void Awake()
        {
            LaunchOptions options = LaunchOptions.Current;
            folder = options.Get("out", Path.Combine(Application.persistentDataPath, "Playtest"));
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += OnLog;

            Player = options.GetInt("player", 0);
            Players = options.GetInt("players", 1);
            if (Players > 1)
            {
                gameObject.AddComponent<SyncRecorder>().Begin(folder, options.Get("breakSync"));
            }

            string quality = options.Get("quality");
            int level = Array.IndexOf(QualitySettings.names, quality);
            if (level >= 0)
            {
                QualitySettings.SetQualityLevel(level, true);
            }

            Bot = new Bot(options.Get("device", "gamepad") == "keyboard" ? BotDevice.KeyboardAndMouse : BotDevice.Gamepad);
            result.scenario = options.Get("scenario");
            causes = new FrameCauses();
            startedAt = Time.realtimeSinceStartup;
            timeLimit = float.PositiveInfinity;

            Preferences.UseDefaults();
            if (Scenario.All.TryGetValue(result.scenario, out scenario))
            {
                MatchFlow.SkipsArrival = !scenario.ShowsArrival;
                FirstNotes.AreOff = !scenario.ShowsNotes;
                PrepareMenu();
                timeLimit = scenario.TimeLimit;
                steps.Push(PlayThenPart());
                StartCoroutine(Play());
            }
            else
            {
                Finish("There is no scenario called \"" + result.scenario + "\". Known: " + string.Join(", ", Scenario.All.Keys));
            }
        }

        /// <summary>Nobody wants to hear a playtest. The volume stays as it is, because the menu's scenario checks it.</summary>
        static void Mute() => AudioListener.pause = true;

        void Update()
        {
            Mute();
            bool hadGarbage = causes.CollectedGarbage();
            if (framesToSkip > 0)
            {
                framesToSkip--;
            }
            else
            {
                float milliseconds = Time.unscaledDeltaTime * 1000f;
                frames.Add(milliseconds);
                if (milliseconds > FrameBudget && result.slowFrames.Count < 200 && Camera.main != null)
                {
                    result.slowFrames.Add($"{milliseconds:0.0} ms at {Time.realtimeSinceStartup - startedAt:0.00} s, camera at "
                        + $"{Camera.main.transform.position:0}, after shot {result.screenshots.Count}: {(hadGarbage ? "garbage, " : "")}{causes.Describe()}");
                }
            }

            CalmBigFoot();
            HoldClock();
            ListenForSharedShots();
            if (Time.realtimeSinceStartup - startedAt > timeLimit)
            {
                Finish("Out of time after " + timeLimit + " seconds");
            }
        }

        /// <summary>What a bot is called until it writes another name. The one of whoever uses the computer must not get into the pictures.</summary>
        public static string NameOf(int player) => new[] { "Ana", "Bruno", "Carla", "Diego", "Elena", "Franco" }[player % 6];

        void PrepareMenu()
        {
            PlayerName.Usual = NameOf(Player);
            if (Menu.Current == null)
            {
                return;
            }

            if (scenario.UsesMenu)
            {
                Menu.Current.StayOutOfTheWay(scenario.UsesStudio);
            }
            else
            {
                Menu.Current.gameObject.SetActive(false);
            }
        }

        void CalmBigFoot()
        {
            // Every match has another one.
            if (scenario is { BigFootIsFree: false } && BigFoot.Current != null && BigFoot.Current != calmed && BigFoot.Current.IsServer)
            {
                calmed = BigFoot.Current;
                BigFoot.Current.MakePuppet(true);
            }

            if (scenario is { DogIsFree: false } && Dog.Current != null && Dog.Current != calmedDog && Dog.Current.IsServer)
            {
                calmedDog = Dog.Current;
                Dog.Current.MakePuppet(true);
            }
        }

        // The option "-hour" also changes the light of the scenarios without a match.
        void HoldClock()
        {
            float hour = LaunchOptions.Current.GetFloat("hour", -1f);
            bool runs = scenario is { ClockRuns: true };
            if (hour >= 0f && !runs && DayLight.Current != null)
            {
                DayLight.Current.Held = hour;
            }

            MatchClock clock = MatchClock.Current;
            if (clock == null || clock == heldClock || !clock.IsServer)
            {
                return;
            }

            heldClock = clock;
            if (!runs || hour >= 0f)
            {
                // The late levels are never played by day.
                float usual = Mathf.Max(UsualHour, MatchLevel.Current.Settings.startHour);
                clock.Set(hour >= 0f ? hour : usual, runs ? DayTime.HoursPerSecond : 0f);
            }
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            Bot?.Dispose();
            causes?.Dispose();
        }

        // Unity's own nested coroutines hide exceptions from the caller, so a failed check would hang the run.
        IEnumerator Play()
        {
            while (steps.Count > 0 && !finished)
            {
                object current = null;
                try
                {
                    if (steps.Peek().MoveNext())
                    {
                        current = steps.Peek().Current;
                    }
                    else
                    {
                        steps.Pop();
                        continue;
                    }
                }
                catch (CheckFailed failed)
                {
                    Finish(failed.Message);
                    yield break;
                }
                catch (Exception exception)
                {
                    Finish(exception.ToString());
                    yield break;
                }

                if (current is IEnumerator inner)
                {
                    steps.Push(inner);
                }
                else
                {
                    yield return current;
                }
            }

            Finish("");
        }

        // The clients go first. If the host closed the match early, the others couldn't finish.
        IEnumerator PlayThenPart()
        {
            yield return scenario.Run(this);
            NetworkManager manager = NetworkManager.Singleton;
            if (Players > 1 && manager != null && manager.IsHost)
            {
                yield return WaitUntil(() => manager.ConnectedClientsIds.Count == 1, 20f, "the other players to finish");
            }
        }

        public void Check(bool condition, string expected)
        {
            result.checks++;
            if (!condition)
            {
                throw new CheckFailed("Expected: " + expected);
            }
        }

        /// <summary>Netcode writes an error when it can't connect, also if the scenario wants exactly that.</summary>
        /// <param name="start">How the message begins.</param>
        public void ExpectError(string start) => expectedErrors.Add(start);

        public IEnumerator WaitUntil(Func<bool> condition, float seconds, string expected)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Check(condition(), expected + " within " + seconds + " s");
        }

        public IEnumerator Wait(float seconds)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }
        }

        /// <summary>
        /// Waits until everyone is in the match. A bot that plays alone opens its own, because the launcher only connects
        /// two or more.
        /// </summary>
        public IEnumerator WaitForEveryone()
        {
            var session = FindAnyObjectByType<Session>();
            if (Players == 1 && session.State == SessionStatus.Offline)
            {
                // Away from the ports of the runs with more players.
                Check(session.Host((ushort)UnityEngine.Random.Range(40000, 60000)), "to open a match");
            }

            yield return WaitUntil(() => Photographer.All.Count == Players, 20f, "to see everyone");
        }

        /// <summary>
        /// Waits until this computer has loaded everything and the game runs without stops. During the first seconds it may freeze
        /// for half a second at a time, and the others would see whoever moves then in the wrong place.
        /// </summary>
        public IEnumerator WaitUntilSmooth()
        {
            const float longFrame = 0.05f;
            const float smoothFor = 2f;
            float limit = Time.realtimeSinceStartup + 20f;
            for (float smooth = 0f; smooth < smoothFor && Time.realtimeSinceStartup < limit;)
            {
                yield return null;
                smooth = Time.unscaledDeltaTime < longFrame ? smooth + Time.unscaledDeltaTime : 0f;
            }
        }

        /// <summary>Saves what is on screen, scaled down to at most 1280 px wide.</summary>
        public IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D small = ScreenPicture.Take(MaxShotWidth);
            string file = name + ".png";
            File.WriteAllBytes(Path.Combine(folder, file), small.EncodeToPNG());
            result.screenshots.Add(file);
            Destroy(small);
            framesToSkip = FramesToSkipAfterHitch;
        }

        /// <summary>A screenshot from nearer than the players get, to look at a model. For one frame, the eyes aren't theirs.</summary>
        public IEnumerator CloseUp(string name, Vector3 from, Vector3 at)
        {
            var view = Photographer.Local.GetComponent<PhotographerView>();
            bool wasOn = view.enabled;
            view.enabled = false;
            Camera.main.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            yield return Shot(name);
            view.enabled = wasOn;
        }

        /// <summary>
        /// Every player takes a screenshot of the same moment. They must all ask for it, and the host decides when.
        /// </summary>
        public IEnumerator SharedShot(string name)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager.IsHost)
            {
                int tick = manager.ServerTime.Tick + (int)manager.NetworkConfig.TickRate;
                using (var writer = new FastBufferWriter(256, Allocator.Temp))
                {
                    writer.WriteValueSafe(name);
                    writer.WriteValueSafe(tick);
                    manager.CustomMessagingManager.SendNamedMessageToAll(SharedShotMessage, writer);
                }

                sharedShots[name] = tick;
            }

            yield return WaitUntil(() => sharedShots.ContainsKey(name), 20f, "the host to call for the shot " + name);
            yield return WaitUntil(() => manager.ServerTime.Tick >= sharedShots[name], 5f, "the moment of the shot " + name);
            yield return Shot(name);
        }

        void ListenForSharedShots()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || manager.IsHost)
            {
                // Whoever comes back has a new connection, and has to listen to that one.
                listening = false;
                return;
            }

            if (listening)
            {
                return;
            }

            listening = true;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(SharedShotMessage, (_, reader) =>
            {
                reader.ReadValueSafe(out string name);
                reader.ReadValueSafe(out int tick);
                sharedShots[name] = tick;
            });
        }

        void OnLog(string message, string stackTrace, LogType type)
        {
            if (expectedErrors.Exists(message.StartsWith))
            {
                return;
            }

            if (type is LogType.Error or LogType.Exception or LogType.Assert && result.errors.Count < 50)
            {
                result.errors.Add(message);
            }
        }

        void Finish(string failure)
        {
            if (finished)
            {
                return;
            }

            finished = true;
            if (failure.Length == 0 && result.errors.Count > 0)
            {
                failure = "The scenario ended, but there were errors in the log";
            }

            result.passed = failure.Length == 0;
            result.failure = failure;
            result.seconds = Time.realtimeSinceStartup - startedAt;
            result.quality = QualitySettings.names[QualitySettings.GetQualityLevel()];
            result.width = Screen.width;
            result.height = Screen.height;
            result.gpu = SystemInfo.graphicsDeviceName;
            result.frames = FrameTimes.From(frames);
            File.WriteAllText(Path.Combine(folder, "result.json"), JsonUtility.ToJson(result, true));
            Application.Quit(result.passed ? 0 : 1);
        }

        sealed class CheckFailed : Exception
        {
            public CheckFailed(string message) : base(message)
            {
            }
        }
    }
}
