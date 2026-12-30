using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class ProofMeterTests
    {
        [TestCase(1, 3000)]
        [TestCase(2, 4500)]
        [TestCase(4, 7500)]
        [TestCase(6, 10500)]
        public void EveryPlayerRaisesTheTarget(int players, int target)
        {
            Assert.AreEqual(target, ProofMeter.TargetFor(players));
        }

        [Test]
        public void AnEmptyMatchHasTheTargetOfOnePlayer()
        {
            Assert.AreEqual(3000, ProofMeter.TargetFor(0));
        }

        [Test]
        public void PointsAreEasyToRead()
        {
            Assert.AreEqual("3,120", GameText.Number(3120));
            Assert.AreEqual("0", GameText.Number(0));
        }

        [Test]
        public void TheSceneHasOneVanAndEverythingOfTheMeter()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            Assert.AreEqual(1, Object.FindObjectsByType<Van>(FindObjectsInactive.Include).Length, "vans");
            Assert.AreEqual(1, Object.FindObjectsByType<ProofBar>(FindObjectsInactive.Include).Length, "meters on screen");
            Assert.AreEqual(1, Object.FindObjectsByType<WinScreen>(FindObjectsInactive.Include).Length, "win screens");
            Assert.AreEqual(1, Object.FindObjectsByType<ProofMeterSpawner>(FindObjectsInactive.Include).Length, "spawners");
        }
    }
}
