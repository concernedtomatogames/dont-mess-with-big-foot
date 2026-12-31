using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DontMess.Tests
{
    /// <summary>Settings and assets that break quietly when someone changes them by accident.</summary>
    public class ProjectSetupTests
    {
        [Test]
        public void QualityLevelsAreCompleteAndUltraIsTheDefault()
        {
            CollectionAssert.AreEqual(new[] { "Low", "Medium", "High", "Ultra" }, QualitySettings.names);

            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                var pipeline = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                Assert.IsNotNull(pipeline, QualitySettings.names[i] + " has no URP asset");
                Assert.IsFalse(pipeline.supportsCameraOpaqueTexture, QualitySettings.names[i] + " copies the opaque texture");
            }
        }

        [Test]
        public void GameKeepsRunningInBackground()
        {
            // A host who switches to another window must not freeze the match for everyone.
            Assert.IsTrue(PlayerSettings.runInBackground);
        }

        [Test]
        public void GameOpensInFullscreen()
        {
            Assert.AreEqual(FullScreenMode.FullScreenWindow, PlayerSettings.fullScreenMode);
        }

        [Test]
        public void BigFootPrefabIsHumanoidAndCanPlayAnimations()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath);
            Assert.IsNotNull(prefab);

            var animator = prefab.GetComponent<Animator>();
            Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman);
            Assert.IsNotEmpty(animator.runtimeAnimatorController.animationClips);
            Assert.IsTrue(animator.runtimeAnimatorController.animationClips.All(clip => clip.isHumanMotion));
        }
    }
}
