using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public class DogModelTests
    {
        GameObject model;
        LOD[] levels;

        [SetUp]
        public void Load()
        {
            model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Meshes/Characters/dog.blend");
            levels = model.GetComponent<LODGroup>().GetLODs();
        }

        [Test]
        public void HasFiveLevelsOfDetailAndTheFarthestIsTiny()
        {
            Assert.AreEqual(5, levels.Length);
            int[] triangles = levels.Select(level => Mesh(level).triangles.Length / 3).ToArray();
            string all = string.Join(", ", triangles);
            Assert.LessOrEqual(triangles[0], 15000, all);
            Assert.LessOrEqual(triangles[4], 200, all);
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
            Bounds dog = Mesh(levels[0]).bounds;
            Assert.AreEqual(0f, dog.min.y, 0.01f, "paws on the ground");
            Assert.AreEqual(0.54f, dog.max.y, 0.02f, "height");
            // The nose reaches further from the middle than the hind legs.
            Assert.Greater(dog.max.z, -dog.min.z + 0.05f, "nose in front");
        }

        static Mesh Mesh(LOD level) => level.renderers.Single().GetComponent<MeshFilter>().sharedMesh;
    }
}
