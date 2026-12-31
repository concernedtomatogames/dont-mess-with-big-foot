using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Takes the group from the studio to the forest and back without anyone disconnecting. Each match starts with new objects,
    /// so nothing of the last one stays. Only the host does something here.
    /// </summary>
    [RequireComponent(typeof(NetworkManager), typeof(Session))]
    public sealed class MatchLoop : MonoBehaviour
    {
        [SerializeField] Studio studioPrefab;

        NetworkManager manager;
        Session session;

        /// <summary>
        /// The next connection meets in the studio. The menu asks for it. The playtests go straight to the forest, unless they
        /// are about the studio.
        /// </summary>
        public bool StartsInStudio { get; set; }

        /// <summary>A match begins: whoever puts something in the forest does it now. Only on the host.</summary>
        public event Action MatchBegins;

        /// <summary>Whoever connects now gets a body at once.</summary>
        public bool IsInForest { get; private set; }

        void Awake()
        {
            manager = GetComponent<NetworkManager>();
            session = GetComponent<Session>();
            manager.OnServerStarted += OnStarted;
        }

        void OnDestroy()
        {
            if (manager != null)
            {
                manager.OnServerStarted -= OnStarted;
            }
        }

        /// <summary>The session calls it before it opens a connection, because the first player is approved before it is open.</summary>
        public void Prepare() => IsInForest = !StartsInStudio;

        void OnStarted()
        {
            Studio studio = Instantiate(studioPrefab);
            studio.name = studioPrefab.name;
            // Nobody carries it: it stays when the match ends.
            studio.NetworkObject.Spawn(false);
            if (IsInForest)
            {
                MatchBegins?.Invoke();
            }
            else
            {
                studio.Open();
            }
        }

        /// <summary>From the studio to the forest.</summary>
        public void GoToForest()
        {
            if (!manager.IsServer || IsInForest)
            {
                return;
            }

            IsInForest = true;
            MatchBegins?.Invoke();
            foreach (ulong client in manager.ConnectedClientsIds.ToArray())
            {
                (Vector3 place, Quaternion turn) = session.PlaceOf(client);
                GameObject body = Instantiate(manager.NetworkConfig.PlayerPrefab, place, turn);
                body.GetComponent<NetworkObject>().SpawnAsPlayerObject(client, true);
            }

            Studio.Current.Close();
        }

        /// <summary>From the forest, or from what is left of it, to the studio.</summary>
        public void GoToStudio()
        {
            if (!manager.IsServer || !IsInForest)
            {
                return;
            }

            IsInForest = false;
            foreach (NetworkObject one in new List<NetworkObject>(manager.SpawnManager.SpawnedObjectsList))
            {
                if (one != null && one.IsSpawned && one.gameObject != Studio.Current.gameObject)
                {
                    one.Despawn(true);
                }
            }

            Studio.Current.Open();
        }
    }
}
