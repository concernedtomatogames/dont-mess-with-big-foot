using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Imports every .blend file the same way, so its size and direction in Unity match what Blender shows: -Y there is
    /// forward here. Needs Blender installed.
    /// </summary>
    sealed class BlendImport : AssetPostprocessor
    {
        /// <summary>Change it whenever this class changes, or Unity keeps the models as they were.</summary>
        public override uint GetVersion() => 7;

        /// <summary>The gray-box photographer only has a body and a head to turn, too few bones for a Humanoid.</summary>
        const string StandIn = "Assets/Meshes/Characters/Photographer/Photographer.blend";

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

            if (assetPath.Contains("/Characters/") && assetPath != StandIn)
            {
                // Any clip made for a person then works on all of them. ArtSource/Adventurer/rig.py makes their skeleton.
                MakeHumanoid(importer);
            }
            else
            {
                importer.animationType = assetPath == StandIn ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            }

            // Unity needs to read a mesh to make a collider from it at another size.
            importer.isReadable = true;
        }

        static void MakeHumanoid(ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.autoGenerateAvatarMappingIfUnspecified = true;
        }

        void OnPostprocessModel(GameObject model)
        {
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
