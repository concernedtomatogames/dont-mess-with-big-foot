using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace DontMess.Tests
{
    public sealed class CameraModelTests
    {
        static CameraModel Standard => CameraModel.Of(CameraKind.Standard);

        [Test]
        public void EveryKindHasItsModelAndItsItem()
        {
            foreach (CameraKind kind in Enum.GetValues(typeof(CameraKind)))
            {
                Assert.AreEqual(kind, CameraModel.Of(kind).Kind);
                Assert.AreEqual(UnlockKind.Camera, CameraModel.Of(kind).Item.Kind);
            }

            CollectionAssert.AreEquivalent(Unlocks.All.Where(one => one.Kind == UnlockKind.Camera), CameraModel.All.Select(one => one.Item));
        }

        [Test]
        public void EveryStrengthHasACost()
        {
            Assert.AreEqual(10, Standard.Film);
            CameraModel zoom = CameraModel.Of(CameraKind.Zoom), steady = CameraModel.Of(CameraKind.Steady), night = CameraModel.Of(CameraKind.Night);
            Assert.IsTrue(zoom.MaxZoom > Standard.MaxZoom && zoom.Film == 6, "zoom");
            Assert.IsTrue(steady.Shaking < Standard.Shaking && steady.MaxZoom < Standard.MaxZoom, "steady");
            Assert.IsTrue(night.FlashRange > Standard.FlashRange && night.FlashSeen > Standard.FlashSeen && night.Film == 8, "night");
        }

        [Test]
        public void TheSteadyCameraLosesLessWhileRunning()
        {
            var rules = AssetDatabase.LoadAssetAtPath<PhotoRules>("Assets/Settings/PhotoRules.asset");
            int standard = PointsRunning(1f), steady = PointsRunning(CameraModel.Of(CameraKind.Steady).Shaking);
            Assert.AreEqual(40, standard);
            Assert.AreEqual(76, steady);

            int PointsRunning(float shaking) => PhotoScore.Of(new PhotoFacts
            {
                Visible = 1f,
                Middle = new UnityEngine.Vector2(0.78f, 0.5f),
                Height = 0.2f,
                Distance = 30f,
                Stance = Stance.Sprinting,
                Shaking = shaking,
            }, rules).Points;
        }

        [Test]
        public void TheNightCameraWorksFromFurther()
        {
            float range = CameraModel.Of(CameraKind.Night).FlashRange;
            Assert.IsTrue(PhotoLight.IsTooDark(23f, true, 15f, Standard.FlashRange));
            Assert.IsFalse(PhotoLight.IsTooDark(23f, true, 15f, range));
        }
    }
}
