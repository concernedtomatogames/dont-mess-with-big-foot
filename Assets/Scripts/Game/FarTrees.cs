using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// Draws the trees that are too far away for a model as flat images, many at once. The graphics card decides which ones
    /// show and turns them towards the camera, so this has nothing to do for each tree.
    /// </summary>
    [ExecuteAlways]
    public sealed class FarTrees : MonoBehaviour
    {
        const float CellSize = 64f;
        static readonly int ModelReach = Shader.PropertyToID("_TreeModelReach");

        [SerializeField] FarTreePlaces places;

        readonly List<Mesh> cells = new();

        void OnEnable()
        {
            if (places == null)
            {
                return;
            }

            var groups = new Dictionary<Vector2Int, List<FarTreePlaces.Tree>>();
            foreach (FarTreePlaces.Tree tree in places.trees)
            {
                var key = new Vector2Int(Mathf.FloorToInt(tree.at.x / CellSize), Mathf.FloorToInt(tree.at.z / CellSize));
                if (!groups.TryGetValue(key, out List<FarTreePlaces.Tree> group))
                {
                    groups[key] = group = new List<FarTreePlaces.Tree>();
                }

                group.Add(tree);
            }

            foreach (List<FarTreePlaces.Tree> group in groups.Values)
            {
                cells.Add(Images(group));
            }
        }

        void OnDisable()
        {
            foreach (Mesh cell in cells)
            {
                DestroyImmediate(cell);
            }

            cells.Clear();
        }

        /// <summary>Four corners for each tree, all at its foot. ForestTreeImage.shader moves them to their places.</summary>
        Mesh Images(List<FarTreePlaces.Tree> trees)
        {
            var points = new List<Vector3>();
            var corners = new List<Vector2>();
            var shapes = new List<Vector4>();
            var models = new List<Vector2>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var bounds = new Bounds(trees[0].at, Vector3.zero);
            foreach (FarTreePlaces.Tree tree in trees)
            {
                int first = points.Count;
                float size = places.imageSizes[tree.model];
                float model = tree.hasModel ? places.modelSizes[tree.model] * Mathf.Max(tree.width, tree.height) : 0f;
                for (int i = 0; i < 4; i++)
                {
                    points.Add(tree.at);
                    corners.Add(new Vector2(i % 2, i / 2));
                    shapes.Add(new Vector4(size * tree.width, size * tree.height, tree.turn * Mathf.Deg2Rad, tree.model));
                    models.Add(new Vector2(model, 0f));
                    colors.Add(places.colors[tree.color].linear);
                }

                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
                bounds.Encapsulate(new Bounds(tree.at + Vector3.up * (size * 0.6f), Vector3.one * (size * 1.4f)));
            }

            var mesh = new Mesh { name = "Far trees", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(points);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, shapes);
            mesh.SetUVs(2, models);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = bounds;
            return mesh;
        }

        void LateUpdate()
        {
            Shader.SetGlobalFloat(ModelReach, QualitySettings.lodBias);
            foreach (Mesh cell in cells)
            {
                var parameters = new RenderParams(places.material)
                {
                    worldBounds = cell.bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off,
                };
                Graphics.RenderMesh(parameters, cell, 0, Matrix4x4.identity);
            }
        }
    }
}
