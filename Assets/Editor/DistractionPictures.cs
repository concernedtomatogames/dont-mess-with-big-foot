using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Takes a photo of each distraction, for the page where the players pack. "Rebuild Distractions" takes them again, so they
    /// always show the model of the game.
    /// </summary>
    public static class DistractionPictures
    {
        public const string Folder = InterfaceImport.Folder + "Distractions/";
        const int Size = 256;
        const float ViewAngle = 20f;

        // Like the paper, but darker, so that pale things can be seen on it.
        static readonly Color Background = Color.Lerp(CameraInterface.Cream, MenuInterface.Teal, 0.45f);

        public static Sprite Take(DistractionKind kind, GameObject model)
        {
            var studio = new PreviewRenderUtility();
            Texture2D photo;
            try
            {
                GameObject thing = Object.Instantiate(model);
                studio.AddSingleGO(thing);
                Renderer[] parts = thing.GetComponentsInChildren<Renderer>();
                Bounds bounds = parts[0].bounds;
                foreach (Renderer part in parts)
                {
                    bounds.Encapsulate(part.bounds);
                }

                Camera camera = studio.camera;
                camera.fieldOfView = ViewAngle;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Background;
                float far = bounds.extents.magnitude / Mathf.Sin(ViewAngle * 0.5f * Mathf.Deg2Rad);
                camera.nearClipPlane = far * 0.3f;
                camera.farClipPlane = far * 2f;
                // A bit from above and from one side, looking at its front.
                camera.transform.rotation = Quaternion.Euler(14f, 205f, 0f);
                camera.transform.position = bounds.center - camera.transform.forward * far;
                studio.lights[0].intensity = 1.3f;
                studio.lights[0].transform.rotation = Quaternion.Euler(45f, 170f, 0f);
                studio.lights[1].intensity = 0.5f;
                studio.ambientColor = new Color(0.55f, 0.55f, 0.55f);
                studio.BeginStaticPreview(new Rect(0f, 0f, Size, Size));
                studio.Render(true);
                photo = studio.EndStaticPreview();
            }
            finally
            {
                studio.Cleanup();
            }

            string path = Folder + kind + ".png";
            byte[] file = photo.EncodeToPNG();
            Object.DestroyImmediate(photo);
            Directory.CreateDirectory(Folder);
            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(file))
            {
                File.WriteAllBytes(path, file);
                AssetDatabase.ImportAsset(path);
            }

            return CameraAssets.Load<Sprite>(path);
        }
    }
}
