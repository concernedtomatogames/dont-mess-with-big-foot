using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>Gives every match an empty meter and a clock with the hour of the level, which are the same object. The host's network then shows it to everyone.</summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class ProofMeterSpawner : MonoBehaviour
    {
        [SerializeField] ProofMeter prefab;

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
            ProofMeter meter = Instantiate(prefab);
            meter.name = prefab.name;
            meter.NetworkObject.Spawn(true);
        }
    }
}
