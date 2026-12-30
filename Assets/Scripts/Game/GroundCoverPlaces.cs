using System;
using UnityEngine;

namespace DontMess
{
    /// <summary>Where every tuft of grass and every fallen leaf is. Made by the forest builder in the editor.</summary>
    public sealed class GroundCoverPlaces : ScriptableObject
    {
        public Kind[] kinds = Array.Empty<Kind>();

        [Serializable]
        public sealed class Kind
        {
            public Mesh mesh;
            public Material material;
            public float smallest = 1f;
            public float largest = 1f;

            /// <summary>The position, and in w a number from 0 to 1 that decides its turn and its size.</summary>
            public Vector4[] places = Array.Empty<Vector4>();

            public Matrix4x4 Matrix(int index)
            {
                Vector4 place = places[index];
                float size = Mathf.Lerp(smallest, largest, Mathf.Repeat(place.w * 97f, 1f));
                return Matrix4x4.TRS(place, Quaternion.Euler(0f, place.w * 360f, 0f), Vector3.one * size);
            }
        }
    }
}
