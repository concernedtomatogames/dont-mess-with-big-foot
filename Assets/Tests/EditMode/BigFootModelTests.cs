using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public class BigFootModelTests
    {
        const int MostTriangles = 20000;

        GameObject prefab;
        LOD[] levels;

        [SetUp]
        public void Load()
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath);
            levels = prefab.GetComponent<LODGroup>().GetLODs();
        }

        [Test]
        public void EachLevelOfDetailHasLessThanHalfOfTheOneBefore()
        {
            Assert.AreEqual(4, levels.Length);
            int[] triangles = levels.Select(level => Triangles(Body(level))).ToArray();
            string all = string.Join(", ", triangles);
            Assert.LessOrEqual(triangles[0], MostTriangles, all);
            for (int i = 1; i < triangles.Length; i++)
            {
                Assert.Less(triangles[i], triangles[i - 1] / 2, all);
            }
        }

        [Test]
        public void EveryLevelIsVisibleAndUsesTheSameMaterialAndSkeleton()
        {
            SkinnedMeshRenderer best = Body(levels[0]);
            foreach (LOD level in levels)
            {
                SkinnedMeshRenderer body = Body(level);
                Assert.IsTrue(body.enabled && body.gameObject.activeSelf, body.name);
                Assert.AreEqual(1, body.sharedMaterials.Length, body.name);
                Assert.AreEqual("BigFoot", body.sharedMaterial.name, body.name);
                Assert.AreSame(best.sharedMaterial, body.sharedMaterial, body.name);
                Assert.IsTrue(AssetDatabase.GetAssetPath(body.sharedMaterial).EndsWith(".mat"), body.name);
                CollectionAssert.IsSubsetOf(body.bones, prefab.GetComponentsInChildren<Transform>(), body.name);
            }
        }

        [Test]
        public void StandsOnTheGroundLooksForwardAndIsThreeMetersTall()
        {
            var instance = Object.Instantiate(prefab);
            try
            {
                foreach (SkinnedMeshRenderer body in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = new Mesh();
                    body.BakeMesh(mesh, true);
                    Vector3[] points = mesh.vertices.Select(body.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
                    Assert.AreEqual(0f, points.Min(p => p.y), 0.05f, body.name + " feet");
                    Assert.AreEqual(3.05f, points.Max(p => p.y), 0.12f, body.name + " height");
                    // His mouth reaches further forward than his hair reaches back.
                    Vector3[] head = points.Where(p => p.y > 2.25f && Mathf.Abs(p.x) < 0.3f).ToArray();
                    Assert.Greater(head.Max(p => p.z), -head.Min(p => p.z) + 0.05f, body.name + " direction");
                    Object.DestroyImmediate(mesh);
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static SkinnedMeshRenderer Body(LOD level) => (SkinnedMeshRenderer)level.renderers.Single();

        static int Triangles(SkinnedMeshRenderer body) => body.sharedMesh.triangles.Length / 3;
    }
}
