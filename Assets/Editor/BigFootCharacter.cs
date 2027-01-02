using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess.Editor
{
    /// <summary>
    /// Turns the output of ArtSource/BigFoot/build_bigfoot.py into the Bigfoot prefab.
    /// Run it from the menu after rebuilding the model. It keeps the existing asset GUIDs.
    /// </summary>
    public static class BigFootCharacter
    {
        const string ModelFolder = "Assets/Meshes/Characters/BigFoot/";
        const string Things = "Assets/Meshes/Interactables/";
        public const string ModelPath = ModelFolder + "BigFoot.blend";
        const string MaterialPath = ModelFolder + "BigFoot.mat";
        const string ControllerPath = "Assets/Animations/Controllers/BigFoot.controller";
        // How much of the screen's height he fills when each level of detail gives way to the next. The last one never
        // disappears. Quality multiplies his size by 2 on Ultra and by 0.7 on Low, so Ultra keeps the best one up to 13 m.
        static readonly float[] LodHeights = { 0.5f, 0.22f, 0.09f, 0.0001f };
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

        /// <summary>
        /// Only his animator and his prefab, after a change in his animations or his components. The model stays as it is, so
        /// Unity doesn't have to open Blender.
        /// </summary>
        [MenuItem("Tools/Big Foot/Rebuild Character Without Model")]
        public static void RebuildPrefab()
        {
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
            // Blender doesn't export how his expressions turn the skin, and without it his brow would have no shade.
            importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "BigFoot"), material);
            importer.SaveAndReimport();
        }

        /// <summary>One state for each thing he does. <see cref="BigFootAnimation"/> chooses it, so there are no transitions.</summary>
        static AnimatorController BuildController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            AnimatorStateMachine states = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState old in states.states)
            {
                states.RemoveState(old.state);
            }

            foreach (Object part in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (part is BlendTree)
                {
                    Object.DestroyImmediate(part, true);
                }
            }

            controller.parameters = new[]
            {
                new AnimatorControllerParameter { name = BigFootAnimation.SpeedName, type = AnimatorControllerParameterType.Float },
                new AnimatorControllerParameter { name = BigFootAnimation.RateName, type = AnimatorControllerParameterType.Float, defaultFloat = 1f },
            };

            states.defaultState = AddState(states, "Idle", BigFootClips.Load("Idle"));
            foreach (string name in new[] { "Scratch", "Step", "Search", "Notice", "Throw", "Celebrate", "Stomp", "Water", "Yogurt", "WatchTv", "Dance", "Sleep", "Berries", "Honey", "Mushrooms", "WashFeet", "SkipStone" })
            {
                AddState(states, name, BigFootClips.Load(name));
            }

            var gaits = new BlendTree
            {
                name = "Gaits", blendType = BlendTreeType.Simple1D, blendParameter = BigFootAnimation.SpeedName, useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(gaits, controller);
            gaits.AddChild(BigFootClips.Load("Stand"), 0f);
            gaits.AddChild(BigFootClips.Load("Walk"), Speeds.BigFootWalk);
            gaits.AddChild(BigFootClips.Load("Run"), Speeds.BigFootRun);
            AnimatorState move = AddState(states, "Move", gaits);
            move.speedParameterActive = true;
            move.speedParameter = BigFootAnimation.RateName;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static AnimatorState AddState(AnimatorStateMachine states, string name, Motion motion)
        {
            AnimatorState state = states.AddState(name);
            state.motion = motion;
            state.writeDefaultValues = true;
            return state;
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
            // His head and feet follow what is around him, on top of the pose. He is only one.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            AddBehavior(instance);
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
        }

        static void AddBehavior(GameObject instance)
        {
            instance.AddComponent<NetworkObject>();
            // Only the host moves him.
            var sync = instance.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            sync.UseUnreliableDeltas = true;
            sync.SyncRotAngleX = false;
            sync.SyncRotAngleZ = false;
            sync.SyncScaleX = false;
            sync.SyncScaleY = false;
            sync.SyncScaleZ = false;

            var agent = instance.AddComponent<NavMeshAgent>();
            agent.radius = 0.8f;
            agent.height = 3f;
            agent.angularSpeed = 330f;
            agent.stoppingDistance = 0.3f;
            // The host turns it on.
            agent.enabled = false;

            var body = instance.AddComponent<CapsuleCollider>();
            body.radius = 0.7f;
            body.height = 2.9f;
            body.center = new Vector3(0f, 1.45f, 0f);

            var bigFoot = instance.AddComponent<BigFoot>();
            Fields.Set(bigFoot, "yogurtPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(YogurtAssets.PrefabPath).GetComponent<Yogurt>());
            instance.AddComponent<BigFootFace>();
            instance.AddComponent<Television>();
            instance.AddComponent<BigFootTricks>();
            var figure = instance.GetComponent<BigFootAnimation>();
            Transform cup = PutCupInHand(instance);
            Fields.Set(figure, "cup", cup.gameObject);
            var serialized = new SerializedObject(figure);
            serialized.FindProperty("releasePoint").vector3Value = FindReleasePoint(cup.localPosition);
            serialized.FindProperty("stompPoint").vector3Value = FindStompPoint();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PutToolsInHands(instance);
            PutStoneInHand(instance);
            foreach (Transform one in instance.GetComponentsInChildren<Transform>(true))
            {
                one.gameObject.layer = Layers.BigFoot;
            }
        }

        /// <summary>It stands on his open palm. In the pose of the model his arms are open and the palms look down.</summary>
        static Transform PutCupInHand(GameObject instance)
        {
            Transform hand = instance.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand);
            Transform cup = YogurtAssets.MakeCup("YogurtCup", instance.transform).transform;
            cup.name = "Cup";
            cup.SetPositionAndRotation(hand.position + new Vector3(0.17f, -0.07f, 0f), Quaternion.Euler(180f, 0f, 0f));
            cup.SetParent(hand, true);
            return cup;
        }

        /// <summary>
        /// Each thing is in his hand as his own animation needs it. Their origin is where he grips them, and ArtSource/Things/build_things.py
        /// makes them.
        /// </summary>
        static void PutToolsInHands(GameObject instance)
        {
            var materials = new ForestMaterials();
            var tools = instance.AddComponent<BigFootTools>();
            // The spout looks at his plants.
            Put("wateringCan", "WateringCan", HumanBodyBones.RightHand, "Water", 0f, new Vector3(24f, 0f, 0f));
            Put("spoon", "Spoon", HumanBodyBones.RightHand, "Yogurt", 1f, Vector3.zero);
            Put("basket", "Basket", HumanBodyBones.LeftHand, "Berries", 0.2f, Vector3.zero);

            void Put(string field, string model, HumanBodyBones side, string clip, float time, Vector3 turn)
            {
                var figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
                try
                {
                    BigFootClips.Load(clip).SampleAnimation(figure, time);
                    figure.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var posed = figure.GetComponent<Animator>();
                    bool isLeft = side == HumanBodyBones.LeftHand;
                    Transform hand = posed.GetBoneTransform(side);
                    Vector3 first = posed.GetBoneTransform(isLeft ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal).position;
                    Vector3 last = posed.GetBoneTransform(isLeft ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal).position;
                    Vector3 grip = Vector3.Lerp(hand.position, (first + last) * 0.5f, 0.9f);

                    Transform own = instance.GetComponent<Animator>().GetBoneTransform(side);
                    var tool = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Things + model + ".blend"), own);
                    materials.Dress(tool);
                    tool.transform.localPosition = hand.InverseTransformPoint(grip);
                    tool.transform.localRotation = Quaternion.Inverse(hand.rotation) * Quaternion.Euler(turn);
                    Fields.Set(tools, field, tool);
                }
                finally
                {
                    Object.DestroyImmediate(figure);
                }
            }
        }

        /// <summary>One of the flat stones of the paths, in the size of his hand, or nobody would see it on the water.</summary>
        static void PutStoneInHand(GameObject instance)
        {
            const float size = 0.34f;
            var inHand = new Vector3(0.17f, -0.07f, 0f);
            var stone = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Meshes/Environment/AutumnForest-new-meshes/PathStone.blend"), instance.transform);
            stone.name = "Stone";
            new ForestMaterials().Dress(stone);
            Vector3 whole = stone.GetComponentInChildren<Renderer>().bounds.size;
            stone.transform.localScale *= size / Mathf.Max(whole.x, whole.z);
            var lake = instance.AddComponent<BigFootAtTheLake>();
            Fields.Set(lake, "stone", stone.transform);
            var serialized = new SerializedObject(lake);
            Vector3 palm = instance.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand)
                .InverseTransformVector(instance.transform.TransformVector(inHand));
            serialized.FindProperty("inHand").vector3Value = palm;
            serialized.FindProperty("releasePoint").vector3Value = FindReleasePoint(palm, "SkipStone", BigFootMoves.SkipRelease);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Under the middle of his right foot when it hits the ground, from where he stands.</summary>
        static Vector3 FindStompPoint()
        {
            var figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            try
            {
                BigFootClips.Load("Stomp").SampleAnimation(figure, BigFootMoves.StompHit);
                figure.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = figure.GetComponent<Animator>();
                Vector3 middle = (animator.GetBoneTransform(HumanBodyBones.RightFoot).position
                    + animator.GetBoneTransform(HumanBodyBones.RightToes).position) / 2f;
                return new Vector3(middle.x, 0f, middle.z);
            }
            finally
            {
                Object.DestroyImmediate(figure);
            }
        }

        /// <summary>Where the throw has his hand when he lets go, from his feet.</summary>
        static Vector3 FindReleasePoint(Vector3 inHand, string clip = "Throw", float time = BigFootMoves.ThrowRelease)
        {
            var figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            try
            {
                BigFootClips.Load(clip).SampleAnimation(figure, time);
                figure.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                return figure.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand).TransformPoint(inHand);
            }
            finally
            {
                Object.DestroyImmediate(figure);
            }
        }
    }
}
