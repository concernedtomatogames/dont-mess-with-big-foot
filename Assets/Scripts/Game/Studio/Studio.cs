using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Where the group is between two matches. While it is open nobody has a body: they look at the wall until the host says that
    /// it is time to pack. They choose there who they are and what they wear. Then each one chooses a camera and three distractions, and the van leaves when everyone is ready. It
    /// lives as long as the connection.
    /// </summary>
    public sealed class Studio : NetworkBehaviour, IReportsFacts
    {
        /// <summary>Someone in the group, also while they have no body.</summary>
        public struct Member : INetworkSerializeByMemcpy, IEquatable<Member>
        {
            public ulong Client;
            public int Slot;
            /// <summary>What they want to be called, or nothing.</summary>
            public FixedString64Bytes Name;
            public Look Look;
            public CameraKind Camera;
            /// <summary>The distractions. Not full until they have packed once.</summary>
            public DistractionSet Bag;
            /// <summary>They have packed, and wait for the others.</summary>
            public bool IsReady;

            public bool Equals(Member other) => Client == other.Client && Slot == other.Slot && Name == other.Name
                && Look.Equals(other.Look) && Camera == other.Camera && Bag.Equals(other.Bag) && IsReady == other.IsReady;
        }

        /// <summary>A photo of the wall as everyone sees it.</summary>
        public sealed class Frame
        {
            public int Points;
            public int Stars;
            /// <summary>Of whoever took it.</summary>
            public string Photographer;
            public Texture2D Picture;
        }

        // How many times the group has met here. Before the others, so everyone knows it when they notice that it is open.
        readonly NetworkVariable<int> visits = new();
        readonly NetworkVariable<bool> open = new();
        readonly NetworkVariable<bool> packing = new();
        readonly NetworkVariable<bool> home = new();
        readonly NetworkVariable<int> level = new(1);
        readonly NetworkVariable<int> levels = new(1);
        readonly NetworkList<Member> members = new();
        readonly List<Frame> wall = new();
        Session session;

        /// <summary>The one of this connection, or null.</summary>
        public static Studio Current { get; private set; }

        /// <summary>The group is here and not in the forest.</summary>
        public bool IsOpen => IsSpawned && open.Value;

        /// <summary>The group packs, and the van leaves when everyone is ready.</summary>
        public bool IsPacking => IsOpen && packing.Value;

        /// <summary>Nobody has to wait for anyone else.</summary>
        public bool IsEveryoneReady
        {
            get
            {
                foreach (Member one in members)
                {
                    if (!one.IsReady)
                    {
                        return false;
                    }
                }

                return members.Count > 0;
            }
        }

        /// <summary>The group comes back here after each match. Otherwise the match is all there is.</summary>
        public bool IsHome => IsSpawned && home.Value;

        /// <summary>The one that the host has chosen for the next match, from 1.</summary>
        public int Level => level.Value;

        /// <summary>How many the group of the host has unlocked.</summary>
        public int Levels => levels.Value;

        public int Count => members.Count;

        public Member this[int index] => members[index];

        /// <summary>From the most points to the fewest. The host sends them, one by one.</summary>
        public IReadOnlyList<Frame> Wall => wall;

        public override void OnNetworkSpawn()
        {
            Current = this;
            session = NetworkManager.GetComponent<Session>();
            visits.OnValueChanged += OnVisit;
            open.OnValueChanged += OnOpenChanged;
            SyncEvents.Match = visits.Value;
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += OnConnected;
                NetworkManager.OnClientDisconnectCallback += OnDisconnected;
                Add(NetworkManager.LocalClientId);
            }

            if (IsClient)
            {
                Bring();
            }
        }

        public override void OnNetworkDespawn()
        {
            visits.OnValueChanged -= OnVisit;
            open.OnValueChanged -= OnOpenChanged;
            SyncEvents.Match = 0;
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback -= OnConnected;
                NetworkManager.OnClientDisconnectCallback -= OnDisconnected;
            }

            ClearWall();
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["studio"] = IsOpen ? "open" : "closed";
            facts["members"] = Count.ToString();
            facts["wall"] = wall.Count.ToString();
            facts["next level"] = Level + " of " + Levels;
            facts["packing"] = IsPacking.ToString();
            foreach (Member one in members)
            {
                facts["person " + one.Slot] = one.Name + ": " + one.Look;
                facts["bag of " + one.Slot] = one.Camera + ", " + one.Bag.First + " " + one.Bag.Second + " " + one.Bag.Third
                    + (one.IsReady ? ", ready" : "");
            }
        }

        // Here and not when someone gets ready, because the last one without a bag may also leave the group.
        void Update()
        {
            if (IsServer && IsPacking && IsEveryoneReady)
            {
                Leave();
            }
        }

        void OnVisit(int before, int now) => SyncEvents.Match = now;

        void OnOpenChanged(bool before, bool now) => SyncEvents.Raise(now ? "the group is in the studio" : "the group is in the forest");

        void OnConnected(ulong client)
        {
            if (client != NetworkManager.LocalClientId)
            {
                Add(client);
                SendWall(client);
            }
        }

        void OnDisconnected(ulong client)
        {
            int index = IndexOf(client);
            if (index >= 0)
            {
                members.RemoveAt(index);
            }
        }

        void Add(ulong client)
        {
            if (IndexOf(client) < 0)
            {
                members.Add(new Member { Client = client, Slot = session.SlotOf(client), Look = new Look { Color = Look.ColorOfPlace } });
            }
        }

        int IndexOf(ulong client)
        {
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].Client == client)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The one of this computer. False if the host hasn't noticed them yet.</summary>
        public bool TryGetMe(out Member me)
        {
            int index = IndexOf(NetworkManager.LocalClientId);
            me = index >= 0 ? members[index] : default;
            return index >= 0;
        }

        /// <summary>What someone has packed. Nothing in it if they haven't said it yet.</summary>
        public DistractionSet BagOf(ulong client)
        {
            int index = IndexOf(client);
            return index >= 0 ? members[index].Bag : default;
        }

        /// <summary>What someone wants to be called. Nothing if they haven't said it, or if there is no studio.</summary>
        public static FixedString64Bytes NameFor(ulong client)
        {
            int index = Current != null ? Current.IndexOf(client) : -1;
            return index >= 0 ? Current.members[index].Name : default;
        }

        /// <summary>Who someone is and what they wear. The usual character if they haven't said it, or if there is no studio.</summary>
        public static Look LookFor(ulong client)
        {
            int index = Current != null ? Current.IndexOf(client) : -1;
            return index >= 0 ? Current.members[index].Look : new Look { Color = Look.ColorOfPlace };
        }

        /// <summary>The camera that someone has packed.</summary>
        public CameraKind CameraOf(ulong client)
        {
            int index = IndexOf(client);
            return index >= 0 ? members[index].Camera : CameraKind.Standard;
        }

        /// <summary>Everyone sees what this player has chosen for the next match. Call it after each change.</summary>
        public void Bring() => BringRpc(PlayerName.ForNetwork(PlayerName.Chosen), Looks.Chosen, CameraModel.Chosen, Progress.Player.Bag);

        [Rpc(SendTo.Server)]
        void BringRpc(FixedString64Bytes name, Look look, CameraKind camera, DistractionSet bag, RpcParams rpc = default)
        {
            // Whoever has just arrived may ask before the host has noticed them.
            Add(rpc.Receive.SenderClientId);
            int index = IndexOf(rpc.Receive.SenderClientId);
            Member member = members[index];
            member.Name = PlayerName.ForNetwork(name.ToString());
            member.Look = look.IsValid ? look : new Look { Color = Look.ColorOfPlace };
            member.Camera = camera;
            member.Bag = bag;
            members[index] = member;
        }

        /// <summary>This player has packed, or wants to change something else. The van leaves when everyone is ready.</summary>
        public void SetReady(bool ready) => SetReadyRpc(ready);

        [Rpc(SendTo.Server)]
        void SetReadyRpc(bool ready, RpcParams rpc = default)
        {
            int index = IndexOf(rpc.Receive.SenderClientId);
            if (index >= 0 && IsPacking)
            {
                SetReady(index, ready);
            }
        }

        void SetReady(int index, bool ready)
        {
            Member member = members[index];
            member.IsReady = ready;
            members[index] = member;
        }

        /// <summary>Only for the host: everyone goes to pack, or back to the wall.</summary>
        public void Pack(bool wanted)
        {
            if (!IsServer || !IsOpen)
            {
                return;
            }

            for (int i = 0; i < members.Count; i++)
            {
                SetReady(i, false);
            }

            packing.Value = wanted;
        }

        /// <summary>
        /// Only for the host: to the forest, also without waiting for whoever isn't ready. They take what they have chosen.
        /// </summary>
        public void Leave()
        {
            if (IsServer && IsPacking)
            {
                NetworkManager.GetComponent<MatchLoop>().GoToForest();
            }
        }

        /// <summary>Only for the host. The match reads it from <see cref="LevelChoice"/> when it starts.</summary>
        public void Choose(int number)
        {
            LevelChoice.Number = number;
            level.Value = LevelChoice.Number;
        }

        /// <summary>Only for the host: the match is over, or the group has just met.</summary>
        public void Open()
        {
            // Winning may have opened a new one, and then that is the one to play.
            bool isNew = Progress.Group.Levels > levels.Value;
            levels.Value = Progress.Group.Levels;
            Choose(isNew ? levels.Value : LevelChoice.Number);
            visits.Value++;
            packing.Value = false;
            open.Value = home.Value = true;
            foreach (ulong client in NetworkManager.ConnectedClientsIds)
            {
                SendWall(client);
            }
        }

        /// <summary>Only for the host: the van leaves for the forest.</summary>
        public void Close() => open.Value = packing.Value = false;

        // The host only has the images on its own disk.
        void SendWall(ulong client)
        {
            GroupProgress group = Progress.Group;
            ClearWallRpc(RpcTarget.Single(client, RpcTargetUse.Temp));
            foreach (WallPhoto photo in group.Wall)
            {
                byte[] image = group.PictureOf(photo);
                if (image != null)
                {
                    HangRpc(photo.points, photo.stars, PlayerName.ForNetwork(photo.photographer), image, RpcTarget.Single(client, RpcTargetUse.Temp));
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void ClearWallRpc(RpcParams rpc) => ClearWall();

        [Rpc(SendTo.SpecifiedInParams)]
        void HangRpc(int points, int stars, FixedString64Bytes photographer, byte[] image, RpcParams rpc)
        {
            var picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Wall photo", wrapMode = TextureWrapMode.Clamp };
            picture.LoadImage(image, true);
            string name = photographer.ToString();
            wall.Add(new Frame
            {
                Points = points,
                Stars = stars,
                // The first saves only had their place in the group.
                Photographer = int.TryParse(name, out int slot) && slot < Session.MaxPlayers ? GameText.Photographer(slot) : name,
                Picture = picture,
            });
        }

        void ClearWall()
        {
            foreach (Frame one in wall)
            {
                Destroy(one.Picture);
            }

            wall.Clear();
        }
    }
}
