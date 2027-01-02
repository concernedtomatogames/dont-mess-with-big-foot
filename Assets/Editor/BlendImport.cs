using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Imports every .blend file the same way, so its size and direction in Unity match what Blender shows: -Y there is
    /// forward here. Needs Blender installed.
    /// </summary>
    public sealed class BlendImport : AssetPostprocessor
    {
        /// <summary>Change it whenever this class changes, or Unity keeps the models as they were.</summary>
        public override uint GetVersion() => 16;

        /// <summary>The gray-box photographer only has a body and a head to turn, too few bones for a Humanoid.</summary>
        const string StandIn = "Assets/Meshes/Characters/Photographer/Photographer.blend";

        /// <summary>Bigfoot's dog, Yogurt. Not a Humanoid: it walks on four legs. ArtSource/Dog/rig_dog.py makes its skeleton.</summary>
        const string Dog = "Assets/Meshes/Characters/dog.blend";

        /// <summary>Its skeleton only turns its wheels. ArtSource/Van/build_van.py makes it.</summary>
        const string Van = "Assets/Meshes/Van.blend";

        /// <summary>Its skeleton only turns its wheels. ArtSource/Wheelchair/build_wheelchair.py makes it.</summary>
        public const string Wheelchair = "Assets/Meshes/Interactables/Wheelchair.blend";

        /// <summary>Clothes for the photographers. They follow the bones of whoever wears them, so they need none of their own.</summary>
        public static readonly string[] Outfits =
        {
            "Assets/Meshes/Characters/Photographer/FeltHat.blend",
            "Assets/Meshes/Characters/Photographer/StrawHat.blend",
            "Assets/Meshes/Characters/Photographer/Beanie.blend",
            "Assets/Meshes/Characters/Photographer/BucketHat.blend",
            "Assets/Meshes/Characters/Photographer/Gardener.blend",
            "Assets/Meshes/Characters/Photographer/Scarf.blend",
            "Assets/Meshes/Characters/Photographer/RoundGlasses.blend",
            "Assets/Meshes/Characters/Photographer/Aviators.blend",
            "Assets/Meshes/Characters/Photographer/SquareGlasses.blend",
            "Assets/Meshes/Characters/Photographer/CatEyeGlasses.blend",
            "Assets/Meshes/Characters/Photographer/HeartGlasses.blend",
        };

        /// <summary>
        /// How much of the screen's height a thing fills when the next level of detail takes over, before the quality level
        /// changes it. The last level never goes away.
        /// </summary>
        static readonly float[] LevelHeights = { 0.75f, 0.24f };

        /// <summary>
        /// When things without an image go away, like rocks and bushes. On Ultra that is one of 1.5 m at 215 m, behind the fog.
        /// </summary>
        public const float SmallestHeight = 0.012f;

        /// <summary>The same for the dog, which has more levels because it is small and often far away.</summary>
        static readonly float[] DogLevelHeights = { 0.11f, 0.055f, 0.028f };

        /// <summary>
        /// The same for the trees of the forest. After the last one they go away, and their image takes over: see FarTrees.cs.
        /// </summary>
        public static readonly float[] TreeLevelHeights = { 0.75f, 0.24f, 0.15f };

        /// <summary>Too big to draw whole. It keeps its mesh for the collider and gets a child for each part.</summary>
        const string Ground = "Assets/Meshes/Environment/Ground.blend";

        /// <summary>The side of each part of the ground, in meters.</summary>
        const float ChunkSize = 48f;

        bool IsBlend => assetPath.EndsWith(".blend");

        void OnPreprocessModel()
        {
            if (!IsBlend)
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            // This would make -Y backward.
            importer.bakeAxisConversion = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            // Without an animation type Unity throws the skeleton away.
            if (assetPath == BigFootCharacter.ModelPath)
            {
                // The file opens with only his best level of detail in view. The game needs all of them.
                importer.importVisibility = false;
                // His animations are made for people.
                MakeHumanoid(importer);
                return;
            }

            if (assetPath.Contains("/Characters/") && assetPath != StandIn && assetPath != Dog && !Outfits.Contains(assetPath))
            {
                // Any clip made for a person then works on all of them. ArtSource/Adventurer/rig.py makes their skeleton.
                importer.importVisibility = false;
                MakeHumanoid(importer);
            }
            else if (assetPath == Dog)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                ImportClips(importer);
            }
            else
            {
                importer.animationType = assetPath is StandIn or Wheelchair or Van || Outfits.Contains(assetPath) ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            }

            if (assetPath.Contains("/Environment/") || assetPath is Dog or Van or Wheelchair || Outfits.Contains(assetPath))
            {
                // The files open with only the best level of detail in view, like Bigfoot's, or with the clothes of one character.
                importer.importVisibility = false;
            }

            if (assetPath == CameraAssets.PolaroidPath)
            {
                // Its round parts are smooth and its edges are hard.
                importer.importNormals = ModelImporterNormals.Calculate;
                importer.normalSmoothingAngle = 48f;
            }

            // Unity needs to read a mesh to make a collider from it at another size.
            importer.isReadable = true;
        }

        /// <summary>A .blend has one timeline, with all the clips one after another.</summary>
        void ImportClips(ModelImporter importer)
        {
            context.DependsOnSourceAsset(DogClips.ListPath);
            DogClips list = DogClips.Load();
            importer.importAnimation = true;
            importer.clipAnimations = System.Array.ConvertAll(list.clips, one => new ModelImporterClipAnimation
            {
                name = one.name, takeName = list.take, firstFrame = one.first, lastFrame = one.last, loopTime = one.loops,
            });
        }

        static void MakeHumanoid(ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.autoGenerateAvatarMappingIfUnspecified = true;
        }

        void OnPostprocessModel(GameObject model)
        {
            if (assetPath == Dog && model.TryGetComponent(out LODGroup dog))
            {
                SetLevels(dog, DogLevelHeights, 0.0001f);
            }

            if (assetPath == Van && model.TryGetComponent(out LODGroup van))
            {
                SetLevels(van, LevelHeights, SmallestHeight);
            }

            // The bones already carry the turn of a mesh with a skeleton.
            if (!IsBlend || model.GetComponentInChildren<SkinnedMeshRenderer>() != null)
            {
                return;
            }

            // Reference photos and other helpers stay in Blender.
            foreach (Transform child in model.transform.Cast<Transform>().ToArray())
            {
                if (child.GetComponentInChildren<Renderer>() == null)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            // Blender's up is Z, so the exporter lays each mesh down and turns its object back up. Turn the mesh itself,
            // so that scaling or adding a collider in Unity works along the axes you see.
            foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>())
            {
                Turn(part.sharedMesh, part.transform.localToWorldMatrix);
            }

            foreach (Transform one in model.GetComponentsInChildren<Transform>())
            {
                one.localPosition = Vector3.zero;
                one.localRotation = Quaternion.identity;
                one.localScale = Vector3.one;
            }

            if (model.TryGetComponent(out LODGroup group))
            {
                bool isTree = assetPath.StartsWith("Assets/Meshes/Environment/") && model.name.StartsWith("Tree");
                SetLevels(group, isTree ? TreeLevelHeights : LevelHeights, isTree ? TreeLevelHeights[^1] : SmallestHeight);
            }

            if (assetPath == Ground)
            {
                Divide(model);
            }
        }

        static void SetLevels(LODGroup group, float[] heights, float last)
        {
            LOD[] levels = group.GetLODs();
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i].screenRelativeTransitionHeight = i == levels.Length - 1 ? last : heights[i];
            }

            group.SetLODs(levels);
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
            group.RecalculateBounds();
        }

        /// <summary>So that Unity can leave out the parts that the camera doesn't look at, and those behind the fog.</summary>
        void Divide(GameObject model)
        {
            var whole = model.GetComponent<MeshRenderer>();
            Mesh mesh = model.GetComponent<MeshFilter>().sharedMesh;
            (Vector3[] corners, Vector3[] normals, Vector2[] uvs, int[] triangles) = (mesh.vertices, mesh.normals, mesh.uv, mesh.triangles);
            var parts = new SortedDictionary<(int, int), List<int>>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 middle = (corners[triangles[i]] + corners[triangles[i + 1]] + corners[triangles[i + 2]]) / 3f;
                var key = (Mathf.FloorToInt(middle.x / ChunkSize), Mathf.FloorToInt(middle.z / ChunkSize));
                if (!parts.TryGetValue(key, out List<int> own))
                {
                    parts[key] = own = new List<int>();
                }

                own.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
            }

            foreach (((int x, int z), List<int> own) in parts)
            {
                int[] used = own.Distinct().ToArray();
                Dictionary<int, int> places = used.Select((old, now) => (old, now)).ToDictionary(one => one.old, one => one.now);
                var part = new Mesh { name = $"Ground_{x}_{z}" };
                part.vertices = used.Select(one => corners[one]).ToArray();
                part.normals = used.Select(one => normals[one]).ToArray();
                part.uv = used.Select(one => uvs[one]).ToArray();
                part.triangles = own.Select(one => places[one]).ToArray();
                part.RecalculateBounds();
                part.UploadMeshData(true);
                context.AddObjectToAsset(part.name, part);
                var child = new GameObject(part.name);
                child.transform.SetParent(model.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = part;
                child.AddComponent<MeshRenderer>().sharedMaterials = whole.sharedMaterials;
            }

            whole.enabled = false;
        }

        /// <summary>Painted textures stay sharp up close and at low angles, like the ground seen from a player's eyes.</summary>
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ForestMaterials.Textures))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = assetPath.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            // Numbers for a shader, not colors.
            importer.sRGBTexture = !assetPath.EndsWith("_Mask.png");
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (assetPath.Contains("TreeImages"))
            {
                // Without these, the edges of far trees turn dark and their crowns get thinner.
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.5f;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 1;
            }
        }

        static void Turn(Mesh mesh, Matrix4x4 turn)
        {
            mesh.vertices = mesh.vertices.Select(turn.MultiplyPoint3x4).ToArray();
            mesh.normals = mesh.normals.Select(one => turn.MultiplyVector(one).normalized).ToArray();
            mesh.tangents = mesh.tangents.Select(one =>
            {
                Vector3 turned = turn.MultiplyVector(one).normalized;
                return new Vector4(turned.x, turned.y, turned.z, one.w);
            }).ToArray();
            mesh.RecalculateBounds();
        }
    }
}
