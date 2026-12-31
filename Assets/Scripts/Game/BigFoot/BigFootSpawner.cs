using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>Puts Bigfoot in front of his cabin when a match starts. The host's network then shows him to everyone.</summary>
    [RequireComponent(typeof(MatchLoop))]
    public sealed class BigFootSpawner : MonoBehaviour
    {
        [SerializeField] BigFoot prefab;
        [SerializeField] Transform home;
        [Tooltip("Where he likes to go when nothing worries him.")]
        [SerializeField] Transform[] places;

        MatchLoop loop;

        void Awake()
        {
            loop = GetComponent<MatchLoop>();
            loop.MatchBegins += Spawn;
        }

        void OnDestroy()
        {
            if (loop != null)
            {
                loop.MatchBegins -= Spawn;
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
