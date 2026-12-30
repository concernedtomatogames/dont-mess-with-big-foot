using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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

            Transform exit = new GameObject("ForestExit", typeof(ForestExit)).transform;
            exit.SetParent(world, false);
            exit.localPosition = new Vector3(0f, 0f, layout.turnBack);

            BuildCaption();
            CameraInterface.BuildViewfinder(Fresh("Viewfinder"));
            CameraInterface.BuildScore(Fresh("ScoreFeedback"));
            CameraInterface.BuildPrompt(Fresh("Prompt"));
            BuildSession(spawn);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>A strip of paper at the bottom of the screen. Its colors are the ones of the interface in palette.md.</summary>
        static void BuildCaption()
        {
            GameObject holder = Fresh("Caption");
            holder.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var paper = new GameObject("Paper").AddComponent<Image>();
            paper.transform.SetParent(holder.transform, false);
            paper.color = ForestPalette.Parse("FFF3DC");
            paper.raycastTarget = false;
            paper.rectTransform.anchorMin = paper.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            paper.rectTransform.anchoredPosition = new Vector2(0f, 150f);
            var layout = paper.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(36, 36, 18, 18);
            // Without these, the text keeps its first size and only the first words fit.
            layout.childControlWidth = layout.childControlHeight = true;
            var fitter = paper.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var label = new GameObject("Label").AddComponent<Text>();
            label.transform.SetParent(paper.transform, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 38;
            label.color = ForestPalette.Parse("3B2A20");
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            Fields.Set(holder.AddComponent<Caption>(), "label", label);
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
            // Unity keeps this list up to date with every prefab that has a NetworkObject.
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(
                AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset"));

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
