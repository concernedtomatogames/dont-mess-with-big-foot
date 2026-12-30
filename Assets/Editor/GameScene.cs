using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DontMess.Editor
{
    /// <summary>
    /// Builds everything in the game scene that comes from code. Running it again replaces only its own objects.
    /// </summary>
    public static class GameScene
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/Big Foot/Rebuild Game Scene")]
        public static void Rebuild()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform world = Fresh("World").transform;

            ForestBuilder.Build(world);

            ForestLayout layout = ForestLayout.Load();
            var ground = world.Find("Ground").GetComponent<Collider>();
            Transform spawn = new GameObject("Spawn").transform;
            spawn.SetParent(world, false);
            spawn.localPosition = ForestBuilder.OnGround(ground, layout.spawn);

            // In front of his cabin. After the navigation mesh, which would have a hole where he stands.
            var bigFoot = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath));
            bigFoot.transform.SetParent(world, false);
            bigFoot.transform.localPosition = ForestBuilder.OnGround(ground, layout.cabin + new Vector2(0f, -6f));
            bigFoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            BuildSession(spawn);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void BuildSession(Transform spawn)
        {
            GameObject holder = Fresh("Session");
            var transport = holder.AddComponent<UnityTransport>();
            // A host that crashes should end the match in seconds, not in half a minute.
            transport.DisconnectTimeoutMS = 10000;
            transport.ConnectTimeoutMS = 500;
            transport.MaxConnectAttempts = 10;

            var manager = holder.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PhotographerPrefab.Path),
                ConnectionApproval = true,
                TickRate = 30,
            };

            var session = holder.AddComponent<Session>();
            Fields.Set(session, "spawnArea", spawn);
        }

        static GameObject Fresh(string name)
        {
            GameObject old = GameObject.Find("/" + name);
            if (old != null)
            {
                Object.DestroyImmediate(old);
            }

            return new GameObject(name);
        }
    }
}
