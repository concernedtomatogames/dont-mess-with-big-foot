using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>Tells a real photo from an empty image.</summary>
    public static class PictureCheck
    {
        /// <summary>If the image has both light and dark parts.</summary>
        public static bool ShowsSomething(byte[] file)
        {
            var image = new Texture2D(2, 2);
            image.LoadImage(file);
            float low = 1f;
            float high = 0f;
            foreach (Color32 pixel in image.GetPixels32())
            {
                float light = ((Color)pixel).grayscale;
                low = Mathf.Min(low, light);
                high = Mathf.Max(high, light);
            }

            Object.Destroy(image);
            return high - low > 0.25f;
        }
    }
}
