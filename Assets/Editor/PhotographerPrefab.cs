using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>Builds the stand-in photographer. The final characters come with TO-DO 3.15.</summary>
    public static class PhotographerPrefab
    {
        public const string Path = "Assets/Prefabs/Photographer.prefab";
        const string ModelPath = "Assets/Meshes/Characters/Photographer/Photographer.blend";
        const float Height = 1.75f;
        const float Radius = 0.3f;

        [MenuItem("Tools/Big Foot/Rebuild Photographer")]
        public static void Rebuild()
        {
            var root = new GameObject("Photographer");
            root.AddComponent<NetworkObject>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            model.name = "Figure";
            model.transform.SetParent(root.transform, false);
            var figure = model.GetComponentInChildren<Renderer>();
            int clothes = Array.FindIndex(figure.sharedMaterials, one => one.name == "Cloth");
            if (clothes < 0)
            {
                throw new InvalidOperationException(ModelPath + " has no material called Cloth");
            }

            var controller = root.AddComponent<CharacterController>();
            controller.height = Height;
            controller.radius = Radius;
            controller.center = new Vector3(0f, Height / 2f, 0f);

            // Each player moves their own photographer, so walking never waits for the network.
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            // A lost position is soon replaced by a newer one. Sent reliably, it would hold up all the ones behind it.
            sync.UseUnreliableDeltas = true;
            sync.SyncRotAngleX = false;
            sync.SyncRotAngleZ = false;
            sync.SyncScaleX = false;
            sync.SyncScaleY = false;
            sync.SyncScaleZ = false;

            var photographer = root.AddComponent<Photographer>();
            Fields.Set(photographer, "figure", figure);
            Fields.Set(photographer, "clothes", clothes);

            root.AddComponent<PhotographerMovement>();
            var view = root.AddComponent<PhotographerView>();
            Fields.Set(view, "body", Bone(model, "Body"));
            Fields.Set(view, "head", Bone(model, "Head"));
            SetLayer(root, Layers.Photographer);

            PrefabUtility.SaveAsPrefabAsset(root, Path);
            UnityEngine.Object.DestroyImmediate(root);
        }

        static Transform Bone(GameObject model, string name) =>
            Array.Find(model.GetComponentsInChildren<Transform>(), one => one.name == name)
            ?? throw new InvalidOperationException(ModelPath + " has no bone called " + name);

        static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform one in root.GetComponentsInChildren<Transform>())
            {
                one.gameObject.layer = layer;
            }
        }
    }
}
