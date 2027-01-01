using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Builds the materials and prefabs of the camera, the photos and the Adventurer. The models are in
    /// Assets/Meshes, and the images come from ArtSource/Interface/paint_interface.py.
    /// </summary>
    public static class CameraAssets
    {
        public const string ArtPath = "Assets/Settings/CameraArt.asset";
        public const string RulesPath = "Assets/Settings/PhotoRules.asset";
        public const string HeldItemsPath = "Assets/Prefabs/HeldItems.prefab";
        public const string DroppedPath = "Assets/Prefabs/DroppedPhoto.prefab";
        public const string ViewfinderMaterial = Materials + "Viewfinder.mat";
        public const string PolaroidPath = "Assets/Meshes/Interactables/Polaroid.blend";
        const string PhotoPath = "Assets/Meshes/Interactables/Photo.blend";
        const string Characters = "Assets/Meshes/Characters/Photographer/";
        const string Materials = "Assets/Materials/Camera/";

        [MenuItem("Tools/Big Foot/Rebuild Camera And Photos")]
        public static void Rebuild()
        {
            Directory.CreateDirectory(Materials);
            AssetDatabase.Refresh();
            BuildArt();
            GetOrCreate<PhotoRules>(RulesPath);
            DressCharacters();

            Material front = MaterialAt("PhotoFront", "Universal Render Pipeline/Lit");
            // The film shines a little.
            front.SetFloat("_Smoothness", 0.42f);
            // A little light of its own, so the points can be read in the shade.
            front.EnableKeyword("_EMISSION");
            front.SetColor("_EmissionColor", new Color(0.28f, 0.28f, 0.28f));
            front.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            Remap(PhotoPath, "PhotoFront", front);
            BuildHeldItems();
            BuildDroppedPhoto();
            AssetDatabase.SaveAssets();
        }

        static void BuildArt()
        {
            var art = GetOrCreate<CameraArt>(ArtPath);
            art.picture = MaterialAt("PhotoPicture", "Dont Mess/Photo Picture");
            art.ink = MaterialAt("PhotoInk", "Dont Mess/Photo Ink");
            art.capture = MaterialAt("PhotoCapture", "Dont Mess/Photo Capture");
            MaterialAt("Viewfinder", "Dont Mess/Viewfinder").SetFloat("_Side", PhotoFrame.Side);
            art.paper = Load<Texture2D>(InterfaceImport.Folder + "PrintPaper.png");
            art.star = Load<Texture2D>(InterfaceImport.Folder + "Star.png");
            art.starEmpty = Load<Texture2D>(InterfaceImport.Folder + "StarEmpty.png");
            art.digits = Load<Texture2D>(InterfaceImport.Folder + "Digits.png");
            art.footprint = Load<Texture2D>(InterfaceImport.Folder + "Footprint.png");
            art.shutter = Load<AudioClip>("Assets/Sounds/shutter.wav");
            art.empty = Load<AudioClip>("Assets/Sounds/empty.wav");
            art.engine = Load<AudioClip>("Assets/Sounds/engine.wav");
            art.print = Load<AudioClip>("Assets/Sounds/print.wav");
            art.paperSlide = Load<AudioClip>("Assets/Sounds/paper.wav");
            art.stamp = Load<AudioClip>("Assets/Sounds/stamp.wav");
            art.stomp = Load<AudioClip>("Assets/Sounds/stomp.wav");
            EditorUtility.SetDirty(art);
        }

        /// <summary>The materials of everyone that the players can be.</summary>
        public static void DressCharacters()
        {
            foreach (CharacterKind one in System.Enum.GetValues(typeof(CharacterKind)))
            {
                DressCharacter(one.ToString(), one == CharacterKind.Adventurer ? "Sweater" : "Dyed");
            }
        }

        public static string ModelOf(CharacterKind character) => Characters + character + ".blend";

        /// <summary>What gives the clothes of a character another color.</summary>
        public static Material PaintOf(CharacterKind character) => Load<Material>(Materials + character + "Paint.mat");

        /// <param name="dyed">The texture that shows where the garment with the player's color is.</param>
        static void DressCharacter(string character, string dyed)
        {
            string path = Characters + character;
            Import(path + "_Normal.png", TextureImporterType.NormalMap, true);
            Import(path + "_Smoothness.png", TextureImporterType.Default, false);
            Import($"{path}_{dyed}.png", TextureImporterType.Default, false);
            Material material = MaterialAt(character, "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", Load<Texture2D>(path + "_BaseColor.png"));
            material.SetTexture("_BumpMap", Load<Texture2D>(path + "_Normal.png"));
            material.SetTexture("_MetallicGlossMap", Load<Texture2D>(path + "_Smoothness.png"));
            material.SetFloat("_Smoothness", 0.8f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            Remap(path + ".blend", character, material);
            // From ArtSource/Adventurer/hands.py: the same paint, but gloves can leave them out.
            Remap(path + ".blend", character + "_Hands", material);

            Material paint = MaterialAt(character + "Paint", "Dont Mess/Clothes Paint");
            paint.SetTexture("_MainTex", Load<Texture2D>(path + "_BaseColor.png"));
            paint.SetTexture("_Mask", Load<Texture2D>($"{path}_{dyed}.png"));
            paint.SetColor("_Old", ColorUnder(path + "_BaseColor.png", $"{path}_{dyed}.png"));

            static void Import(string texture, TextureImporterType type, bool colors)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(texture);
                if (importer.textureType != type || importer.sRGBTexture != colors)
                {
                    importer.textureType = type;
                    importer.sRGBTexture = colors;
                    importer.SaveAndReimport();
                }
            }
        }

        /// <summary>The usual color of a texture where a mask is white. The paint keeps what is lighter or darker than it.</summary>
        static Color ColorUnder(string texture, string mask)
        {
            var colors = new Texture2D(2, 2);
            var where = new Texture2D(2, 2);
            colors.LoadImage(File.ReadAllBytes(texture));
            where.LoadImage(File.ReadAllBytes(mask));
            Color sum = Color.clear;
            const int steps = 256;
            for (int i = 0; i < steps * steps; i++)
            {
                float u = (i % steps + 0.5f) / steps, v = (i / steps + 0.5f) / steps;
                float share = where.GetPixelBilinear(u, v).r;
                Color one = colors.GetPixelBilinear(u, v).linear * share;
                one.a = share;
                sum += one;
            }

            Object.DestroyImmediate(colors);
            Object.DestroyImmediate(where);
            Color middle = sum / sum.a;
            middle.a = 1f;
            return middle.gamma;
        }

        static void BuildHeldItems()
        {
            var root = new GameObject("HeldItems");
            AddItems(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, HeldItemsPath);
            Object.DestroyImmediate(root);
        }

        /// <summary>A camera and three photos, for whoever carries them.</summary>
        public static HeldItems AddItems(Transform parent)
        {
            Transform polaroid = Instance(PolaroidPath, parent).transform;
            Renderer[] prints = Enumerable.Range(1, HeldItems.Photos).Select(number =>
            {
                GameObject photo = Instance(PhotoPath, parent);
                photo.name = "Photo" + number;
                return photo.GetComponentInChildren<Renderer>();
            }).ToArray();
            var items = parent.gameObject.AddComponent<HeldItems>();
            Fields.Set(items, "polaroid", polaroid);
            Fields.Set(items, "display", CameraInterface.BuildCameraDisplay(polaroid, polaroid.GetComponentInChildren<Renderer>()));
            Fields.Set(items, "prints", prints.Cast<Object>().ToArray());
            foreach (Transform one in parent.GetComponentsInChildren<Transform>())
            {
                one.gameObject.layer = Layers.Photographer;
            }

            return items;
        }

        static void BuildDroppedPhoto()
        {
            var root = new GameObject("DroppedPhoto");
            root.AddComponent<NetworkObject>();
            GameObject card = Instance(PhotoPath, root.transform);
            var dropped = root.AddComponent<DroppedPhoto>();
            Fields.Set(dropped, "art", Load<CameraArt>(ArtPath));
            Fields.Set(dropped, "print", card.GetComponentInChildren<Renderer>());
            PrefabUtility.SaveAsPrefabAsset(root, DroppedPath);
            Object.DestroyImmediate(root);
        }

        static GameObject Instance(string path, Transform parent) => (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), parent);

        static Material MaterialAt(string name, string shader)
        {
            string path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader found = Shader.Find(shader);
                if (found == null)
                {
                    throw new FileNotFoundException("No shader called " + shader);
                }

                material = new Material(found);
                AssetDatabase.CreateAsset(material, path);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static void Remap(string model, string name, Material material)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(model);
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
            if (importer.GetExternalObjectMap().TryGetValue(id, out Object now) && now == material)
            {
                return;
            }

            importer.AddRemap(id, material);
            importer.SaveAndReimport();
        }

        static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            return asset;
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException("No " + typeof(T).Name + " at " + path);
        }
    }
}
