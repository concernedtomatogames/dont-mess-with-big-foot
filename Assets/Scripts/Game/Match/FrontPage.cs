using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;

namespace DontMess
{
    /// <summary>What the newspaper needs that isn't in the proof meter: the worst fall and who is who, also if they left.</summary>
    public sealed class FrontPage : NetworkBehaviour, IReportsFacts
    {
        /// <summary>One line of the ranking.</summary>
        public readonly struct Place
        {
            public readonly int Slot;
            /// <summary>Of their best photo.</summary>
            public readonly int Points;

            public Place(int slot, int points)
            {
                Slot = slot;
                Points = points;
            }
        }

        struct Fall : INetworkSerializeByMemcpy
        {
            public ulong Picture;
            public int Points;
            public int Slot;
        }

        struct Person : INetworkSerializeByMemcpy, System.IEquatable<Person>
        {
            public ulong Client;
            public int Slot;

            public bool Equals(Person other) => Client == other.Client && Slot == other.Slot;
        }

        readonly NetworkVariable<Fall> worst = new();
        readonly HashSet<ulong> readers = new();
        readonly NetworkList<Person> people = new();

        /// <summary>The one of the match, or null.</summary>
        public static FrontPage Current { get; private set; }

        /// <summary>The number of the picture of the most embarrassing fall, or zero if nobody fell.</summary>
        public ulong WorstFall => worst.Value.Picture;

        /// <summary>The place in the group of whoever fell like that.</summary>
        public int WorstFallOf => worst.Value.Slot;

        /// <summary>Everyone has finished with the newspaper. Only the host knows it.</summary>
        public bool WasReadByEveryone
        {
            get
            {
                foreach (ulong client in NetworkManager.ConnectedClientsIds)
                {
                    if (!readers.Contains(client))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>The player at this computer has finished with the newspaper.</summary>
        public void Read() => ReadRpc();

        [Rpc(SendTo.Server)]
        void ReadRpc(RpcParams rpc = default) => readers.Add(rpc.Receive.SenderClientId);

        public override void OnNetworkSpawn() => Current = this;

        public override void OnNetworkDespawn()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts) => facts["fall"] = WorstFall.ToString();

        void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            foreach (Photographer one in Photographer.All)
            {
                var person = new Person { Client = one.OwnerClientId, Slot = one.Slot };
                if (one.Slot >= 0 && !people.Contains(person))
                {
                    people.Add(person);
                }
            }
        }

        /// <summary>Only for the host. The last one of two equal falls wins, because everyone remembers it better.</summary>
        public void Consider(ulong picture, int points, int slot)
        {
            if (WorstFall == 0 || points >= worst.Value.Points)
            {
                worst.Value = new Fall { Picture = picture, Points = points, Slot = slot };
            }
        }

        /// <summary>The place in the group of whoever took that photo, or -1.</summary>
        public int SlotOf(ulong author)
        {
            for (int i = 0; i < people.Count; i++)
            {
                if (people[i].Client == author)
                {
                    return people[i].Slot;
                }
            }

            return -1;
        }

        /// <summary>Everyone's best photo in the van, from best to worst.</summary>
        public List<Place> Ranking(ProofMeter meter)
        {
            var photos = new List<PhotoInfo>();
            for (int i = 0; i < meter.Count; i++)
            {
                photos.Add(meter[i]);
            }

            return Rank(photos, SlotOf);
        }

        public static List<Place> Rank(IEnumerable<PhotoInfo> photos, System.Func<ulong, int> slotOf) =>
            photos.GroupBy(one => one.Author).Select(own => new Place(slotOf(own.Key), own.Max(one => one.Points)))
                .OrderByDescending(one => one.Points).ToList();
    }
}
