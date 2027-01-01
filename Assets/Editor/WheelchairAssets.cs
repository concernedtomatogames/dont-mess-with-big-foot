using System.IO;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>Builds the prefab of the wheelchair, for anyone with the skeleton that all characters share.</summary>
    public static class WheelchairAssets
    {
        public const string Path = "Assets/Prefabs/Wheelchair.prefab";

        /// <summary>The share of the screen's height under which each level gives way to the next. The last one never goes away.</summary>
        static readonly float[] LevelHeights = { 0.30f, 0.09f, 0.0001f };

        [MenuItem("Tools/Big Foot/Rebuild Wheelchair")]
        public static void Rebuild()
        {
            var root = new GameObject("Wheelchair");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(BlendImport.Wheelchair));
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            new ForestMaterials().Dress(model);
            var group = model.GetComponent<LODGroup>();
            LOD[] levels = group.GetLODs();
            if (levels.Length != LevelHeights.Length)
            {
                throw new InvalidDataException("The wheelchair has " + levels.Length + " levels of detail. Run ArtSource/Wheelchair/build_wheelchair.py");
            }

            for (int i = 0; i < levels.Length; i++)
            {
                levels[i].screenRelativeTransitionHeight = LevelHeights[i];
            }

            group.SetLODs(levels);
            root.AddComponent<Wheelchair>();
            PrefabUtility.SaveAsPrefabAsset(root, Path);
            Object.DestroyImmediate(root);
        }

        /// <summary>Gives a photographer one that waits out of sight below their figure, until they use it.</summary>
        public static void AddTo(GameObject photographer, Transform figure)
        {
            Rebuild();
            var chair = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Path), figure);
            chair.SetActive(false);
            Fields.Set(photographer.AddComponent<PhotographerWheelchair>(), "chair", chair.GetComponent<Wheelchair>());
        }
    }
}
