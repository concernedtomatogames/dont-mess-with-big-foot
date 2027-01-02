using System;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.Animations;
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
        const string Models = "Assets/Meshes/Interactables/";
        const string DogController = "Assets/Animations/Controllers/Dog.controller";

        /// <summary>How big each one is in the hand, compared with the ground, and how it is turned in front of the eyes. ArtSource/Things/build_things.py makes the models.</summary>
        static readonly (DistractionKind kind, float inHand, Vector3 viewTurn)[] Kinds =
        {
            // By its legs, so that its silly face shows.
            (DistractionKind.Toy, 0.5f, new Vector3(-62f, 40f, 0f)),
            (DistractionKind.Banana, 0.6f, new Vector3(6f, 158f, 4f)),
            // Otherwise whoever carries him would see nothing else.
            (DistractionKind.Cutout, 0.09f, new Vector3(6f, 158f, 4f)),
            (DistractionKind.Treat, 0.6f, new Vector3(-50f, 25f, 20f)),
        };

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

            var materials = new ForestMaterials();
            art.looks = Array.ConvertAll(Kinds, one =>
            {
                GameObject model = BuildModel(one.kind, materials);
                return new DistractionArt.Look
                {
                    kind = one.kind, model = model, inHand = one.inHand, viewTurn = one.viewTurn, picture = DistractionPictures.Take(one.kind, model),
                };
            });
            art.glint = BuildGlint();
            art.squeak = Sound("squeak");
            art.slip = Sound("slip");
            art.bark = Sound("bark");
            art.munch = Sound("munch");
            art.land = Sound("landing");
            art.toss = Sound("paper");
            EditorUtility.SetDirty(art);
            return art;
        }

        [MenuItem("Tools/Big Foot/Rebuild Banana Glint")]
        public static void RebuildGlint()
        {
            var art = CameraAssets.Load<DistractionArt>(ArtPath);
            art.glint = BuildGlint();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
        }

        /// <summary>One small star every second or so. ArtSource/Things/paint_glint.py paints it.</summary>
        static ParticleSystem BuildGlint()
        {
            const string picture = "Assets/Textures/Glint.png";
            const string look = "Assets/Textures/Glint.mat";
            var importer = (TextureImporter)AssetImporter.GetAtPath(picture);
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(look);
            if (material == null)
            {
                material = new Material(Shader.Find("Dont Mess/Glint"));
                AssetDatabase.CreateAsset(material, look);
            }

            material.SetTexture("_BaseMap", CameraAssets.Load<Texture2D>(picture));
            EditorUtility.SetDirty(material);

            var holder = new GameObject("Glint");
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.startSpeed = 0f;
            main.startLifetime = 0.55f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            main.startColor = ForestPalette.Parse("FFF3DC");
            main.maxParticles = 3;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 1.3f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.11f;
            shape.position = new Vector3(0f, 0.22f, 0f);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));
            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GameObject made = PrefabUtility.SaveAsPrefabAsset(holder, Folder + "/Glint.prefab");
            Object.DestroyImmediate(holder);
            return made.GetComponent<ParticleSystem>();
        }

        static AudioClip Sound(string name) => CameraAssets.Load<AudioClip>(Sounds + name + ".wav");

        /// <summary>Only what can be seen. It stands on its origin.</summary>
        static GameObject BuildModel(DistractionKind kind, ForestMaterials materials)
        {
            var root = new GameObject(kind.ToString());
            var model = (GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(Models + kind + ".blend"), root.transform);
            materials.Dress(model);
            GameObject made = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + kind + ".prefab");
            Object.DestroyImmediate(root);
            return made;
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

            var figure = (GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(DogModel), root.transform);
            figure.name = "Figure";
            if (!figure.TryGetComponent(out Animator animator))
            {
                animator = figure.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = BuildDogController();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
            var body = root.AddComponent<DogBody>();
            Fields.Set(body, "animator", animator);
            DogClips clips = DogClips.Load();
            Fields.Set(body, "trotStride", clips.Of("Trot").stride);
            Fields.Set(body, "runStride", clips.Of("Run").stride);
            Fields.Set(root.AddComponent<Dog>(), "art", art);
            PrefabUtility.SaveAsPrefabAsset(root, DogPath);
            Object.DestroyImmediate(root);
        }

        /// <summary>One state for each thing it does, and <see cref="DogBody"/> chooses. On the move, Pace goes from 0, standing, to 1, a trot, and 2, a run.</summary>
        static AnimatorController BuildDogController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(DogController);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(DogController);
            }

            AnimatorStateMachine states = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState old in states.states)
            {
                states.RemoveState(old.state);
            }

            foreach (BlendTree old in AssetDatabase.LoadAllAssetsAtPath(DogController).OfType<BlendTree>())
            {
                Object.DestroyImmediate(old, true);
            }

            controller.parameters = new[]
            {
                new AnimatorControllerParameter { name = DogBody.PaceName, type = AnimatorControllerParameterType.Float },
                new AnimatorControllerParameter { name = DogBody.RateName, type = AnimatorControllerParameterType.Float, defaultFloat = 1f },
            };
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(DogModel).OfType<AnimationClip>().ToArray();
            AnimationClip Clip(string name) => clips.FirstOrDefault(one => one.name == name)
                ?? throw new InvalidDataException("dog.blend has no clip " + name + ". Run ArtSource/Dog/rig_dog.py");

            AnimatorState move = controller.CreateBlendTreeInController(DogBody.MoveName, out BlendTree tree);
            move.speedParameterActive = true;
            move.speedParameter = DogBody.RateName;
            tree.blendParameter = DogBody.PaceName;
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Trot"), 1f);
            tree.AddChild(Clip("Run"), 2f);
            foreach (string name in new[] { "Bark", "Wait", "Eat", "Play", "Petted" })
            {
                states.AddState(name).motion = Clip(name);
            }

            states.defaultState = move;
            EditorUtility.SetDirty(controller);
            return controller;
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
