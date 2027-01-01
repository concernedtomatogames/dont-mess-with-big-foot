using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>
    /// Builds the body that the photographers have in the forest and in the studio: everyone they can be and everything they can wear,
    /// on the bones of the Adventurer. All the characters have the same ones.
    /// </summary>
    public static class FigurePrefab
    {
        public const string Path = "Assets/Prefabs/Figure.prefab";
        const string Folder = "Assets/Meshes/Characters/Photographer/";

        /// <summary>
        /// ArtSource/Outfits/build_outfits.py and ArtSource/Glasses/build_glasses.py make them. Each file has one mesh for each character,
        /// called for example Scarf_Explorer.
        /// </summary>
        static readonly (Hat Hat, Glasses Glasses, Outfit Outfit, string File)[] Wardrobe =
        {
            (Hat.Felt, Glasses.None, Outfit.Plain, "FeltHat"),
            (Hat.Straw, Glasses.None, Outfit.Plain, "StrawHat"),
            (Hat.Beanie, Glasses.None, Outfit.Plain, "Beanie"),
            (Hat.Bucket, Glasses.None, Outfit.Plain, "BucketHat"),
            (Hat.None, Glasses.Round, Outfit.Plain, "RoundGlasses"),
            (Hat.None, Glasses.Aviators, Outfit.Plain, "Aviators"),
            (Hat.None, Glasses.Square, Outfit.Plain, "SquareGlasses"),
            (Hat.None, Glasses.CatEye, Outfit.Plain, "CatEyeGlasses"),
            (Hat.None, Glasses.Hearts, Outfit.Plain, "HeartGlasses"),
            (Hat.None, Glasses.None, Outfit.Gardener, "Gardener"),
            (Hat.None, Glasses.None, Outfit.Scarf, "Scarf"),
        };

        /// <summary>
        /// The share of the screen's height under which each level gives way to the next. The game multiplies it by the LOD
        /// bias of the quality level. The last one never goes away.
        /// </summary>
        static readonly float[] LevelHeights = { 0.55f, 0.22f, 0.08f, 0.0001f };

        static CharacterKind[] Characters => (CharacterKind[])Enum.GetValues(typeof(CharacterKind));

        public static void Rebuild()
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(CameraAssets.ModelOf(CharacterKind.Adventurer)));
            root.name = "Figure";
            root.GetComponent<Animator>().applyRootMotion = false;
            var figure = root.AddComponent<Figure>();
            var serialized = new SerializedObject(figure);
            Dictionary<string, Transform> bones = root.GetComponentInChildren<SkinnedMeshRenderer>(true).bones.ToDictionary(one => one.name);
            var levels = new List<Renderer>[LevelHeights.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i] = new List<Renderer>();
            }

            SerializedProperty bodies = serialized.FindProperty("bodies");
            bodies.arraySize = Characters.Length;
            foreach (CharacterKind character in Characters)
            {
                SkinnedMeshRenderer[] own = BodyOf(character, root, bones);
                SerializedProperty one = bodies.GetArrayElementAtIndex((int)character);
                one.FindPropertyRelative("character").intValue = (int)character;
                one.FindPropertyRelative("paint").objectReferenceValue = CameraAssets.PaintOf(character);
                SerializedProperty list = one.FindPropertyRelative("levels");
                list.arraySize = own.Length;
                for (int i = 0; i < own.Length; i++)
                {
                    levels[i].Add(own[i]);
                    list.GetArrayElementAtIndex(i).objectReferenceValue = own[i];
                    own[i].gameObject.SetActive(character == CharacterKind.Adventurer);
                }
            }

            FillWardrobe(serialized.FindProperty("wardrobe"), root, bones, levels);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var group = root.GetComponent<LODGroup>();
            group.SetLODs(levels.Select((one, i) => new LOD(LevelHeights[i], one.ToArray())).ToArray());

            // After the levels of detail: it has its own.
            Fields.Set(figure, "chair", WheelchairAssets.AddTo(root.transform));
            PrefabUtility.SaveAsPrefabAsset(root, Path);
            Object.DestroyImmediate(root);
        }

        /// <summary>Of every level, from the nearest to the farthest. The ones of the Adventurer are there already.</summary>
        static SkinnedMeshRenderer[] BodyOf(CharacterKind character, GameObject root, Dictionary<string, Transform> bones)
        {
            GameObject model = character == CharacterKind.Adventurer ? root : CameraAssets.Load<GameObject>(CameraAssets.ModelOf(character));
            SkinnedMeshRenderer[] made = model.GetComponent<LODGroup>().GetLODs().Select(one => (SkinnedMeshRenderer)one.renderers.Single()).ToArray();
            if (made.Any(one => one.sharedMesh.subMeshCount != 2 || one.sharedMesh.GetIndexCount(1) > one.sharedMesh.GetIndexCount(0) / 5))
            {
                throw new InvalidDataException(character + " needs its hands as the last part. Run ArtSource/Adventurer/hands.py");
            }

            if (made.Length != LevelHeights.Length)
            {
                throw new InvalidDataException(character + " has " + made.Length + " levels of detail. Run ArtSource/Adventurer/levels.py");
            }

            return character == CharacterKind.Adventurer ? made
                : Array.ConvertAll(made, one => Copy(one, one.name, root.transform, bones, one.sharedMaterials));
        }

        static void FillWardrobe(SerializedProperty list, GameObject root, Dictionary<string, Transform> bones, List<Renderer>[] levels)
        {
            var materials = new ForestMaterials();
            list.arraySize = Wardrobe.Length * Characters.Length;
            int count = 0;
            foreach ((Hat hat, Glasses glasses, Outfit outfit, string file) in Wardrobe)
            {
                SkinnedMeshRenderer[] cuts = CameraAssets.Load<GameObject>(Folder + file + ".blend").GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (CharacterKind character in Characters)
                {
                    string name = file + "_" + character;
                    SkinnedMeshRenderer made = cuts.FirstOrDefault(one => one.name == name)
                        ?? throw new InvalidDataException(file + ".blend has nothing for " + character + ". Run build_outfits.py or build_glasses.py");
                    SkinnedMeshRenderer worn = Copy(made, name, root.transform, bones,
                        made.sharedMaterials.Select(one => materials.Shared(one.name)).ToArray());
                    worn.gameObject.SetActive(false);
                    foreach (List<Renderer> level in levels)
                    {
                        level.Add(worn);
                    }

                    SerializedProperty one = list.GetArrayElementAtIndex(count++);
                    one.FindPropertyRelative("character").intValue = (int)character;
                    one.FindPropertyRelative("hat").intValue = (int)hat;
                    one.FindPropertyRelative("glasses").intValue = (int)glasses;
                    one.FindPropertyRelative("outfit").intValue = (int)outfit;
                    one.FindPropertyRelative("hidesHands").boolValue = outfit == Outfit.Gardener;
                    one.FindPropertyRelative("model").objectReferenceValue = worn.gameObject;
                }
            }
        }

        /// <summary>One more mesh on the bones of the body.</summary>
        static SkinnedMeshRenderer Copy(SkinnedMeshRenderer made, string name, Transform parent, Dictionary<string, Transform> bones, Material[] materials)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var skin = holder.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = made.sharedMesh;
            skin.sharedMaterials = materials;
            skin.bones = Array.ConvertAll(made.bones, one => bones.TryGetValue(one.name, out Transform own) ? own
                : throw new InvalidDataException(name + " needs the bone " + one.name + ", which the Adventurer doesn't have"));
            skin.rootBone = bones[made.rootBone.name];
            skin.localBounds = made.localBounds;
            return skin;
        }
    }
}
