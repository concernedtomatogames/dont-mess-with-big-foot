using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// The materials of the forest, shared so that everything with the same look draws together. Leaves are one flat color.
    /// Their only texture makes it darker where little light gets in.
    /// </summary>
    public sealed class ForestMaterials
    {
        public const string Textures = "Assets/Meshes/Environment/AutumnForest-new-meshes/Textures/";
        const string Folder = "Assets/Materials/Forest";

        readonly Dictionary<string, Material> byModelMaterial;

        public ForestPalette Palette { get; } = ForestPalette.Load();

        /// <summary>From west to east.</summary>
        public Material[] Leaves { get; }

        public Material Ground { get; }
        public Material Water { get; }
        public Material River { get; }
        public Material TreeImages { get; }
        public Material Grass { get; }
        public Material TanCap { get; }

        public ForestMaterials()
        {
            Leaves = Palette.trees.Select((color, i) => Shaded("Leaves" + i, color)).ToArray();
            Grass = Plain("Grass", Palette.grass, 0.1f);
            TanCap = Plain("TanCap", Palette.tan, 0.3f);
            Water = BuildWater("Water");
            River = BuildWater("River");
            // It gets dark in a shorter distance, because it is narrower, and it runs to the south.
            River.SetFloat("_DeepAt", 6f);
            River.SetVector("_Flow", new Vector4(0f, -0.9f));
            TreeImages = Get("TreeImages", "Dont Mess/Forest Tree Image");
            Ground = BuildGround();
            byModelMaterial = new Dictionary<string, Material>
            {
                ["Autumn_Bark"] = Textured("Bark", 0.12f),
                ["Autumn_Wood"] = Textured("Wood", 0.15f),
                ["Autumn_StumpRings"] = Textured("StumpRings", 0.15f),
                ["Autumn_Rock"] = Shaded("Rock", Palette.rock),
                ["Autumn_Stone"] = Shaded("Stone", Palette.stone),
                ["Autumn_Cream"] = Plain("Cream", Palette.cream, 0.3f),
                ["Autumn_Cap"] = Plain("Cap", Palette.cap, 0.4f),
                ["Autumn_Grass"] = Grass,
                ["Autumn_Boat"] = Textured("Boat", 0.15f),
                ["Autumn_Yogurt"] = Plain("Yogurt", Palette.yogurt, 0.6f),
                ["Autumn_Berry"] = Glossy(Shaded("Berry", Palette.berry), 0.55f),
                ["Autumn_Honey"] = Plain("Honey", Palette.honey, 0.85f),
                ["Autumn_Hive"] = Shaded("Hive", Palette.straw),
                ["Autumn_Comb"] = Glossy(Shaded("Comb", Palette.comb), 0.4f),
                ["Autumn_Hole"] = Plain("Hole", Palette.barkDark, 0f),
                ["Autumn_Cabin"] = Painted("Cabin", "Cabin"),
                ["Autumn_Furniture"] = Painted("Furniture", "Furniture"),
                ["Autumn_Things"] = Painted("Things", "Things"),
                ["Autumn_Cutout"] = Painted("Cutout", "Cutout"),
                ["Autumn_Van"] = Painted("Van", "Van"),
                ["Autumn_Studio"] = Painted("Studio", "Studio"),
                ["Autumn_Wheelchair"] = Painted("Wheelchair", "Wheelchair"),
                ["Autumn_Clothes"] = Painted("Clothes", "Clothes"),
                ["Autumn_Glasses"] = Glossy(Pictured("Glasses"), 0.8f),
                ["Autumn_Moss"] = Painted("Moss", "Grass"),
                ["Autumn_Glass"] = Get("Glass", "Dont Mess/Painted Glass"),
            };
        }

        /// <summary>
        /// Gives a model the shared materials. The other one is for its leaves, or for the caps of its mushrooms.
        /// A model that already has them keeps them.
        /// </summary>
        public void Dress(GameObject model, Material other = null)
        {
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterials = part.sharedMaterials.Select(one => byModelMaterial.ContainsValue(one) ? one : Shared(one.name, other)).ToArray();
            }
        }

        public Material Shared(string modelMaterial, Material other = null)
        {
            bool changes = modelMaterial == "Autumn_Cap" || modelMaterial.StartsWith("Autumn_Leaves");
            return changes && other != null ? other : byModelMaterial[modelMaterial];
        }

        static Material Shaded(string name, string color)
        {
            Material material = Plain(name, color, 0.1f);
            material.SetTexture("_BaseMap", Texture("LeafShade"));
            return material;
        }

        static Material Pictured(string name)
        {
            Material material = Plain(name, "FFFFFF", 0.1f);
            material.SetTexture("_BaseMap", Texture(name));
            return material;
        }

        static Material Glossy(Material material, float smoothness)
        {
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        static Material Plain(string name, string color, float smoothness)
        {
            Material material = Get(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", ForestPalette.Parse(color));
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            return material;
        }

        static Material Textured(string name, float smoothness)
        {
            Material material = Get(name, "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", Texture(name));
            material.SetTexture("_BumpMap", Texture(name + "_Normal"));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        /// <summary>For models with their shade in the colors of their vertices. See ArtSource/Cabin/kit.py.</summary>
        Material Painted(string name, string texture)
        {
            Material material = Get(name, "Dont Mess/Painted Model");
            material.SetTexture("_BaseMap", Texture(texture));
            material.SetTexture("_BumpMap", Texture(texture + "_Normal"));
            material.EnableKeyword("_NORMALMAP");
            material.SetColor("_SpecColor", ForestPalette.Parse(Palette.tan));
            return material;
        }

        /// <summary>The furniture with a picture on the screen of the TV.</summary>
        public static Material Television()
        {
            Material furniture = Get("Furniture", "Dont Mess/Painted Model");
            Material material = Get("Television", "Dont Mess/Painted Model");
            material.CopyPropertiesFromMaterial(furniture);
            material.EnableKeyword("_SCREEN_ON");
            return material;
        }

        Material BuildGround()
        {
            Material material = Get("Ground", "Dont Mess/Forest Ground");
            material.SetTexture("_BaseMap", Texture("Grass"));
            material.SetTexture("_BumpMap", Texture("Grass_Normal"));
            material.SetTexture("_DirtMap", Texture("Dirt"));
            material.SetTexture("_DirtBumpMap", Texture("Dirt_Normal"));
            material.SetColor("_PatchColor", ForestPalette.Parse(Palette.grassLight));
            material.SetColor("_RockColor", ForestPalette.Parse(Palette.rock));
            material.SetColor("_SnowColor", ForestPalette.Parse(Palette.snow));
            return material;
        }

        Material BuildWater(string name)
        {
            Material material = Get(name, "Dont Mess/Forest Water");
            material.SetTexture("_FoamMap", Texture("Water_Mask"));
            material.SetTexture("_RippleMap", Texture("Water_Normal"));
            material.SetColor("_Shallow", ForestPalette.Parse(Palette.waterShallow));
            material.SetColor("_Middle", ForestPalette.Parse(Palette.water));
            material.SetColor("_Deep", ForestPalette.Parse(Palette.waterDeep));
            material.SetColor("_Foam", ForestPalette.Parse(Palette.foam));
            return material;
        }

        public static Material Get(string name, string shader)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(Folder);
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        public static Texture2D Texture(string name)
        {
            string path = Textures + "Autumn_" + name + ".png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return texture != null ? texture : throw new FileNotFoundException("See ArtSource/Forest/paint_textures.py", path);
        }
    }
}
