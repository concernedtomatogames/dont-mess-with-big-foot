using UnityEngine;

namespace DontMess
{
    /// <summary>The texture of a character with their clothes in another color.</summary>
    public static class ClothesPaint
    {
        const int Size = 1024;

        static readonly int Color = Shader.PropertyToID("_Color");

        /// <summary>Whoever asks for it has to release it.</summary>
        public static RenderTexture Empty(string name) => new(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = name,
            useMipMap = true,
            autoGenerateMips = true,
            filterMode = FilterMode.Trilinear,
        };

        /// <param name="paint">The one of the character. It knows their texture and where their clothes are.</param>
        public static void Paint(Material paint, Color color, RenderTexture onto)
        {
            paint.SetColor(Color, color);
            Graphics.Blit(paint.mainTexture, onto, paint);
        }
    }
}
