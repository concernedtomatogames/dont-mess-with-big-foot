using System;
using System.IO;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// The colors of the forest, from ArtSource/Forest/palette.json, which also colors the models and the textures.
    /// </summary>
    [Serializable]
    public sealed class ForestPalette
    {
        const string Path = "ArtSource/Forest/palette.json";

        /// <summary>From west to east.</summary>
        public string[] trees;
        public string cream;
        public string tan;
        public string cap;
        public string yogurt;
        public string grass;
        public string grassLight;
        public string rock;
        public string stone;
        public string snow;
        public string waterShallow;
        public string water;
        public string waterDeep;
        public string foam;
        public string skyTop;
        public string horizon;
        public string sun;
        public string shade;

        public static ForestPalette Load() => JsonUtility.FromJson<ForestPalette>(File.ReadAllText(Path));

        public static Color Parse(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color color)
            ? color
            : throw new FormatException("Not a color: " + hex);
    }
}
