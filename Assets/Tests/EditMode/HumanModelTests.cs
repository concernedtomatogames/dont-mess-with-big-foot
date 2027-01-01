using System.Collections.Generic;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    /// <summary>Every human character has the skeleton of the body template, so they can share animations and clothes.</summary>
    public class HumanModelTests
    {
        const string Folder = "Assets/Meshes/Characters/Photographer/";
        const string Template = Folder + "BodyTemplate.blend";
        const string Skeleton = "HumanSkeleton";
        const int MostTriangles = 15000;

        static readonly (HumanBodyBones Bone, string Name)[] Bones =
        {
            (HumanBodyBones.Hips, "Hips"), (HumanBodyBones.Spine, "Spine"), (HumanBodyBones.Chest, "Spine1"),
            (HumanBodyBones.UpperChest, "Spine2"), (HumanBodyBones.Neck, "Neck"), (HumanBodyBones.Head, "Head"),
            (HumanBodyBones.LeftEye, "LeftEye"), (HumanBodyBones.LeftShoulder, "LeftShoulder"),
            (HumanBodyBones.LeftUpperArm, "LeftArm"), (HumanBodyBones.LeftLowerArm, "LeftForeArm"),
            (HumanBodyBones.LeftHand, "LeftHand"), (HumanBodyBones.LeftUpperLeg, "LeftUpLeg"),
            (HumanBodyBones.LeftLowerLeg, "LeftLeg"), (HumanBodyBones.LeftFoot, "LeftFoot"),
            (HumanBodyBones.LeftToes, "LeftToeBase"),
            (HumanBodyBones.LeftThumbProximal, "LeftHandThumb1"), (HumanBodyBones.LeftThumbIntermediate, "LeftHandThumb2"),
            (HumanBodyBones.LeftIndexProximal, "LeftHandIndex1"), (HumanBodyBones.LeftIndexIntermediate, "LeftHandIndex2"),
            (HumanBodyBones.LeftMiddleProximal, "LeftHandMiddle1"), (HumanBodyBones.LeftMiddleIntermediate, "LeftHandMiddle2"),
            (HumanBodyBones.LeftRingProximal, "LeftHandRing1"), (HumanBodyBones.LeftRingIntermediate, "LeftHandRing2"),
        };

        GameObject instance;

        static IEnumerable<string> Characters() => AssetDatabase.FindAssets("t:Model", new[] { "Assets/Meshes/Characters" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.EndsWith(".blend") && !BlendImport.Outfits.Contains(path) && Load(path).transform.Find(Skeleton) != null);

        [TearDown]
        public void Clean()
        {
            if (instance != null)
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TheTemplatesAndThePeopleHaveTheSkeleton()
        {
            CollectionAssert.IsSubsetOf(new[] { Template, Folder + "BodyTemplateFemale.blend", Folder + "Adventurer.blend", Folder + "Birdwatcher.blend", Folder + "DiscoChampion.blend", Folder + "Explorer.blend", Folder + "Painter.blend", Folder + "Rocker.blend" }, Characters().ToArray());
        }

        [TestCaseSource(nameof(Characters))]
        public void EveryBoneIsInItsPlaceInTheHumanoid(string path)
        {
            instance = Object.Instantiate(Load(path));
            var animator = instance.GetComponent<Animator>();
            Assert.IsTrue(animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman, "humanoid");
            foreach ((HumanBodyBones bone, string name) in Bones)
            {
                Assert.AreEqual(name, NameOf(animator, bone));
                if (name.StartsWith("Left"))
                {
                    var right = System.Enum.Parse<HumanBodyBones>(bone.ToString().Replace("Left", "Right"));
                    Assert.AreEqual(name.Replace("Left", "Right"), NameOf(animator, right));
                }
            }
        }

        [TestCaseSource(nameof(Characters))]
        public void HasTheSkeletonOfTheTemplate(string path)
        {
            Transform[] expected = SkeletonOf(Template);
            Transform[] actual = SkeletonOf(path);
            CollectionAssert.AreEqual(expected.Select(one => one.name), actual.Select(one => one.name));
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Less(Vector3.Distance(expected[i].position, actual[i].position), 0.0005f, expected[i].name + " position");
                Assert.Less(Quaternion.Angle(expected[i].rotation, actual[i].rotation), 0.1f, expected[i].name + " rotation");
            }
        }

        [TestCaseSource(nameof(Characters))]
        public void IsOneMeshWithItsFaceAndFewTriangles(string path)
        {
            // One for each level of detail, or only one.
            SkinnedMeshRenderer[] levels = Load(path).GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.Less(levels[0].sharedMesh.triangles.Length / 3, MostTriangles);
            foreach (SkinnedMeshRenderer body in levels)
            {
                string[] face = Enumerable.Range(0, body.sharedMesh.blendShapeCount).Select(body.sharedMesh.GetBlendShapeName).ToArray();
                // Hair that no hat fits over has one more.
                CollectionAssert.AreEquivalent(new[] { "Blink_L", "Blink_R", "MouthClosed", "Fear", "Calm" }, face.Where(one => one != FigureFace.UnderHatName), body.name);
            }
        }

        [TestCase("Adventurer")]
        [TestCase("Birdwatcher")]
        [TestCase("DiscoChampion")]
        [TestCase("Explorer")]
        [TestCase("Painter")]
        [TestCase("Rocker")]
        public void GetsSimplerFarAway(string character)
        {
            LOD[] levels = Load(Folder + character + ".blend").GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(4, levels.Length);
            Mesh[] meshes = levels.Select(level => ((SkinnedMeshRenderer)level.renderers.Single()).sharedMesh).ToArray();
            for (int i = 1; i < meshes.Length; i++)
            {
                Assert.Less(meshes[i].triangles.Length, meshes[i - 1].triangles.Length * 0.5f, meshes[i].name);
                Assert.Less(Vector3.Distance(meshes[i].bounds.size, meshes[0].bounds.size), 0.06f * meshes[0].bounds.size.magnitude, "same size");
            }
        }

        [TestCaseSource(nameof(Characters))]
        public void PlaysAClipMadeForSomeoneElse(string path)
        {
            instance = Object.Instantiate(Load(path));
            var animator = instance.GetComponent<Animator>();
            Transform hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 rest = hand.position;

            Pose(animator, "Assets/Animations/BigFoot/walking.fbx", 0.3f);

            Assert.Greater(Vector3.Distance(rest, hand.position), 0.05f, "the hand moved");
            Assert.Greater(Vector3.Dot(head.position - animator.GetBoneTransform(HumanBodyBones.Hips).position, Vector3.up), 0.5f, "upright");
            float lowest = Mathf.Min(animator.GetBoneTransform(HumanBodyBones.LeftToes).position.y,
                animator.GetBoneTransform(HumanBodyBones.RightToes).position.y);
            Assert.AreEqual(0.02f, lowest, 0.08f, "feet on the ground");
        }

        internal static void Pose(Animator animator, string clipPath, float moment)
        {
            AnimationClip clip = BigFootCharacter.LoadClip(clipPath);
            animator.applyRootMotion = false;
            clip.SampleAnimation(animator.gameObject, clip.length * moment);
        }

        static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        static Transform[] SkeletonOf(string path) => Load(path).transform.Find(Skeleton).GetComponentsInChildren<Transform>();

        static string NameOf(Animator animator, HumanBodyBones bone)
        {
            Transform found = animator.GetBoneTransform(bone);
            return found == null ? "no " + bone : found.name;
        }
    }
}
