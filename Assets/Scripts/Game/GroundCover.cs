using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// Draws the grass and the fallen leaves near the camera. There are too many for a GameObject each. How far they reach
    /// depends on the quality level, and they thin out before that so nobody sees where they end.
    /// </summary>
    [ExecuteAlways]
    public sealed class GroundCover : MonoBehaviour
    {
        const float CellSize = 8f;
        /// <summary>For a level-of-detail bias of 1. Ultra has 2.</summary>
        const float Reach = 19f;
        /// <summary>The most that Unity draws at once.</summary>
        const int MostInACell = 1023;

        [SerializeField] GroundCoverPlaces places;

        readonly List<Cell> cells = new();

        sealed class Cell
        {
            public GroundCoverPlaces.Kind Kind;
            public Bounds Bounds;
            public Matrix4x4[] Matrices;
        }

        void OnEnable()
        {
            cells.Clear();
            if (places == null)
            {
                return;
            }

            foreach (GroundCoverPlaces.Kind kind in places.kinds)
            {
                Divide(kind);
            }
        }

        void Divide(GroundCoverPlaces.Kind kind)
        {
            var groups = new Dictionary<Vector2Int, List<Matrix4x4>>();
            for (int i = 0; i < kind.places.Length; i++)
            {
                Vector4 at = kind.places[i];
                var key = new Vector2Int(Mathf.FloorToInt(at.x / CellSize), Mathf.FloorToInt(at.z / CellSize));
                if (!groups.TryGetValue(key, out List<Matrix4x4> group))
                {
                    groups[key] = group = new List<Matrix4x4>();
                }

                if (group.Count < MostInACell)
                {
                    group.Add(kind.Matrix(i));
                }
            }

            foreach (List<Matrix4x4> group in groups.Values)
            {
                var bounds = new Bounds(group[0].GetPosition(), Vector3.zero);
                foreach (Matrix4x4 one in group)
                {
                    bounds.Encapsulate(one.GetPosition());
                }

                bounds.Expand(1.5f);
                cells.Add(new Cell { Kind = kind, Bounds = bounds, Matrices = group.ToArray() });
            }
        }

        void LateUpdate()
        {
            Camera view = Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
            {
                view = UnityEditor.SceneView.lastActiveSceneView.camera;
            }
#endif
            if (view != null)
            {
                Draw(view.transform.position);
            }
        }

        /// <summary>Unity leaves out the cells that the camera doesn't look at.</summary>
        public void Draw(Vector3 around)
        {
            float reach = Reach * QualitySettings.lodBias;
            foreach (Cell cell in cells)
            {
                float distance = Mathf.Sqrt(cell.Bounds.SqrDistance(around));
                // The places are in random order, so the first ones are spread over the whole cell.
                int count = (int)(cell.Matrices.Length * Mathf.InverseLerp(reach, reach * 0.45f, distance));
                if (count == 0)
                {
                    continue;
                }

                var parameters = new RenderParams(cell.Kind.material)
                {
                    worldBounds = cell.Bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    lightProbeUsage = LightProbeUsage.Off,
                };
                Graphics.RenderMeshInstanced(parameters, cell.Kind.mesh, 0, cell.Matrices, count);
            }
        }
    }
}
