using UnityEngine;

namespace DontMess
{
    /// <summary>The square of the screen that ends up in the photo.</summary>
    public static class PhotoFrame
    {
        /// <summary>Its side, as a share of the screen's height.</summary>
        public const float Side = 0.86f;

        /// <summary>From a point of the view, where (0, 0) is the bottom left corner of the screen, to one of the photo.</summary>
        public static Vector2 FromViewport(Vector2 point, float aspect) =>
            new(0.5f + (point.x - 0.5f) * aspect / Side, 0.5f + (point.y - 0.5f) / Side);

        /// <summary>The part of the screen's image to copy: its size in xy and its corner in zw.</summary>
        public static Vector4 ScaleAndOffset(float aspect)
        {
            float width = Side / aspect;
            return new Vector4(width, Side, (1f - width) / 2f, (1f - Side) / 2f);
        }

        public static bool Contains(Vector2 point) => point.x is >= 0f and <= 1f && point.y is >= 0f and <= 1f;
    }
}
