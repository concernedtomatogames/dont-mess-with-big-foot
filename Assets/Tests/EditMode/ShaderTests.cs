using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace DontMess.Tests
{
    /// <summary>A shader with an error doesn't stop a build. It just draws nothing, so this looks for the errors.</summary>
    public sealed class ShaderTests
    {
        static string[] Shaders() => AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Shaders" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();

        [TestCaseSource(nameof(Shaders))]
        public void ShaderCompiles(string path)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            var material = new Material(shader);
            for (int pass = 0; pass < material.passCount; pass++)
            {
                ShaderUtil.CompilePass(material, pass, true);
            }

            Object.DestroyImmediate(material);
            string[] errors = ShaderUtil.GetShaderMessages(shader).Where(one => one.severity == ShaderCompilerMessageSeverity.Error)
                .Select(one => one.message + " (line " + one.line + ")").ToArray();
            Assert.That(errors, Is.Empty);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
        }
    }
}
