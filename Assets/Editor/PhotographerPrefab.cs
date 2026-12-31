using System;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>
    /// Builds the photographer: the Adventurer, with the camera and the photos. More characters and clothes come with TO-DO
    /// 3.15 and 4.4.
    /// </summary>
    public static class PhotographerPrefab
    {
        public const string Path = "Assets/Prefabs/Photographer.prefab";
        const string ControllerPath = "Assets/Animations/Controllers/Photographer.controller";
        // Made for people, so they work on any Humanoid.
        const string Clips = "Assets/Animations/BigFoot/";
        const float Height = 1.75f;
        const float Radius = 0.3f;

        /// <summary>
        /// The share of the screen's height under which each level gives way to the next. The game multiplies it by the LOD
        /// bias of the quality level. The last one never goes away.
        /// </summary>
        static readonly float[] LevelHeights = { 0.55f, 0.22f, 0.08f, 0.0001f };

        [MenuItem("Tools/Big Foot/Rebuild Photographer")]
        public static void Rebuild()
        {
            var root = new GameObject("Photographer");
            root.AddComponent<NetworkObject>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CameraAssets.AdventurerPath));
            model.name = "Figure";
            model.transform.SetParent(root.transform, false);
            Object[] figure = SetLevels(model.GetComponent<LODGroup>());
            HeldItems items = CameraAssets.AddItems(model.transform);
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = BuildController();
            animator.applyRootMotion = false;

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
            Fields.Set(photographer, "clothesPaint", CameraAssets.Load<Material>(CameraAssets.ClothesMaterial));

            root.AddComponent<PhotographerMovement>();
            var art = CameraAssets.Load<CameraArt>(CameraAssets.ArtPath);
            var hand = root.AddComponent<PhotoHand>();
            Fields.Set(hand, "art", art);
            Fields.Set(hand, "droppedPhoto", CameraAssets.Load<GameObject>(CameraAssets.DroppedPath).GetComponent<NetworkObject>());
            var cameraInHand = root.AddComponent<CameraInHand>();
            Fields.Set(cameraInHand, "art", art);
            Fields.Set(cameraInHand, "rules", CameraAssets.Load<PhotoRules>(CameraAssets.RulesPath));
            Fields.Set(root.AddComponent<DistractionHand>(), "prefab",
                CameraAssets.Load<GameObject>(DistractionAssets.PrefabPath).GetComponent<Distraction>());
            root.AddComponent<Film>();
            root.AddComponent<CameraDamage>();
            root.AddComponent<CameraFlash>();
            Fields.Set(root.AddComponent<VanStop>(), "art", art);
            Fields.Set(root.AddComponent<StunPictures>(), "art", art);
            root.AddComponent<PhotographerView>();
            root.AddComponent<PhotographerVoice>();
            root.AddComponent<PhotographerFace>();
            var body = root.AddComponent<PhotographerBody>();
            Fields.Set(body, "animator", animator);
            Fields.Set(body, "items", items);
            Fields.Set(body, "walkClipSpeed", SpeedOf("walking", animator));
            Fields.Set(body, "runClipSpeed", SpeedOf("run", animator));
            Fields.Set(root.AddComponent<PhotographerLook>(), "items", items);
            Fields.Set(root.AddComponent<FirstPersonView>(), "itemsPrefab",
                CameraAssets.Load<GameObject>(CameraAssets.HeldItemsPath).GetComponent<HeldItems>());
            Fields.Set(root.AddComponent<HeldDistraction>(), "art", CameraAssets.Load<DistractionArt>(DistractionAssets.ArtPath));
            SetLayer(root, Layers.Photographer);

            PrefabUtility.SaveAsPrefabAsset(root, Path);
            Object.DestroyImmediate(root);
        }

        /// <summary>Returns the body of every level.</summary>
        static Object[] SetLevels(LODGroup group)
        {
            LOD[] levels = group.GetLODs();
            if (levels.Length != LevelHeights.Length)
            {
                throw new InvalidDataException("The Adventurer has " + levels.Length + " levels of detail. Run ArtSource/Adventurer/levels.py");
            }

            for (int i = 0; i < levels.Length; i++)
            {
                levels[i].screenRelativeTransitionHeight = LevelHeights[i];
            }

            group.SetLODs(levels);
            return levels.SelectMany(level => level.renderers).ToArray<Object>();
        }

        /// <summary>
        /// Standing, walking and running, by Pace: 0, 1 and 2. Rate makes the legs go as fast as the ground, or backwards.
        /// </summary>
        static AnimatorController BuildController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller != null)
            {
                return controller;
            }

            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Pace", AnimatorControllerParameterType.Float);
            controller.AddParameter("Rate", AnimatorControllerParameterType.Float);
            AnimatorState moving = controller.CreateBlendTreeInController("Moving", out BlendTree tree);
            moving.speedParameterActive = true;
            moving.speedParameter = "Rate";
            tree.blendParameter = "Pace";
            tree.useAutomaticThresholds = false;
            tree.AddChild(BigFootCharacter.LoadClip(Clips + "breathing.fbx"), 0f);
            tree.AddChild(BigFootCharacter.LoadClip(Clips + "walking.fbx"), 1f);
            tree.AddChild(BigFootCharacter.LoadClip(Clips + "run.fbx"), 2f);
            return controller;
        }

        /// <summary>How fast a clip would move someone of this size, in meters per second.</summary>
        static float SpeedOf(string clip, Animator animator)
        {
            Vector3 speed = BigFootCharacter.LoadClip(Clips + clip + ".fbx").averageSpeed;
            float meters = new Vector2(speed.x, speed.z).magnitude * animator.humanScale;
            if (meters < 0.3f)
            {
                throw new InvalidDataException(clip + ".fbx walks in place, so its speed is unknown: " + meters);
            }

            Debug.Log(clip + " moves at " + meters + " m/s");
            return meters;
        }

        static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform one in root.GetComponentsInChildren<Transform>())
            {
                one.gameObject.layer = layer;
            }
        }
    }
}
