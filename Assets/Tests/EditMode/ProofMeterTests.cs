using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class ProofMeterTests
    {
        [TestCase(1, 6000)]
        [TestCase(2, 9000)]
        [TestCase(4, 15000)]
        [TestCase(6, 21000)]
        public void EveryPlayerRaisesTheTarget(int players, int target)
        {
            Assert.AreEqual(target, ProofMeter.TargetFor(players));
        }

        [Test]
        public void AnEmptyMatchHasTheTargetOfOnePlayer()
        {
            Assert.AreEqual(6000, ProofMeter.TargetFor(0));
        }

        [TestCase(2, 0, 9000, TestName = "Two players")]
        [TestCase(1, 1000, 6000, TestName = "Whoever stays needs less")]
        [TestCase(1, 8000, 8001, TestName = "But never nothing, or leaving would win the match")]
        [TestCase(1, 5999, 6000, TestName = "One point is enough")]
        public void TheTargetFollowsWhoIsThere(int players, int points, int target) =>
            Assert.AreEqual(target, ProofMeter.TargetWith(players, points));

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
            Assert.AreEqual(1, Object.FindObjectsByType<Newspaper>(FindObjectsInactive.Include).Length, "newspapers");
            Assert.AreEqual(1, Object.FindObjectsByType<ProofMeterSpawner>(FindObjectsInactive.Include).Length, "spawners");
        }
    }
}
