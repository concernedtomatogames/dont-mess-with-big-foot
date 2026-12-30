using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess.Editor
{
    /// <summary>
    /// Takes a picture of every tree model from eight sides, for the trees that are too far away for a model. One image has
    /// the colors, with white leaves so each tree can give them its own, and the other the normals and where the leaves are.
    /// </summary>
    public static class TreeImages
    {
        public const int Sides = 8;
        const int Size = 256;

        /// <summary>A little below the ground, for the roots.</summary>
        public const float Bottom = -0.25f;

        public static string ColorPath => ForestMaterials.Textures + "Autumn_TreeImages.png";
        public static string NormalPath => ForestMaterials.Textures + "Autumn_TreeImages_Mask.png";

        /// <summary>The side of the square that fits a tree from any direction, with some room around it.</summary>
        public static float SizeOf(Mesh mesh)
        {
            float wide = mesh.vertices.Max(corner => new Vector2(corner.x, corner.z).magnitude) * 2f;
            return Mathf.Max(wide, mesh.bounds.max.y - Bottom) * 1.06f;
        }

        /// <summary>The first row of the image, at the bottom, has the first model.</summary>
        public static void Bake(GameObject[] models)
        {
            Save(models, ColorPath, false);
            Save(models, NormalPath, true);
        }

        static void Save(GameObject[] models, string path, bool normals)
        {
            var shape = new RenderTextureDescriptor(Sides * Size, models.Length * Size, RenderTextureFormat.ARGB32, 24)
            {
                msaaSamples = 8, sRGB = !normals,
            };
            var target = new RenderTexture(shape);
            var material = new Material(Shader.Find("Hidden/Dont Mess/Tree Image Bake"));
            var commands = new CommandBuffer();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.clear);
            for (int row = 0; row < models.Length; row++)
            {
                MeshFilter best = models[row].GetComponentsInChildren<MeshFilter>()[0];
                Material[] parts = best.GetComponent<Renderer>().sharedMaterials;
                for (int side = 0; side < Sides; side++)
                {
                    float angle = side * 2f * Mathf.PI / Sides;
                    var outwards = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    commands.SetViewport(new Rect(side * Size, row * Size, Size, Size));
                    for (int part = 0; part < parts.Length; part++)
                    {
                        bool leaves = parts[part].name.StartsWith("Autumn_Leaves");
                        var block = new MaterialPropertyBlock();
                        block.SetVector("_ImageOut", outwards);
                        block.SetVector("_ImageRight", new Vector3(-outwards.z, 0f, outwards.x));
                        block.SetVector("_ImageFrame", new Vector4(SizeOf(best.sharedMesh), Bottom));
                        block.SetFloat("_ImageLeaves", leaves ? 1f : 0f);
                        block.SetFloat("_ImageNormals", normals ? 1f : 0f);
                        block.SetTexture("_BaseMap", ForestMaterials.Texture(leaves ? "LeafShade" : "Bark"));
                        commands.DrawMesh(best.sharedMesh, Matrix4x4.identity, material, part, 0, block);
                    }
                }
            }

            Graphics.ExecuteCommandBuffer(commands);
            var flat = RenderTexture.GetTemporary(shape.width, shape.height, 0, RenderTextureFormat.ARGB32,
                normals ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            Graphics.Blit(target, flat);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = flat;
            var image = new Texture2D(shape.width, shape.height, TextureFormat.RGBA32, false, normals);
            image.ReadPixels(new Rect(0, 0, shape.width, shape.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(flat);

            // The edges are mixed with the empty background. Take that out, or every tree gets a dark outline.
            Color[] pixels = image.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color pixel = pixels[i];
                if (pixel.a > 0f)
                {
                    Color clean = (normals ? pixel : pixel.linear) / pixel.a;
                    clean = normals ? clean : clean.gamma;
                    pixels[i] = new Color(Mathf.Clamp01(clean.r), Mathf.Clamp01(clean.g), Mathf.Clamp01(clean.b), pixel.a);
                }
            }

            image.SetPixels(pixels);
            byte[] file = image.EncodeToPNG();
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(material);
            target.Release();
            commands.Release();
            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(file))
            {
                File.WriteAllBytes(path, file);
                AssetDatabase.ImportAsset(path);
            }
        }
    }
}
