using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The texture of a character with their clothes in another color. Each color is painted once, when somebody first needs it.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ClothesPaint
    {
        const int Size = 1024;

        static readonly int Color = Shader.PropertyToID("_Color");
        static readonly Dictionary<int, RenderTexture> Painted = new();

        public static Texture For(Material paint, int slot, Color color)
        {
            if (Painted.TryGetValue(slot, out RenderTexture texture) && texture != null && texture.IsCreated())
            {
                return texture;
            }

            texture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Clothes " + slot,
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
            };
            paint.SetColor(Color, color);
            Graphics.Blit(paint.mainTexture, texture, paint);
            Painted[slot] = texture;
            return texture;
        }
    }
}
