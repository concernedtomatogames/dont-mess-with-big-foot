using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DontMess.Editor
{
    /// <summary>
    /// The yogurt that Bigfoot throws and everything it leaves behind. The cups are YogurtCup.blend and YogurtCupEmpty.blend,
    /// and ArtSource/Yogurt/paint_yogurt.py paints the pictures.
    /// </summary>
    public static class YogurtAssets
    {
        /// <summary>Bigger than in real life, so it can be seen coming.</summary>
        public const float CupScale = 1.5f;

        public const string PrefabPath = "Assets/Prefabs/Yogurt.prefab";
        const string BlobsPath = "Assets/Prefabs/YogurtBlobs.prefab";
        const string Textures = "Assets/Textures/Yogurt/";
        const string Models = "Assets/Meshes/Interactables/";
        const int Pictures = 3;

        [MenuItem("Tools/Big Foot/Rebuild Yogurt")]
        public static void Rebuild()
        {
            AssetDatabase.Refresh();
            foreach (string path in Directory.GetFiles(Textures, "*.png"))
            {
                ImportPicture(path.Replace('\\', '/'));
            }

            BuildYogurt();
            BuildBlobs();
            AssetDatabase.SaveAssets();
        }

        static void ImportPicture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool isLens = path.Contains("Lens");
            importer.textureType = isLens ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (isLens)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
            }

            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = !isLens;
            importer.mipMapsPreserveCoverage = !isLens;
            importer.alphaTestReferenceValue = 0.5f;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        static Material BuildMaterial(string name)
        {
            string path = Textures + name + ".mat";
            // From scratch, but with the same GUID: another shader may have left its values in the file.
            var material = new Material(Shader.Find("Dont Mess/Yogurt")) { name = name };
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + ".png"));
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(material, path);
                return material;
            }

            EditorUtility.CopySerialized(material, old);
            Object.DestroyImmediate(material);
            EditorUtility.SetDirty(old);
            return old;
        }

        /// <summary>A cup with its bottom at the origin, without a collider.</summary>
        public static GameObject MakeCup(string model, Transform parent)
        {
            var cup = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".blend"));
            cup.transform.SetParent(parent, false);
            cup.transform.localScale = Vector3.one * CupScale;
            return cup;
        }

        static void BuildYogurt()
        {
            var root = new GameObject("Yogurt");
            root.AddComponent<NetworkObject>();
            var yogurt = root.AddComponent<Yogurt>();
            // It turns around its middle.
            Transform middle = new GameObject("Middle").transform;
            middle.SetParent(root.transform, false);
            GameObject cup = MakeCup("YogurtCup", middle);
            cup.transform.localPosition = Vector3.down * (0.09f * CupScale);
            Fields.Set(yogurt, "cup", middle);
            Fields.Set(yogurt, "parts", cup.GetComponentsInChildren<Renderer>().Cast<Object>().ToArray());
            ForestPalette palette = ForestPalette.Load();
            Fields.Set(yogurt, "plain", ForestPalette.Parse(palette.yogurt));
            Fields.Set(yogurt, "sticky", ForestPalette.Parse(palette.yogurtSticky));
            Fields.Set(yogurt, "explosive", ForestPalette.Parse(palette.yogurtExplosive));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        static void BuildBlobs()
        {
            ParticleSystem blobs = MakeParticles("YogurtBlobs", null, BuildMaterial("Yogurt_Drop"), 16);
            ParticleSystem.MainModule main = blobs.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            blobs.GetComponent<ParticleSystemRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(blobs.gameObject, BlobsPath);
            Object.DestroyImmediate(blobs.gameObject);
        }

        /// <summary>Particles that only appear when a script asks for them.</summary>
        static ParticleSystem MakeParticles(string name, Transform parent, Material material, int most)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = most;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // They must fall and end even if nobody looks.
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.maxParticleSize = 10f;
            renderer.receiveShadows = true;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }

        /// <summary>The part of the scene that shows splashes.</summary>
        public static void BuildSplash(GameObject holder)
        {
            var splash = holder.AddComponent<YogurtSplash>();
            ParticleSystem drops = MakeParticles("Drops", holder.transform, BuildMaterial("Yogurt_Drop"), 220);
            ParticleSystem.MainModule main = drops.main;
            main.gravityModifier = 1.25f;
            ParticleSystem.SizeOverLifetimeModule size = drops.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.9f), new Keyframe(1f, 0f)));
            Fields.Set(splash, "drops", drops);

            var puddles = new Object[Pictures];
            for (int i = 0; i < Pictures; i++)
            {
                ParticleSystem puddle = MakeParticles("Puddles" + i, holder.transform, BuildMaterial("Yogurt_Splat" + i), 12);
                main = puddle.main;
                main.startRotation3D = true;
                // Flat on the ground, not towards the camera.
                puddle.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;
                size = puddle.sizeOverLifetime;
                size.enabled = true;
                // It lands, spreads, stays for a while and dries.
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.3f, 0f, 200f), new Keyframe(0.006f, 1.06f, 0f, 0f), new Keyframe(0.014f, 1f, 0f, 0f),
                    new Keyframe(0.93f, 1f, 0f, 0f), new Keyframe(1f, 0f, -20f, 0f)));
                puddles[i] = puddle;
            }

            Fields.Set(splash, "puddles", puddles);
            var cups = new Object[4];
            for (int i = 0; i < cups.Length; i++)
            {
                Transform cup = MakeCup("YogurtCupEmpty", holder.transform).transform;
                cup.name = "EmptyCup" + i;
                cup.gameObject.SetActive(false);
                cups[i] = cup;
            }

            Fields.Set(splash, "emptyCups", cups);
            Fields.Set(splash, "blobs", AssetDatabase.LoadAssetAtPath<GameObject>(BlobsPath).GetComponent<ParticleSystem>());
        }

        /// <summary>The part of the interface that covers the view after a hit.</summary>
        public static void BuildLens(GameObject holder)
        {
            var canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Behind the text.
            canvas.sortingOrder = -10;
            var scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            // Most of the view, with a hole to find the way.
            (int picture, Vector2 at, float size, float turn)[] places =
            {
                (2, new Vector2(-560f, 130f), 900f, 0f), (1, new Vector2(330f, 210f), 820f, 0f), (0, new Vector2(790f, -120f), 660f, 8f),
                (0, new Vector2(-150f, -330f), 520f, -10f),
            };
            var smears = new Object[places.Length];
            for (int i = 0; i < places.Length; i++)
            {
                var smear = new GameObject("Smear" + i).AddComponent<Image>();
                smear.transform.SetParent(holder.transform, false);
                smear.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Textures + "Yogurt_Lens" + places[i].picture + ".png");
                // Draws its shape instead of the empty corners.
                smear.useSpriteMesh = true;
                smear.raycastTarget = false;
                smear.rectTransform.sizeDelta = Vector2.one * places[i].size;
                smear.rectTransform.anchoredPosition = places[i].at;
                smear.rectTransform.localRotation = Quaternion.Euler(0f, 0f, places[i].turn);
                smears[i] = smear;
            }

            Fields.Set(holder.AddComponent<YogurtLens>(), "smears", smears);
        }
    }
}
