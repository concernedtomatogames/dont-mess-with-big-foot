using System.Collections;
using UnityEngine;

namespace DontMess
{
    /// <summary>Puts the dog next to Bigfoot when a match starts. The host's network then shows it to everyone.</summary>
    [RequireComponent(typeof(MatchLoop))]
    public sealed class DogSpawner : MonoBehaviour
    {
        [SerializeField] Dog prefab;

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
            StopAllCoroutines();
            StartCoroutine(SpawnNextToBigFoot());
        }

        IEnumerator SpawnNextToBigFoot()
        {
            // He may come in a moment, depending on who heard first that the match begins.
            yield return new WaitUntil(() => BigFoot.Current != null);
            Transform master = BigFoot.Current.transform;
            Dog dog = Instantiate(prefab, master.TransformPoint(new Vector3(1.7f, 0f, 0.6f)), master.rotation);
            dog.name = prefab.name;
            dog.NetworkObject.Spawn(true);
        }
    }
}
