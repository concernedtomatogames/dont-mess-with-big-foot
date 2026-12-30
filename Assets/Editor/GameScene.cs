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

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(world, false);
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            ground.GetComponent<Renderer>().sharedMaterial = GrayBoxMaterials.Get("Grass", new Color(0.30f, 0.52f, 0.16f));

            Transform spawn = new GameObject("Spawn").transform;
            spawn.SetParent(world, false);
            spawn.localPosition = new Vector3(0f, 0f, -8f);

            var bigFoot = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath));
            bigFoot.transform.SetParent(world, false);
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
