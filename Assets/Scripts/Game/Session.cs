using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using UnityEngine;

namespace DontMess
{
    public enum SessionStatus
    {
        Offline,
        Connecting,
        Playing,
    }

    public enum SessionEnd
    {
        None,
        Left,
        HostLeft,
        CouldNotConnect,
        Full,
        /// <summary>No match has that code.</summary>
        WrongCode,
        /// <summary>Unity's servers don't answer, so there is no way to use a code.</summary>
        NoInternet,
    }

    /// <summary>
    /// Hosts or joins a match, gives every player a place, and ends the match for everyone if the host leaves.
    /// </summary>
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport), typeof(MatchLoop))]
    public sealed class Session : MonoBehaviour
    {
        public const int MaxPlayers = 6;
        public const ushort DefaultPort = 7777;
        public const string LocalAddress = "127.0.0.1";

        const string FullReason = "full";

        [Tooltip("Players appear in rows behind this point, looking the way it looks.")]
        [SerializeField] Transform spawnArea;

        readonly Dictionary<ulong, int> slots = new();
        NetworkManager manager;
        UnityTransport transport;
        MatchLoop loop;
        OnlineMatch online;
        bool leaving;
        SessionEnd problem;

        public SessionStatus State { get; private set; }

        /// <summary>Why the last match ended.</summary>
        public SessionEnd End { get; private set; }

        /// <summary>What friends write to join the match of this computer, or nothing if they can't.</summary>
        public string HostAddress { get; private set; } = "";

        /// <summary>The code of a match over the internet, or nothing. Everyone in the match has it.</summary>
        public string Code => online != null ? online.Code : "";

        /// <summary>This computer is opening a match, not looking for one.</summary>
        public bool IsOpening { get; private set; }

        /// <summary>Raised on this computer when its match is over, whatever the reason. See <see cref="End"/>.</summary>
        public event Action Ended;

        void Awake()
        {
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            loop = GetComponent<MatchLoop>();
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientConnectedCallback += OnConnected;
            manager.OnClientDisconnectCallback += OnDisconnected;
            manager.OnClientStopped += OnStopped;
        }

        void OnDestroy()
        {
            if (manager != null)
            {
                manager.OnClientConnectedCallback -= OnConnected;
                manager.OnClientDisconnectCallback -= OnDisconnected;
                manager.OnClientStopped -= OnStopped;
            }
        }

        void Start()
        {
            LaunchOptions options = LaunchOptions.Current;
            var port = (ushort)options.GetInt("port", DefaultPort);
            if (options.Has("host"))
            {
                Host(port, options.Get("host", LocalAddress));
            }
            else if (options.Has("join"))
            {
                Join(options.Get("join", LocalAddress), port);
            }
        }

        /// <summary>
        /// Starts a match that anyone can join with a code. It takes a few seconds: the state goes to Playing, or back to
        /// Offline and Ended is raised.
        /// </summary>
        public bool HostOnline()
        {
            if (State != SessionStatus.Offline)
            {
                return false;
            }

            slots.Clear();
            loop.Prepare();
            IsOpening = true;
            Follow(new OnlineMatch(StartThroughRelay), one => one.Host());
            return true;
        }

        /// <summary>Joins the match with that code. The state changes as in <see cref="Join"/>.</summary>
        public bool JoinByCode(string code)
        {
            if (State != SessionStatus.Offline)
            {
                return false;
            }

            Follow(new OnlineMatch(StartThroughRelay), one => one.Join(code));
            return true;
        }

        async void Follow(OnlineMatch attempt, Func<OnlineMatch, Task<SessionEnd>> open)
        {
            leaving = false;
            problem = SessionEnd.None;
            End = SessionEnd.None;
            State = SessionStatus.Connecting;
            online = attempt;
            SessionEnd result = await open(attempt);
            // They may have cancelled, and even be in another match by now.
            if (online != attempt || result == SessionEnd.None)
            {
                return;
            }

            if (manager.IsListening)
            {
                // The network started and what came after it failed. OnStopped does the rest.
                problem = result;
                manager.Shutdown();
                return;
            }

            Finish(result);
        }

        bool StartThroughRelay(RelayServerData relay, bool asHost)
        {
            transport.SetRelayServerData(relay);
            if (!asHost)
            {
                return manager.StartClient();
            }

            bool started = manager.StartHost();
            State = started ? SessionStatus.Playing : State;
            return started;
        }

        /// <summary>
        /// Starts a match on this computer. Listening on the local address is enough for players on the same computer
        /// and keeps the Windows firewall from asking. Use "0.0.0.0" to accept others.
        /// </summary>
        public bool Host(ushort port = DefaultPort, string listenAddress = LocalAddress)
        {
            if (State != SessionStatus.Offline)
            {
                return false;
            }

            slots.Clear();
            loop.Prepare();
            leaving = false;
            End = SessionEnd.None;
            transport.SetConnectionData(true, LocalAddress, port, listenAddress);
            State = manager.StartHost() ? SessionStatus.Playing : SessionStatus.Offline;
            string own = State == SessionStatus.Playing && listenAddress != LocalAddress ? MatchAddress.OfThisComputer() : "";
            HostAddress = own.Length > 0 ? MatchAddress.Write(own, port) : "";
            return State == SessionStatus.Playing;
        }

        /// <summary>Tries to join a match. The state goes to Playing, or back to Offline and Ended is raised.</summary>
        public bool Join(string address, ushort port = DefaultPort)
        {
            if (State != SessionStatus.Offline)
            {
                return false;
            }

            leaving = false;
            End = SessionEnd.None;
            transport.SetConnectionData(true, address, port);
            State = manager.StartClient() ? SessionStatus.Connecting : SessionStatus.Offline;
            return State == SessionStatus.Connecting;
        }

        public void Leave()
        {
            leaving = true;
            if (manager.IsListening)
            {
                manager.Shutdown();
            }
            else if (State != SessionStatus.Offline)
            {
                // Still talking with Unity's servers.
                Finish(SessionEnd.Left);
            }
        }

        /// <summary>The player's place in the group, from 0 to 5. Only the host knows it.</summary>
        public int SlotOf(ulong clientId) => slots[clientId];

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            int slot = FirstFreeSlot();
            if (slot < 0)
            {
                response.Approved = false;
                response.Reason = FullReason;
                return;
            }

            slots[request.ClientNetworkId] = slot;
            response.Approved = true;
            // In the studio nobody has a body yet.
            response.CreatePlayerObject = loop.IsInForest;
            (response.Position, response.Rotation) = PlaceOf(request.ClientNetworkId);
        }

        /// <summary>Where that player appears in the forest. Only the host knows it.</summary>
        public (Vector3 place, Quaternion turn) PlaceOf(ulong clientId)
        {
            Vector3 place = PlaceInGroup(slots[clientId]);
            return spawnArea != null ? (spawnArea.TransformPoint(place), spawnArea.rotation) : (place, Quaternion.identity);
        }

        int FirstFreeSlot()
        {
            for (int slot = 0; slot < MaxPlayers; slot++)
            {
                if (!slots.ContainsValue(slot))
                {
                    return slot;
                }
            }

            return -1;
        }

        // Two rows of three.
        static Vector3 PlaceInGroup(int slot) => new((slot % 3 - 1) * 1.5f, 0f, slot / 3 * -1.5f);

        void OnConnected(ulong clientId)
        {
            if (!manager.IsServer && clientId == manager.LocalClientId)
            {
                State = SessionStatus.Playing;
                CalmClock();
            }
        }

        /// <summary>
        /// By default one late packet can set the match clock of this computer back a third of a second, and everyone else jumps to
        /// where they were. Now it goes a bit faster or slower until it is right, and only jumps if it is very wrong. Not much faster:
        /// at 5% a flying yogurt was already 30 cm away from where it should be.
        /// </summary>
        void CalmClock()
        {
            manager.NetworkTimeSystem.HardResetThresholdSec = 0.5;
            manager.NetworkTimeSystem.AdjustmentRatio = 0.02;
        }

        void OnDisconnected(ulong clientId)
        {
            slots.Remove(clientId);
        }

        void OnStopped(bool wasHost)
        {
            SessionEnd known = problem;
            problem = SessionEnd.None;
            Finish(known != SessionEnd.None ? known
                : leaving || wasHost ? SessionEnd.Left
                : State == SessionStatus.Playing ? SessionEnd.HostLeft
                : manager.DisconnectReason == FullReason ? SessionEnd.Full
                : SessionEnd.CouldNotConnect);
        }

        void Finish(SessionEnd end)
        {
            online?.Close();
            online = null;
            IsOpening = false;
            HostAddress = "";
            End = end;
            State = SessionStatus.Offline;
            Ended?.Invoke();
        }
    }
}
