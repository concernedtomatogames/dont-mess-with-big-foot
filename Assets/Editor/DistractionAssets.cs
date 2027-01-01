using System;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>Bigfoot's dog, and what the photographers throw to distract him.</summary>
    public static class DistractionAssets
    {
        public const string PrefabPath = "Assets/Prefabs/Distraction.prefab";
        public const string DogPath = "Assets/Prefabs/Dog.prefab";
        public const string ArtPath = "Assets/Settings/DistractionArt.asset";
        const string Folder = "Assets/Prefabs/Distractions";
        const string DogModel = "Assets/Meshes/Characters/dog.blend";
        const string Sounds = "Assets/Sounds/";
        const string Forest = "Assets/Meshes/Environment/AutumnForest-new-meshes/";

        /// <summary>
        /// None of them has its own model yet, so these are other things that look a bit like them. To replace one, write its
        /// .blend file here, with 1 as thickness for the cardboard, and run "Rebuild Distractions".
        /// </summary>
        static readonly Model[] Models =
        {
            // Something small and round.
            new(DistractionKind.Toy, Forest + "Mushrooms.blend", 0.34f, 0.5f),
            // An empty cup of yogurt is also slippery.
            new(DistractionKind.Banana, "Assets/Meshes/Interactables/YogurtCupEmpty.blend", 0.26f, 0.6f),
            // Bigfoot himself, as thin as cardboard.
            new(DistractionKind.Cutout, "Assets/Meshes/Characters/BigFoot/BigFoot.blend", 2.8f, 0.09f, 0.05f),
            // Something like a stick.
            new(DistractionKind.Treat, Forest + "LogCut.blend", 0.32f, 0.6f),
        };

        /// <summary>One of the things to throw.</summary>
        sealed class Model
        {
            public readonly DistractionKind Kind;
            public readonly string Path;
            /// <summary>Its longest side on the ground, in meters.</summary>
            public readonly float Size;
            /// <summary>How big it is in the hand, compared with the ground.</summary>
            public readonly float InHand;
            /// <summary>1 is as it was made.</summary>
            public readonly float Thickness;

            public Model(DistractionKind kind, string path, float size, float inHand, float thickness = 1f)
            {
                (Kind, Path, Size, InHand, Thickness) = (kind, path, size, inHand, thickness);
            }
        }

        [MenuItem("Tools/Big Foot/Rebuild Distractions")]
        public static void Rebuild()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            DistractionArt art = BuildArt();
            BuildDistraction(art);
            BuildDog(art);
            TeachTricks();
            AssetDatabase.SaveAssets();
        }

        static DistractionArt BuildArt()
        {
            var art = AssetDatabase.LoadAssetAtPath<DistractionArt>(ArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<DistractionArt>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }

            art.looks = Array.ConvertAll(Models, one =>
            {
                GameObject model = BuildModel(one);
                return new DistractionArt.Look
                {
                    kind = one.Kind, model = model, inHand = one.InHand, picture = DistractionPictures.Take(one.Kind, model),
                };
            });
            art.squeak = Sound("squeak");
            art.slip = Sound("slip");
            art.bark = Sound("bark");
            art.munch = Sound("munch");
            art.land = Sound("landing");
            art.toss = Sound("paper");
            EditorUtility.SetDirty(art);
            return art;
        }

        static AudioClip Sound(string name) => CameraAssets.Load<AudioClip>(Sounds + name + ".wav");

        /// <summary>Only what can be seen, in its size and with its bottom in the middle at the origin.</summary>
        static GameObject BuildModel(Model one)
        {
            var root = new GameObject(one.Kind.ToString());
            Transform holder = new GameObject("Model").transform;
            holder.SetParent(root.transform, false);
            var model = Object.Instantiate(CameraAssets.Load<GameObject>(one.Path), holder);
            model.name = Path.GetFileNameWithoutExtension(one.Path);
            KeepFarthestLevel(model);

            Bounds bounds = BoundsOf(model);
            float scale = one.Size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            holder.localScale = new Vector3(scale, scale, scale * one.Thickness);
            Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            holder.localPosition = -Vector3.Scale(bottom, holder.localScale);
            GameObject made = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + one.Kind + ".prefab");
            Object.DestroyImmediate(root);
            return made;
        }

        // They are small or simple, so one level is enough.
        static void KeepFarthestLevel(GameObject model)
        {
            if (model.TryGetComponent(out LODGroup group))
            {
                Renderer[] kept = group.GetLODs().Last().renderers;
                Object.DestroyImmediate(group);
                foreach (Renderer part in model.GetComponentsInChildren<Renderer>().Except(kept))
                {
                    Object.DestroyImmediate(part.gameObject);
                }
            }

            foreach (Component one in model.GetComponentsInChildren<Component>().Where(one => one is Collider or Animator))
            {
                Object.DestroyImmediate(one);
            }
        }

        static Bounds BoundsOf(GameObject model)
        {
            Renderer[] parts = model.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0)
            {
                throw new InvalidDataException("Nothing to see in " + model.name);
            }

            Bounds bounds = parts[0].bounds;
            foreach (Renderer part in parts)
            {
                bounds.Encapsulate(part.bounds);
            }

            return bounds;
        }

        static void BuildDistraction(DistractionArt art)
        {
            var root = new GameObject("Distraction");
            root.AddComponent<NetworkObject>();
            Fields.Set(root.AddComponent<Distraction>(), "art", art);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        static void BuildDog(DistractionArt art)
        {
            var root = new GameObject("Dog");
            root.AddComponent<NetworkObject>();
            // Only the host moves it, like Bigfoot.
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            sync.UseUnreliableDeltas = true;
            sync.SyncRotAngleX = false;
            sync.SyncRotAngleZ = false;
            sync.SyncScaleX = false;
            sync.SyncScaleY = false;
            sync.SyncScaleZ = false;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 0.6f;
            agent.acceleration = 22f;
            agent.stoppingDistance = 0.2f;
            // It gets out of Bigfoot's way, and not the other way around.
            agent.avoidancePriority = 70;
            // The host turns it on.
            agent.enabled = false;

            Transform figure = new GameObject("Figure").transform;
            figure.SetParent(root.transform, false);
            PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(DogModel), figure);
            Fields.Set(root.AddComponent<DogBody>(), "figure", figure);
            Fields.Set(root.AddComponent<Dog>(), "art", art);
            PrefabUtility.SaveAsPrefabAsset(root, DogPath);
            Object.DestroyImmediate(root);
        }

        // "Rebuild Character" also does it, but it makes everything of his again.
        static void TeachTricks()
        {
            GameObject bigFoot = PrefabUtility.LoadPrefabContents(BigFootCharacter.PrefabPath);
            if (!bigFoot.TryGetComponent(out BigFootTricks _))
            {
                bigFoot.AddComponent<BigFootTricks>();
                PrefabUtility.SaveAsPrefabAsset(bigFoot, BigFootCharacter.PrefabPath);
            }

            PrefabUtility.UnloadPrefabContents(bigFoot);
        }

        /// <summary>The three slots, in the bottom right corner.</summary>
        public static void BuildBar(GameObject holder)
        {
            AddCanvas(holder, 5);
            var strips = new Object[DistractionSet.Slots];
            var labels = new Object[DistractionSet.Slots];
            float[] tilts = { -1.4f, 1.1f, -0.8f };
            for (int i = 0; i < DistractionSet.Slots; i++)
            {
                Image strip = Paper(holder.transform, "Slot" + (i + 1), Vector2.zero, new Vector2(400f, 70f));
                strip.pixelsPerUnitMultiplier = 1.7f;
                strip.rectTransform.anchorMin = strip.rectTransform.anchorMax = new Vector2(1f, 0f);
                strip.rectTransform.anchoredPosition = new Vector2(-190f, 214f - i * 74f);
                strip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilts[i]);
                Text label = Write(strip.transform, "Label", Chunky, 28, Brown, TextAnchor.MiddleLeft);
                MenuInterface.Shrinks(label, 28);
                Fill(label.rectTransform, 38f, 4f, 24f, 8f);
                strips[i] = strip.rectTransform;
                labels[i] = label;
            }

            var bar = holder.AddComponent<DistractionBar>();
            Fields.Set(bar, "strips", strips);
            Fields.Set(bar, "labels", labels);
            Fields.Set(bar, "keyColor", Orange);
        }
    }
}
