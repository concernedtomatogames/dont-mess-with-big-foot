using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    /// <summary>The rules for 3D objects in CLAUDE.md.</summary>
    public class BlendModelTests
    {
        static IEnumerable<string> Models() => AssetDatabase.FindAssets("t:Model", new[] { "Assets/Meshes" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.EndsWith(".blend"));

        [TestCaseSource(nameof(Models))]
        public void IsASingleMeshAtItsRealSize(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Renderer[] parts = model.GetComponentsInChildren<Renderer>();

            if (parts.Length == 0)
            {
                Assert.Ignore("Nothing in it yet");
            }

            // Levels of detail are the same object again, called Name_LOD0, Name_LOD1 and so on. Unity cuts the ground into
            // chunks called Ground_X_Z. Clothes are the same thing once for each character, like Scarf_Explorer.
            string people = string.Join("|", System.Enum.GetNames(typeof(CharacterKind)));
            string[] names = parts.Select(one => Regex.Replace(one.name, $@"(_LOD\d|_-?\d+_-?\d+|_({people}))$", "")).Distinct().ToArray();
            Assert.AreEqual(1, names.Length, string.Join(", ", names));
            Assert.Less(Vector3.Distance(parts[0].transform.lossyScale, Vector3.one), 0.001f, "scale");
            // A skinned mesh follows its bones, so its own rotation means nothing.
            if (parts[0] is SkinnedMeshRenderer)
            {
                return;
            }

            Assert.Less(Quaternion.Angle(parts[0].transform.rotation, Quaternion.identity), 0.1f, "rotation");
        }

        [Test]
        public void TheVanStandsOnTheGroundAndLooksForward()
        {
            Bounds van = Bounds("Assets/Meshes/Van.blend", null);
            Assert.AreEqual(0f, van.min.y, 0.03f, "wheels on the ground");
            Assert.AreEqual(5.7f, van.size.z, 0.1f, "length");
            // The hood is lower than the box behind it.
            var part = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Meshes/Van.blend").GetComponentInChildren<SkinnedMeshRenderer>();
            Vector3[] corners = part.sharedMesh.vertices.Select(part.transform.TransformPoint).ToArray();
            float Top(float from, float to) => corners.Where(one => one.z > from && one.z < to).Max(one => one.y);
            Assert.Less(Top(van.max.z - 0.5f, van.max.z), Top(van.min.z, van.min.z + 0.5f) - 0.5f, "its nose in front");
        }

        [Test]
        public void ThePhotographerStandsOnTheGroundAndLooksForward()
        {
            const string path = "Assets/Meshes/Characters/Photographer/Photographer.blend";
            Bounds all = Bounds(path, null);
            Assert.AreEqual(0f, all.min.y, 0.03f, "feet on the ground");
            Assert.AreEqual(1.75f, all.max.y, 0.05f, "height");
            Assert.Greater(Bounds(path, "Skin").max.z, 0.3f, "hands in front");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<SkinnedMeshRenderer>(), "skeleton");
        }

        static Bounds Bounds(string path, string material)
        {
            var part = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<Renderer>();
            Mesh mesh = part is SkinnedMeshRenderer skinned ? skinned.sharedMesh : part.GetComponent<MeshFilter>().sharedMesh;
            if (material == null)
            {
                return InModel(part, mesh.bounds);
            }

            int index = System.Array.FindIndex(part.sharedMaterials, one => one.name == material);
            Assert.GreaterOrEqual(index, 0, "material " + material);
            return InModel(part, mesh.GetSubMesh(index).bounds);
        }

        static Bounds InModel(Renderer part, Bounds local) =>
            GeometryUtility.CalculateBounds(new[] { local.min, local.max }, part.transform.localToWorldMatrix);
    }
}
