using System;
using UnityEngine;

namespace DontMess
{
    /// <summary>Every tree that can be seen from far away. Made by the forest builder in the editor.</summary>
    public sealed class FarTreePlaces : ScriptableObject
    {
        public Material material;

        /// <summary>The side of the square image of each model, in meters.</summary>
        public float[] imageSizes = Array.Empty<float>();

        /// <summary>What Unity takes as the size of each model when it chooses its level of detail.</summary>
        public float[] modelSizes = Array.Empty<float>();

        /// <summary>The colors of the leaves, from west to east.</summary>
        public Color[] colors = Array.Empty<Color>();

        public Tree[] trees = Array.Empty<Tree>();

        [Serializable]
        public struct Tree
        {
            public Vector3 at;

            /// <summary>In degrees.</summary>
            public float turn;
            public float width;
            public float height;
            public int model;
            public int color;

            /// <summary>False if nobody can get close to it. Then it is always an image.</summary>
            public bool hasModel;
        }
    }
}
