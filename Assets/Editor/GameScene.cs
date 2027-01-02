using System.Collections.Generic;
using System.Linq;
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
            BuildWater(world, layout);
            var ground = world.Find("Ground").GetComponent<Collider>();
            Transform spawn = new GameObject("Spawn").transform;
            spawn.SetParent(world, false);
            spawn.localPosition = ForestBuilder.OnGround(ground, layout.spawn);

            // In front of the porch of his cabin, with his back to it.
            Transform home = new GameObject("BigFootHome").transform;
            home.SetParent(world, false);
            home.localPosition = ForestBuilder.OnGround(ground, layout.cabin + new Vector2(0f, -7.8f));
            home.localRotation = Quaternion.Euler(0f, 180f, 0f);

            RoutinePlaces.Build(world);

            Transform exit = new GameObject("ForestExit", typeof(ForestExit)).transform;
            exit.SetParent(world, false);
            exit.localPosition = new Vector3(0f, 0f, layout.turnBack);

            BuildCaption();
            BuildFirstNotes();
            CameraInterface.BuildViewfinder(Fresh("Viewfinder"));
            CameraInterface.BuildScore(Fresh("ScoreFeedback"));
            CameraInterface.BuildPrompt(Fresh("Prompt"));
            YogurtAssets.BuildSplash(Fresh("YogurtSplash"));
            YogurtAssets.BuildLens(Fresh("YogurtLens"));
            WeatherAssets.BuildRain(Fresh("Rain"));
            BuildSession(spawn);
            BuildSpawner(world, ground, layout);
            BuildDistractions();
            BuildProofMeter();
            BuildMenu();
            BugReportInterface.Build(Fresh("BugReporter"));
            SoundAssets.Build(Fresh("Sound"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Everything but the forest and what stands in it, for the same reason as <see cref="RebuildProofMeter"/>.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Interface In Scene")]
        public static void RebuildInterface()
        {
            ProofAssets.Rebuild();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ForestLight.Apply(ForestPalette.Load());
            Transform world = GameObject.Find("/World").transform;
            BuildWater(world, ForestLayout.Load());
            ForestBuilder.FitBushes(world);
            ForestBuilder.RenewGardenAndVan(world);
            CameraInterface.BuildViewfinder(Fresh("Viewfinder"));
            CameraInterface.BuildScore(Fresh("ScoreFeedback"));
            CameraInterface.BuildPrompt(Fresh("Prompt"));
            BuildCaption();
            BuildFirstNotes();
            WeatherAssets.BuildRain(Fresh("Rain"));
            BuildDistractions();
            BuildProofMeter();
            BuildMenu();
            SoundAssets.Build(Fresh("Sound"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Only the menu, for the same reason as <see cref="RebuildProofMeter"/>.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Menu In Scene")]
        public static void RebuildMenu()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildMenu();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Only what is seen with the camera at the eye.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Viewfinder In Scene")]
        public static void RebuildViewfinder()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CameraInterface.BuildViewfinder(Fresh("Viewfinder"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Only what the water of the lake and the river does to people, and the walls at the limits of the forest.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Water In Scene")]
        public static void RebuildWater()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform world = GameObject.Find("/World").transform;
            BuildWater(world, ForestLayout.Load());
            ForestBuilder.RenewEdges(world);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void BuildWater(Transform world, ForestLayout layout)
        {
            var lake = GetOrAdd<Lake>(world.Find("Lake").gameObject);
            lake.Fill(layout.lakeHalf);
            var river = GetOrAdd<River>(world.Find("River").gameObject);
            river.Fill(layout.river, layout.riverHalf);
            ForestPalette palette = ForestPalette.Load();
            foreach (Water water in new Water[] { lake, river })
            {
                Fields.Set(water, "ground", world.Find("Ground").GetComponent<Collider>());
                Fields.Set(water, "drops", Yogurt.TintFor(ForestPalette.Parse(palette.waterShallow), ForestPalette.Parse(palette.yogurt)));
            }
        }

        /// <summary>Only the sky, the fog and the light.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Day In Scene")]
        public static void RebuildDay()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ForestLight.Apply(ForestPalette.Load());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Everything that the levels need: the light, the rain, and the proof meter, which brings the level.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Weather In Scene")]
        public static void RebuildWeather()
        {
            ProofAssets.Rebuild();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ForestLight.Apply(ForestPalette.Load());
            WeatherAssets.BuildRain(Fresh("Rain"));
            BuildProofMeter();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Big Foot/Rebuild Bug Reporter In Scene")]
        public static void RebuildBugReporter()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BugReportInterface.Build(Fresh("BugReporter"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Only the music, the forest and the footsteps.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Sound In Scene")]
        public static void RebuildSound()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SoundAssets.Build(Fresh("Sound"));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Only the dog's spawner and the slots of the distractions.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Distractions In Scene")]
        public static void RebuildDistractions()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildDistractions();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void BuildDistractions()
        {
            Fields.Set(GetOrAdd<DogSpawner>(GameObject.Find("/Session")), "prefab",
                CameraAssets.Load<GameObject>(DistractionAssets.DogPath).GetComponent<Dog>());
            DistractionAssets.BuildBar(Fresh("DistractionBar"));
        }

        static void BuildMenu()
        {
            GameObject holder = Fresh("Menu");
            // On the path, with the cabin on the right and the buttons over the trees on the left.
            var ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
            // Not inside of the menu, because a canvas moves and scales what it holds.
            Transform view = Fresh("MenuView").transform;
            view.SetPositionAndRotation(
                ForestBuilder.OnGround(ground, ForestLayout.Load().cabin + new Vector2(5f, -21f)) + 1.7f * Vector3.up,
                Quaternion.Euler(-4f, -27f, 0f));
            var session = GameObject.Find("/Session").GetComponent<Session>();
            Fields.Set(GetOrAdd<MatchLoop>(session.gameObject), "studioPrefab", StudioInterface.RebuildPrefab());
            MenuInterface.Build(holder, session, view, StudioRoomBuilder.Build(Fresh("StudioRoom")));
        }

        /// <summary>
        /// Only the van, the proof meter and its interface. A whole new forest changes hundreds of thousands of lines of the
        /// scene, even if it looks the same.
        /// </summary>
        [MenuItem("Tools/Big Foot/Rebuild Proof Meter In Scene")]
        public static void RebuildProofMeter()
        {
            ProofAssets.Rebuild();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildProofMeter();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void BuildProofMeter()
        {
            ProofAssets.BuildVan(GameObject.Find("/World/Van"));
            Fields.Set(GetOrAdd<ProofMeterSpawner>(GameObject.Find("/Session")), "prefab",
                CameraAssets.Load<GameObject>(ProofAssets.MeterPath).GetComponent<ProofMeter>());
            ProofAssets.BuildBar(Fresh("ProofBar"));
            Object.DestroyImmediate(GameObject.Find("/WinScreen"));
            ProofAssets.BuildNewspaper(Fresh("Newspaper"));
        }

        static T GetOrAdd<T>(GameObject holder) where T : Component =>
            holder.TryGetComponent(out T there) ? there : holder.AddComponent<T>();

        /// <summary>A strip of paper with handwriting, over the place of the prompt.</summary>
        static void BuildCaption()
        {
            GameObject holder = Fresh("Caption");
            CameraInterface.AddCanvas(holder, 11);
            Image paper = CameraInterface.Paper(holder.transform, "Paper", Vector2.zero, Vector2.zero);
            paper.rectTransform.anchorMin = paper.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            paper.rectTransform.anchoredPosition = new Vector2(0f, 226f);
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 0.5f);
            var layout = paper.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(62, 62, 20, 30);
            // Without these, the text keeps its first size and only the first words fit.
            layout.childControlWidth = layout.childControlHeight = true;
            var fitter = paper.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Text label = CameraInterface.Write(paper.transform, "Label", CameraInterface.Hand, 44, CameraInterface.Brown, TextAnchor.MiddleCenter);
            Fields.Set(holder.AddComponent<Caption>(), "label", label);
        }

        [MenuItem("Tools/Big Foot/Rebuild First Notes In Scene")]
        public static void RebuildFirstNotes()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildFirstNotes();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>A note on the left, away from the clock, the prompt and the slots.</summary>
        static void BuildFirstNotes()
        {
            GameObject holder = Fresh("FirstNotes");
            CameraInterface.AddCanvas(holder, 4);
            var all = holder.AddComponent<CanvasGroup>();
            all.blocksRaycasts = all.interactable = false;
            Image page = CameraInterface.ScrapbookPage(holder.transform, Vector2.zero, new Vector2(430f, 270f));
            page.rectTransform.anchorMin = page.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            page.rectTransform.anchoredPosition = new Vector2(262f, 30f);
            page.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 2.2f);
            CameraInterface.Tape(page.transform, new Vector2(0f, 130f), -3f);
            Text label = CameraInterface.Write(page.transform, "Label", CameraInterface.Hand, 38, CameraInterface.Brown, TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 24;
            label.resizeTextMaxSize = 38;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            CameraInterface.Fill(label.rectTransform, 36f, 26f, 36f, 30f);
            Fields.Set(holder.AddComponent<FirstNotes>(), "label", label);
        }

        /// <summary>When he goes for a walk, Bigfoot goes from one of these to another.</summary>
        static Object[] Places(Transform world, Collider ground, string name, IEnumerable<Vector2> at)
        {
            Transform holder = new GameObject(name).transform;
            holder.SetParent(world, false);
            Vector2[] places = at.ToArray();
            var made = new Object[places.Length];
            for (int i = 0; i < places.Length; i++)
            {
                Transform place = new GameObject("Place" + i).transform;
                place.SetParent(holder, false);
                place.localPosition = ForestBuilder.OnGround(ground, places[i]);
                made[i] = place;
            }

            return made;
        }

        static void BuildSpawner(Transform world, Collider ground, ForestLayout layout)
        {
            // He starts the day on the far shore of the lake and looks at the water, so that whoever comes up the path finds the
            // lake first, and then him, long before his cabin.
            Transform start = new GameObject("BigFootStart").transform;
            start.SetParent(world, false);
            start.localPosition = ForestBuilder.OnGround(ground, RoutinePlaces.FindRoom(ground, layout.Shores[0], 6f, layout.IsDry));
            start.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Object[] shores = Places(world, ground, "BigFootShores", layout.Shores);
            Object[] places = Places(world, ground, "BigFootPlaces",
                layout.landmarks.Select(one => one.at).Concat(layout.Shores).Append(layout.cabin + new Vector2(0f, -8.5f)));

            var spawner = GameObject.Find("/Session").AddComponent<BigFootSpawner>();
            Fields.Set(spawner, "prefab", AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath).GetComponent<BigFoot>());
            Fields.Set(spawner, "start", start);
            Fields.Set(spawner, "shores", shores);
            Fields.Set(spawner, "places", places);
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
