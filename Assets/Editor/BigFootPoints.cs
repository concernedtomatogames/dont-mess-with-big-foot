using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Chooses points spread evenly over Bigfoot's skin, for <see cref="BigFootBody"/>. It works with any humanoid model with
    /// levels of detail, so his model can change without touching this.
    /// </summary>
    public static class BigFootPoints
    {
        const int Count = 90;

        static readonly (string Part, BodyPart Is)[] Parts =
        {
            // In order: "LeftHandThumb" is a hand, and "LeftLowerArm" an arm.
            ("Hand", BodyPart.Hand), ("Thumb", BodyPart.Hand), ("Index", BodyPart.Hand), ("Middle", BodyPart.Hand),
            ("Ring", BodyPart.Hand), ("Little", BodyPart.Hand), ("Foot", BodyPart.Foot), ("Toes", BodyPart.Foot),
            ("Head", BodyPart.Head), ("Neck", BodyPart.Head), ("Eye", BodyPart.Head), ("Jaw", BodyPart.Head),
            ("Arm", BodyPart.Arm), ("Leg", BodyPart.Leg),
        };

        public static void Fill(GameObject bigFoot)
        {
            if (!bigFoot.TryGetComponent(out BigFootBody body))
            {
                body = bigFoot.AddComponent<BigFootBody>();
            }

            var skin = (SkinnedMeshRenderer)bigFoot.GetComponent<LODGroup>().GetLODs()[^1].renderers[0];
            Mesh mesh = skin.sharedMesh;
            Vector3[] corners = mesh.vertices;
            int[] triangles = mesh.triangles;
            Matrix4x4[] toBones = mesh.bindposes;
            BoneWeight[] weights = mesh.boneWeights;
            Transform[] bones = skin.bones;
            Dictionary<Transform, BodyPart> parts = PartsOf(bigFoot.GetComponent<Animator>());

            // Walks over the triangles as if they were a long strip, and takes a point at every step.
            float[] areas = new float[triangles.Length / 3];
            for (int i = 0; i < areas.Length; i++)
            {
                Vector3 a = corners[triangles[i * 3]];
                areas[i] = Vector3.Cross(corners[triangles[i * 3 + 1]] - a, corners[triangles[i * 3 + 2]] - a).magnitude;
            }

            // The triangles of a mesh aren't in any useful order. By height, the steps go around him.
            int[] order = Enumerable.Range(0, areas.Length).OrderBy(i => HeightOf(i)).ToArray();
            float step = areas.Sum() / Count;
            float next = step / 2f;
            float passed = 0f;
            var points = new List<BigFootBody.SkinPoint>();
            foreach (int i in order)
            {
                passed += areas[i];
                while (passed > next && points.Count < Count)
                {
                    next += step;
                    int corner = triangles[i * 3];
                    BoneWeight weight = weights[corner];
                    Vector3 middle = (corners[corner] + corners[triangles[i * 3 + 1]] + corners[triangles[i * 3 + 2]]) / 3f;
                    points.Add(new BigFootBody.SkinPoint
                    {
                        // The first bone is the one with the most weight.
                        bone = bones[weight.boneIndex0],
                        position = toBones[weight.boneIndex0].MultiplyPoint3x4(middle),
                        part = PartOf(bones[weight.boneIndex0], parts),
                    });
                }
            }

            body.Points = points.ToArray();

            float HeightOf(int triangle)
            {
                int corner = triangles[triangle * 3];
                int bone = weights[corner].boneIndex0;
                return bones[bone].TransformPoint(toBones[bone].MultiplyPoint3x4(corners[corner])).y;
            }
        }

        static Dictionary<Transform, BodyPart> PartsOf(Animator animator)
        {
            var parts = new Dictionary<Transform, BodyPart>();
            for (var bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++)
            {
                Transform found = animator.GetBoneTransform(bone);
                if (found != null)
                {
                    string name = bone.ToString();
                    parts[found] = Array.Find(Parts, one => name.Contains(one.Part)) is { Part: not null } known ? known.Is : BodyPart.Body;
                }
            }

            return parts;
        }

        static BodyPart PartOf(Transform bone, Dictionary<Transform, BodyPart> parts)
        {
            for (Transform one = bone; one != null; one = one.parent)
            {
                if (parts.TryGetValue(one, out BodyPart part))
                {
                    return part;
                }
            }

            return BodyPart.Body;
        }
    }
}
