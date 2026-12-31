using UnityEditor;

namespace DontMess.Editor
{
    /// <summary>Imports everything in Assets/Interface as sprites that keep their soft edges.</summary>
    public sealed class InterfaceImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Interface/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            // The stars and the digits are also printed on the photos, much smaller.
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = UnityEngine.SpriteMeshType.FullRect;
            if (assetPath.EndsWith("/Strip.png"))
            {
                // Only the middle stretches, not its torn ends.
                settings.spriteBorder = new UnityEngine.Vector4(60f, 30f, 60f, 30f);
            }
            else if (assetPath.EndsWith("/Page.png"))
            {
                settings.spriteBorder = new UnityEngine.Vector4(80f, 80f, 80f, 80f);
            }

            importer.SetTextureSettings(settings);
        }
    }
}
