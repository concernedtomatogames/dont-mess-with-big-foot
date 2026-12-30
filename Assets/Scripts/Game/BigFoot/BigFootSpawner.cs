using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>Puts Bigfoot in front of his cabin when a match starts. The host's network then shows him to everyone.</summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class BigFootSpawner : MonoBehaviour
    {
        [SerializeField] BigFoot prefab;
        [SerializeField] Transform home;
        [Tooltip("Where he likes to go when nothing worries him.")]
        [SerializeField] Transform[] places;

        NetworkManager manager;

        void Awake()
        {
            manager = GetComponent<NetworkManager>();
            manager.OnServerStarted += Spawn;
        }

        void OnDestroy()
        {
            if (manager != null)
            {
                manager.OnServerStarted -= Spawn;
            }
        }

        void Spawn()
        {
            BigFoot bigFoot = Instantiate(prefab, home.position, home.rotation);
            bigFoot.name = prefab.name;
            bigFoot.Knows(places.Select(one => one.position));
            bigFoot.NetworkObject.Spawn(true);
        }
    }
}
