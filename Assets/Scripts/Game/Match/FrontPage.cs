using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;

namespace DontMess
{
    /// <summary>What the newspaper needs that isn't in the proof meter: the worst fall and who is who, also if they left.</summary>
    public sealed class FrontPage : NetworkBehaviour, IReportsFacts
    {
        /// <summary>One line of the ranking.</summary>
        public readonly struct Place
        {
            public readonly string Name;
            /// <summary>Of their best photo.</summary>
            public readonly int Points;

            public Place(string name, int points)
            {
                Name = name;
                Points = points;
            }
        }

        struct Fall : INetworkSerializeByMemcpy
        {
            public ulong Picture;
            public int Points;
            public int Slot;
            public FixedString64Bytes Name;
        }

        struct Person : INetworkSerializeByMemcpy, System.IEquatable<Person>
        {
            public ulong Client;
            public int Slot;
            public FixedString64Bytes Name;

            public bool Equals(Person other) => Client == other.Client && Slot == other.Slot && Name == other.Name;
        }

        readonly NetworkVariable<Fall> worst = new();
        readonly HashSet<ulong> readers = new();
        readonly NetworkList<Person> people = new();

        /// <summary>The one of the match, or null.</summary>
        public static FrontPage Current { get; private set; }

        /// <summary>The number of the picture of the most embarrassing fall, or zero if nobody fell.</summary>
        public ulong WorstFall => worst.Value.Picture;

        /// <summary>The name of whoever fell like that.</summary>
        public string WorstFallOf => GameText.NameOf(worst.Value.Name, worst.Value.Slot);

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

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["fall"] = WorstFall.ToString();
            foreach (Person one in people)
            {
                facts["name of " + one.Slot] = one.Name.ToString();
            }
        }

        void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            foreach (Photographer one in Photographer.All)
            {
                if (one.Slot < 0)
                {
                    continue;
                }

                var person = new Person { Client = one.OwnerClientId, Slot = one.Slot, Name = Studio.NameFor(one.OwnerClientId) };
                int known = IndexOf(one.OwnerClientId);
                if (known < 0)
                {
                    people.Add(person);
                }
                else if (!people[known].Equals(person))
                {
                    // Their name came a little later than they did.
                    people[known] = person;
                }
            }
        }

        /// <summary>Only for the host. The last one of two equal falls wins, because everyone remembers it better.</summary>
        public void Consider(ulong picture, int points, Photographer who)
        {
            if (WorstFall == 0 || points >= worst.Value.Points)
            {
                worst.Value = new Fall { Picture = picture, Points = points, Slot = who.Slot, Name = Studio.NameFor(who.OwnerClientId) };
            }
        }

        /// <summary>Of whoever took that photo, also if they left.</summary>
        public string NameOf(ulong author)
        {
            int index = IndexOf(author);
            return index >= 0 ? GameText.NameOf(people[index].Name, people[index].Slot) : GameText.Photographer(-1);
        }

        int IndexOf(ulong client)
        {
            for (int i = 0; i < people.Count; i++)
            {
                if (people[i].Client == client)
                {
                    return i;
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

            return Rank(photos, NameOf);
        }

        public static List<Place> Rank(IEnumerable<PhotoInfo> photos, System.Func<ulong, string> nameOf) =>
            photos.GroupBy(one => one.Author).Select(own => new Place(nameOf(own.Key), own.Max(one => one.Points)))
                .OrderByDescending(one => one.Points).ToList();
    }
}
