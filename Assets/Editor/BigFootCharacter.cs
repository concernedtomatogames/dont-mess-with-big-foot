using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Turns the output of ArtSource/BigFoot/build_bigfoot.py into the Bigfoot prefab.
    /// Run it from the menu after rebuilding the model. It keeps the existing asset GUIDs.
    /// </summary>
    public static class BigFootCharacter
    {
        const string ModelFolder = "Assets/Meshes/Characters/BigFoot/";
        public const string ModelPath = ModelFolder + "BigFoot.blend";
        const string MaterialPath = ModelFolder + "BigFoot.mat";
        const string ControllerPath = "Assets/Animations/Controllers/BigFoot.controller";
        // How much of the screen's height he fills when each level of detail gives way to the next. The last one never
        // disappears. Quality multiplies his size by 2 on Ultra and by 0.7 on Low, so Ultra keeps the best one up to 13 m.
        static readonly float[] LodHeights = { 0.5f, 0.22f, 0.09f, 0.0001f };
        const string IdlePath = "Assets/Animations/BigFoot/breathing.fbx";
        public const string PrefabPath = "Assets/Prefabs/BigFoot.prefab";

        [MenuItem("Tools/Big Foot/Rebuild Character")]
        public static void Rebuild()
        {
            AssetDatabase.Refresh();
            ImportTexture(ModelFolder + "BigFoot_BaseColor.png", TextureImporterType.Default);
            ImportTexture(ModelFolder + "BigFoot_Normal.png", TextureImporterType.NormalMap);
            Material material = BuildMaterial();
            ImportModel(material);
            BuildPrefab(BuildController());
            AssetDatabase.SaveAssets();
        }

        static void ImportTexture(string path, TextureImporterType type)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = type;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            // Alpha is smoothness, not transparency.
            importer.alphaIsTransparency = false;
            importer.SaveAndReimport();
        }

        static Material BuildMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ModelFolder + "BigFoot_BaseColor.png"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ModelFolder + "BigFoot_Normal.png"));
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_SmoothnessTextureChannel", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(material);
            return material;
        }

        static void ImportModel(Material material)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            // BlendImport sets the rest.
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "BigFoot"), material);
            importer.SaveAndReimport();
        }

        static AnimatorController BuildController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller != null)
            {
                return controller;
            }

            // Only the idle for now. TO-DO 1.15 adds the rest of the states.
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorState idle = controller.layers[0].stateMachine.AddState("Idle");
            idle.motion = LoadClip(IdlePath);
            return controller;
        }

        public static AnimationClip LoadClip(string path)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            throw new FileNotFoundException("No animation clip in " + path);
        }

        static void BuildPrefab(RuntimeAnimatorController controller)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            instance.name = "BigFoot";
            var levels = instance.GetComponent<LODGroup>();
            LOD[] lods = levels.GetLODs();
            for (int i = 0; i < lods.Length; i++)
            {
                lods[i].screenRelativeTransitionHeight = LodHeights[i];
            }

            levels.SetLODs(lods);
            var animator = instance.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            BigFootPoints.Fill(instance);
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
        }
    }
}
