using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Where the group is between two matches. While it is open nobody has a body: they choose a camera, look at the wall and
    /// wait until the host drives to the forest. It lives as long as the connection.
    /// </summary>
    public sealed class Studio : NetworkBehaviour, IReportsFacts
    {
        /// <summary>Someone in the group, also while they have no body.</summary>
        public struct Member : INetworkSerializeByMemcpy, IEquatable<Member>
        {
            public ulong Client;
            public int Slot;
            public CameraKind Camera;

            public bool Equals(Member other) => Client == other.Client && Slot == other.Slot && Camera == other.Camera;
        }

        /// <summary>A photo of the wall as everyone sees it.</summary>
        public sealed class Frame
        {
            public int Points;
            public int Stars;
            /// <summary>The place in the group of whoever took it.</summary>
            public int Slot;
            public Texture2D Picture;
        }

        // How many times the group has met here. Before the others, so everyone knows it when they notice that it is open.
        readonly NetworkVariable<int> visits = new();
        readonly NetworkVariable<bool> open = new();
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
                Take(CameraModel.Chosen);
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
                members.Add(new Member { Client = client, Slot = session.SlotOf(client) });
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

        /// <summary>Everyone sees which camera this player brings. It is for the next match.</summary>
        public void Take(CameraKind camera) => TakeRpc(camera);

        [Rpc(SendTo.Server)]
        void TakeRpc(CameraKind camera, RpcParams rpc = default)
        {
            // Whoever has just arrived may ask before the host has noticed them.
            Add(rpc.Receive.SenderClientId);
            int index = IndexOf(rpc.Receive.SenderClientId);
            Member member = members[index];
            member.Camera = camera;
            members[index] = member;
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
            open.Value = home.Value = true;
            foreach (ulong client in NetworkManager.ConnectedClientsIds)
            {
                SendWall(client);
            }
        }

        /// <summary>Only for the host: the van leaves for the forest.</summary>
        public void Close() => open.Value = false;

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
                    HangRpc(photo.points, photo.stars, int.TryParse(photo.photographer, out int slot) ? slot : -1, image,
                        RpcTarget.Single(client, RpcTargetUse.Temp));
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void ClearWallRpc(RpcParams rpc) => ClearWall();

        [Rpc(SendTo.SpecifiedInParams)]
        void HangRpc(int points, int stars, int slot, byte[] image, RpcParams rpc)
        {
            var picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Wall photo", wrapMode = TextureWrapMode.Clamp };
            picture.LoadImage(image, true);
            wall.Add(new Frame { Points = points, Stars = stars, Slot = slot, Picture = picture });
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
