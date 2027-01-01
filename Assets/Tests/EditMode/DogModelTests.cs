using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public class DogModelTests
    {
        const string Path = "Assets/Meshes/Characters/dog.blend";

        GameObject model;
        LOD[] levels;

        [SetUp]
        public void Load()
        {
            model = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            levels = model.GetComponent<LODGroup>().GetLODs();
        }

        [Test]
        public void HasFourLevelsOfDetailAndTheFarthestIsTiny()
        {
            Assert.AreEqual(4, levels.Length);
            int[] triangles = levels.Select(level => Mesh(level).triangles.Length / 3).ToArray();
            string all = string.Join(", ", triangles);
            Assert.LessOrEqual(triangles[0], 3500, all);
            Assert.LessOrEqual(triangles[3], 200, all);
            for (int i = 1; i < levels.Length; i++)
            {
                Assert.Less(triangles[i], triangles[i - 1] / 2, all);
                Assert.Less(levels[i].screenRelativeTransitionHeight, levels[i - 1].screenRelativeTransitionHeight, "level " + i);
            }
        }

        [Test]
        public void EveryLevelIsVisibleWithTheSameMaterialAndSize()
        {
            Bounds best = Mesh(levels[0]).bounds;
            foreach (LOD level in levels)
            {
                Renderer body = level.renderers.Single();
                Assert.IsTrue(body.enabled && body.gameObject.activeSelf, body.name);
                Assert.AreSame(levels[0].renderers[0].sharedMaterial, body.sharedMaterials.Single(), body.name);
                Bounds bounds = Mesh(level).bounds;
                Assert.Less(Vector3.Distance(best.min, bounds.min), 0.05f, body.name);
                Assert.Less(Vector3.Distance(best.max, bounds.max), 0.05f, body.name);
            }
        }

        [Test]
        public void StandsOnTheGroundAndLooksForward()
        {
            // The mesh itself lies on its back, and its object turns it.
            Renderer body = levels[0].renderers.Single();
            Bounds dog = GeometryUtility.CalculateBounds(Mesh(levels[0]).vertices, body.transform.localToWorldMatrix);
            Assert.AreEqual(0f, dog.min.y, 0.01f, "paws on the ground");
            Assert.AreEqual(0.54f, dog.max.y, 0.02f, "height");
            // The nose reaches further from the middle than the hind legs.
            Assert.Greater(dog.max.z, -dog.min.z + 0.05f, "nose in front");
        }

        [Test]
        public void EveryLevelMovesWithTheSameBones()
        {
            string[] first = Bones(levels[0]);
            Assert.That(first, Has.Member("Jaw").And.Member("Tail4").And.Member("FrontPawL").And.Member("BackPawR"));
            foreach (LOD level in levels)
            {
                Assert.AreEqual(first, Bones(level), level.renderers[0].name);
            }

            static string[] Bones(LOD level) => ((SkinnedMeshRenderer)level.renderers.Single()).bones.Select(one => one.name).ToArray();
        }

        [Test]
        public void HasAClipForEverythingItDoes()
        {
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().Where(one => !one.name.StartsWith("__")).ToArray();
            foreach (DogClips.Clip one in DogClips.Load().clips)
            {
                AnimationClip clip = clips.Single(made => made.name == one.name);
                Assert.AreEqual((one.last - one.first) / 30f, clip.length, 0.02f, one.name);
                Assert.AreEqual(one.loops, clip.isLooping, one.name);
            }
        }

        /// <summary>At the speed of each clip, a paw on the ground goes back as fast as the dog goes forward.</summary>
        [TestCase("Trot")]
        [TestCase("Run")]
        public void ItsPawsDoNotSlide(string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().Single(one => one.name == name);
            float speed = DogClips.Load().Of(name).stride / clip.length;
            GameObject dog = Object.Instantiate(model);
            try
            {
                Transform paw = dog.GetComponentsInChildren<Transform>().Single(one => one.name == "FrontPawL");
                const float step = 1f / 60f;
                int held = 0;
                for (float time = 0f; time < clip.length - step; time += step)
                {
                    clip.SampleAnimation(dog, time);
                    Vector3 before = paw.position;
                    clip.SampleAnimation(dog, time + step);
                    // Until its heel goes up, the whole paw is on the ground.
                    if (Mathf.Abs(speed * step + paw.position.z - before.z) < 0.25f * speed * step)
                    {
                        held++;
                    }
                }

                Assert.GreaterOrEqual(held, 4, "frames on the ground");
            }
            finally
            {
                Object.DestroyImmediate(dog);
            }
        }

        static Mesh Mesh(LOD level) => ((SkinnedMeshRenderer)level.renderers.Single()).sharedMesh;
    }
}
