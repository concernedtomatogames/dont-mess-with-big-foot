using UnityEngine;

namespace DontMess
{
    public static class ScreenPicture
    {
        /// <summary>What is on screen, scaled down if it is wider. Call it at the end of a frame, and destroy it after use.</summary>
        public static Texture2D Take(int maxWidth)
        {
            Texture2D screen = ScreenCapture.CaptureScreenshotAsTexture();
            int width = Mathf.Min(screen.width, maxWidth);
            int height = Mathf.RoundToInt((float)screen.height * width / screen.width);
            // The capture holds screen colors but may not say so. Converting them again would wash out the image.
            RenderTextureReadWrite colors = screen.isDataSRGB ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, colors);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(screen, target);
            RenderTexture.active = target;
            // No alpha: the screen's alpha is leftover data and would make parts of the image see-through.
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(screen);
            return picture;
        }
    }
}
