using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    /// <summary>
    /// No part of a model is inside out, such as a tap you can see into. It has the same rule as
    /// ArtSource/Props/fix_inside_out.py, which also turns them around.
    /// </summary>
    public class InsideOutTests
    {
        // Of the space a part encloses, compared with its surface. A ball has 0.094, and a flat panel 0.
        const float ClosedLimit = -0.001f;
        // An open part can bend inwards and be right, like a scrap of moss or bark.
        const float OpenLimit = -0.045f;
        const int FewestTriangles = 12;

        // The gray-box photographer is only the puppet that the clips are made with. The ground is one open sheet.
        static readonly string[] Left = { "Photographer.blend", "Ground.blend" };

        static IEnumerable<string> Models() => AssetDatabase.FindAssets("t:Model", new[] { "Assets/Meshes" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => path.EndsWith(".blend") && !Left.Contains(System.IO.Path.GetFileName(path)));

        [TestCaseSource(nameof(Models))]
        public void NoPartIsInsideOut(string path)
        {
            foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
            {
                List<string> wrong = InsideOut(mesh.vertices, mesh.triangles);
                Assert.IsEmpty(wrong, mesh.name + ": " + string.Join(", ", wrong.Take(5)));
            }
        }

        [Test]
        public void ABoxTurnedInsideOutIsNoticed()
        {
            Vector3[] corners = Enumerable.Range(0, 8).Select(i => new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1)).ToArray();
            int[] box = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
            Assert.IsEmpty(InsideOut(corners, box));
            Assert.AreEqual(1, InsideOut(corners, box.Reverse().ToArray()).Count);
        }

        static List<string> InsideOut(Vector3[] corners, int[] triangles)
        {
            // Hard edges have corners of their own, so those in the same place count as one.
            var places = new Dictionary<Vector3Int, int>();
            int[] at = corners.Select(corner =>
            {
                Vector3Int key = Vector3Int.RoundToInt(corner * 10000f);
                return places.TryGetValue(key, out int place) ? place : places[key] = places.Count;
            }).ToArray();

            int[] parent = Enumerable.Range(0, places.Count).ToArray();
            int Root(int one)
            {
                while (parent[one] != one)
                {
                    one = parent[one] = parent[parent[one]];
                }

                return one;
            }

            for (int i = 0; i < triangles.Length; i += 3)
            {
                parent[Root(at[triangles[i + 1]])] = Root(at[triangles[i]]);
                parent[Root(at[triangles[i + 2]])] = Root(at[triangles[i]]);
            }

            var wrong = new List<string>();
            foreach (IGrouping<int, int> part in Enumerable.Range(0, triangles.Length / 3).GroupBy(i => Root(at[triangles[3 * i]])))
            {
                int[] all = part.ToArray();
                if (all.Length < FewestTriangles)
                {
                    continue;
                }

                Vector3 middle = Vector3.zero;
                foreach (int i in all)
                {
                    middle += (corners[triangles[3 * i]] + corners[triangles[3 * i + 1]] + corners[triangles[3 * i + 2]]) / (3f * all.Length);
                }

                float space = 0f;
                float surface = 0f;
                var edges = new Dictionary<(int, int), int>();
                foreach (int i in all)
                {
                    (int a, int b, int c) = (triangles[3 * i], triangles[3 * i + 1], triangles[3 * i + 2]);
                    Vector3 across = Vector3.Cross(corners[b] - corners[a], corners[c] - corners[a]);
                    space += Vector3.Dot(corners[a] - middle, across) / 6f;
                    surface += across.magnitude / 2f;
                    foreach ((int from, int to) in new[] { (at[a], at[b]), (at[b], at[c]), (at[c], at[a]) })
                    {
                        if (from != to)
                        {
                            (int, int) edge = (Mathf.Min(from, to), Mathf.Max(from, to));
                            edges[edge] = edges.GetValueOrDefault(edge) + 1;
                        }
                    }
                }

                float fullness = surface > 1e-7f ? space / Mathf.Pow(surface, 1.5f) : 0f;
                if (fullness < (edges.Values.All(count => count % 2 == 0) ? ClosedLimit : OpenLimit))
                {
                    wrong.Add($"{all.Length} triangles around {middle} ({fullness:0.000})");
                }
            }

            return wrong;
        }
    }
}
