using System.IO;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>Plain single-color materials, shared so that everything with the same color draws together.</summary>
    public static class GrayBoxMaterials
    {
        const string Folder = "Assets/Materials/GrayBox";

        public static Material Get(string name, Color color)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(Folder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
