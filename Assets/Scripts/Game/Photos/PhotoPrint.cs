using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The front of a printed photo, in one texture: paper, picture, stars and points. The picture develops when it arrives.
    /// </summary>
    public sealed class PhotoPrint
    {
        public const int Width = 512;
        public const int Height = 622;
        const float DevelopTime = 1.6f;

        // Where the hole of PrintPaper.png is. See ArtSource/Interface/paint_interface.py.
        const float PixelsPerMillimeter = Width / 88f;
        static readonly Rect Hole = new(5.5f * PixelsPerMillimeter, 7f * PixelsPerMillimeter, 77f * PixelsPerMillimeter, 77f * PixelsPerMillimeter);

        static readonly int Developed = Shader.PropertyToID("_Developed");
        static readonly Color Ink = new Color32(0x3B, 0x2A, 0x20, 0xFF);

        readonly CameraArt art;
        readonly PhotoInfo info;
        Texture picture;
        float developed;
        bool ruined;

        public PhotoPrint(CameraArt art, PhotoInfo info)
        {
            this.art = art;
            this.info = info;
            Texture = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Print",
                useMipMap = true,
                autoGenerateMips = true,
                anisoLevel = 4,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            Paint();
        }

        public RenderTexture Texture { get; }

        /// <summary>The photo without its paper, or null if it hasn't arrived yet.</summary>
        public Texture Picture => picture;

        public bool IsDeveloped => developed >= 1f;

        /// <summary>The print keeps the image and destroys it at the end.</summary>
        public void SetPicture(Texture image)
        {
            if (picture != null)
            {
                Object.Destroy(picture);
            }

            picture = image;
        }

        /// <summary>Leaves the mark of Bigfoot's foot on it, for good.</summary>
        public void Ruin()
        {
            if (!ruined)
            {
                ruined = true;
                Paint();
            }
        }

        /// <summary>Call it once per frame.</summary>
        public void Develop(float deltaTime)
        {
            if (picture == null || IsDeveloped)
            {
                return;
            }

            developed = Mathf.Min(1f, developed + deltaTime / DevelopTime);
            Paint();
        }

        public void Release()
        {
            Texture.Release();
            Object.Destroy(Texture);
            if (picture != null)
            {
                Object.Destroy(picture);
            }
        }

        void Paint()
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = Texture;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Width, Height, 0f);
            GL.Clear(false, true, Color.white);

            art.picture.SetFloat(Developed, picture == null ? 0f : Mathf.SmoothStep(0f, 1f, developed));
            Graphics.DrawTexture(Hole, picture == null ? Texture2D.blackTexture : picture, art.picture, 0);
            Draw(new Rect(0f, 0f, Width, Height), art.paper, new Rect(0f, 0f, 1f, 1f), Color.white);

            // The five stars on the left and the points on the right, under the picture.
            const float star = 50f;
            float middle = (Hole.yMax + Height) / 2f - 6f;
            for (int i = 0; i < 5; i++)
            {
                var place = new Rect(Hole.x - 3f + i * star * 0.94f, middle - star / 2f, star, star);
                Draw(place, i < info.Stars ? art.star : art.starEmpty, new Rect(0f, 0f, 1f, 1f), Color.white);
            }

            const float tall = 84f;
            const float wide = tall * 64f / 96f;
            const float step = wide * 0.72f;
            string points = info.Points.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float x = Hole.xMax - points.Length * step - (wide - step) / 2f + 4f;
            foreach (char digit in points)
            {
                Draw(new Rect(x, middle - tall / 2f, wide, tall), art.digits, new Rect((digit - '0') / 10f, 0f, 0.1f, 1f), Ink);
                x += step;
            }

            if (ruined)
            {
                Draw(new Rect(0f, 0f, Width, Height), art.footprint, new Rect(0f, 0f, 1f, 1f), Color.white);
            }

            GL.PopMatrix();
            RenderTexture.active = before;
        }

        void Draw(Rect place, Texture image, Rect part, Color color) =>
            Graphics.DrawTexture(place, image, part, 0, 0, 0, 0, color, art.ink, 0);
    }
}
