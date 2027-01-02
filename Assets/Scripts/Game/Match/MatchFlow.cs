using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    public enum MatchStage : byte
    {
        /// <summary>The proof meter isn't full yet.</summary>
        Hunt,
        /// <summary>It is, and the van has to leave.</summary>
        Finale,
        Won,
        Lost,
    }

    public enum LossReason : byte
    {
        None,
        /// <summary>3 a.m. came before the meter was full.</summary>
        OutOfTime,
        /// <summary>Nobody can take a photo any more, and there is none left to deliver.</summary>
        NoCameras,
    }

    /// <summary>
    /// How a match ends. When the meter fills, somebody has to start the van and stay next to it until it leaves. The host
    /// decides, and everyone sees the same.
    /// </summary>
    public sealed class MatchFlow : NetworkBehaviour, IReportsFacts
    {
        /// <summary>Seconds that the van needs with somebody next to it.</summary>
        public const float EngineTime = 27f;

        /// <summary>How long the van needs to bring everyone, in seconds.</summary>
        public const float ArrivalTime = 4.5f;

        const float NoiseEvery = 1f;
        // The whole forest hears it.
        const float EngineNoise = 400f;
        // A photo may be on its way from a hand to the van, or to the ground.
        const float HopelessFor = 2f;
        // Around the van a little further than for the photos, so nobody stops it by one step.
        const float Slack = 1.5f;
        // A splash this close to the van is a hit.
        const float StallsWithin = 1.5f;

        struct Moment : INetworkSerializeByMemcpy
        {
            public MatchStage Stage;
            public LossReason Why;
            /// <summary>One bit for each place in the group.</summary>
            public byte Passengers;
        }

        struct Engine : INetworkSerializeByMemcpy
        {
            public bool IsRunning;
            /// <summary>Seconds that it had run at that moment.</summary>
            public float Ran;
            /// <summary>Server time.</summary>
            public double At;
            /// <summary>How often a yogurt has stopped it.</summary>
            public int Stalls;
        }

        readonly NetworkVariable<Moment> moment = new();
        readonly NetworkVariable<Engine> engine = new();
        // Server time, 0 if they were there from the beginning, or less while the forest still loads.
        readonly NetworkVariable<double> arrivesAt = new();
        ProofMeter meter;
        MatchClock clock;
        float hopeless;
        float nextNoise;
        float spawnedAt;
        int smoothFrames;
        bool wasStarted;

        /// <summary>The one of the match, or null.</summary>
        public static MatchFlow Current { get; private set; }

        /// <summary>For the playtests, which are about something else.</summary>
        public static bool SkipsArrival { get; set; }

        /// <summary>Seconds until the van has parked and everyone gets out, or 0. Whoever joins later is already there.</summary>
        public float UntilArrival =>
            arrivesAt.Value < 0.0 ? ArrivalTime : Mathf.Max(0f, (float)(arrivesAt.Value - NetworkManager.ServerTime.Time));

        /// <summary>
        /// Everyone is out of the van that brought them and the match hasn't ended. Otherwise nobody has anything in their hands and
        /// nothing can hit them.
        /// </summary>
        public static bool IsPlaying => Current == null || !Current.IsSpawned || (Current.UntilArrival <= 0f && !Current.IsOver);

        public MatchStage Stage => moment.Value.Stage;

        public LossReason Why => moment.Value.Why;

        /// <summary>The newspaper is next. Nobody can win or lose anything any more.</summary>
        public bool IsOver => Stage is MatchStage.Won or MatchStage.Lost;

        /// <summary>They were next to the van when it left.</summary>
        public bool IsPassenger(int slot) => slot >= 0 && (moment.Value.Passengers & 1 << slot) != 0;

        /// <summary>Somebody is next to the van, and it is starting.</summary>
        public bool IsEngineRunning => engine.Value.IsRunning;

        /// <summary>How close the van is to leaving, from 0 to 1.</summary>
        public float Leaving
        {
            get
            {
                Engine now = engine.Value;
                float since = now.IsRunning ? (float)(NetworkManager.ServerTime.Time - now.At) : 0f;
                return Mathf.Clamp01((now.Ran + since) / EngineTime);
            }
        }

        void Awake()
        {
            meter = GetComponent<ProofMeter>();
            clock = GetComponent<MatchClock>();
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            moment.OnValueChanged += OnMomentChanged;
            engine.OnValueChanged += OnEngineChanged;
            if (IsServer && !SkipsArrival)
            {
                spawnedAt = Time.time;
                arrivesAt.Value = -1.0;
            }
        }

        public override void OnNetworkDespawn()
        {
            moment.OnValueChanged -= OnMomentChanged;
            engine.OnValueChanged -= OnEngineChanged;
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["stage"] = Stage.ToString();
            facts["engine"] = IsEngineRunning ? "running" : "off";
        }

        /// <summary>
        /// What the match becomes. Once the meter is full, 3 a.m. doesn't matter: the GDD only gives Bigfoot the victory if it
        /// isn't.
        /// </summary>
        public static (MatchStage stage, LossReason why) Next(MatchStage now, bool meterIsFull, bool isLate, bool isHopeless, bool vanLeaves) => now switch
        {
            MatchStage.Hunt when meterIsFull => (MatchStage.Finale, LossReason.None),
            MatchStage.Hunt when isLate => (MatchStage.Lost, LossReason.OutOfTime),
            MatchStage.Hunt when isHopeless => (MatchStage.Lost, LossReason.NoCameras),
            MatchStage.Finale when vanLeaves => (MatchStage.Won, LossReason.None),
            _ => (now, LossReason.None),
        };

        void Update()
        {
            if (!IsSpawned || !IsServer || IsOver)
            {
                return;
            }

            if (arrivesAt.Value < 0.0)
            {
                WaitForForest();
            }

            hopeless = IsHopeless() ? hopeless + Time.deltaTime : 0f;
            RunEngine();
            (MatchStage stage, LossReason why) = Next(Stage, meter.IsFull, clock.IsOver, hopeless > HopelessFor, Leaving >= 1f);
            if (stage != Stage)
            {
                moment.Value = new Moment { Stage = stage, Why = why, Passengers = stage == MatchStage.Won ? PeopleAboard() : (byte)0 };
            }
        }

        // The first frames of a match are slow, and nobody would see the van arrive during them.
        void WaitForForest()
        {
            smoothFrames = Time.unscaledDeltaTime < 0.1f ? smoothFrames + 1 : 0;
            if (smoothFrames >= 5 || Time.time - spawnedAt > 5f)
            {
                arrivesAt.Value = NetworkManager.ServerTime.Time + ArrivalTime;
            }
        }

        /// <summary>The owner of the call pressed the button at the van.</summary>
        public void StartEngine() => StartEngineRpc();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void StartEngineRpc(RpcParams rpc = default)
        {
            Photographer who = Photographer.Of(rpc.Receive.SenderClientId);
            if (Stage == MatchStage.Finale && who != null && IsAboard(who))
            {
                wasStarted = true;
            }
        }

        /// <summary>A yogurt landed there. If that is on the van, somebody has to start it again. Only on the host.</summary>
        public void Splash(Vector3 place)
        {
            if (Stage == MatchStage.Finale && wasStarted && Van.Current != null && Van.Current.DistanceTo(place) <= StallsWithin)
            {
                wasStarted = false;
                // What it has already run stays, or they might never leave.
                engine.Value = new Engine { Ran = Leaving * EngineTime, At = NetworkManager.ServerTime.Time, Stalls = engine.Value.Stalls + 1 };
            }
        }

        // It stops when nobody is there, and goes on from the same point when somebody comes back.
        void RunEngine()
        {
            bool runs = Stage == MatchStage.Finale && wasStarted && PeopleAboard() != 0;
            Engine now = engine.Value;
            if (runs != now.IsRunning)
            {
                engine.Value = new Engine { IsRunning = runs, Ran = Leaving * EngineTime, At = NetworkManager.ServerTime.Time, Stalls = now.Stalls };
            }

            if (runs && Time.time >= nextNoise)
            {
                nextNoise = Time.time + NoiseEvery;
                Noises.Make(Van.Current.transform.position, EngineNoise);
            }
        }

        static byte PeopleAboard()
        {
            int people = 0;
            foreach (Photographer one in Photographer.All)
            {
                if (one.Slot >= 0 && IsAboard(one))
                {
                    people |= 1 << one.Slot;
                }
            }

            return (byte)people;
        }

        /// <summary>Next to the van and on their feet.</summary>
        public static bool IsAboard(Photographer who) =>
            !who.Stun.IsStunned && Van.Current != null && Van.Current.IsInReach(who.transform.position, Slack);

        static bool IsHopeless()
        {
            foreach (Photographer one in Photographer.All)
            {
                var damage = one.GetComponent<CameraDamage>();
                if (!damage.IsBroken || damage.CanBeRepaired || one.GetComponent<PhotoHand>().Count > 0)
                {
                    return false;
                }
            }

            foreach (DroppedPhoto one in DroppedPhoto.All)
            {
                if (!one.IsRuined)
                {
                    return false;
                }
            }

            return Photographer.All.Count > 0;
        }

        static void OnEngineChanged(Engine before, Engine now)
        {
            if (now.Stalls != before.Stalls)
            {
                SyncEvents.Raise("the van stalled, " + now.Stalls);
                if (Caption.Current != null)
                {
                    Caption.Current.Show(GameText.VanStalled, 4f);
                }
            }
        }

        // Every computer notices each change once.
        static void OnMomentChanged(Moment before, Moment now)
        {
            if (before.Stage != now.Stage)
            {
                SyncEvents.Raise("the match is now " + now.Stage + (now.Why != LossReason.None ? ", " + now.Why : ""));
            }

            if (now.Stage == MatchStage.Finale && Caption.Current != null)
            {
                Caption.Current.Show(GameText.Finale, 6f);
            }
        }
    }
}
