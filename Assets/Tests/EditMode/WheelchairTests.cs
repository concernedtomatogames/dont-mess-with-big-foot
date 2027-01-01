using System;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DontMess.Tests
{
    /// <summary>Every character can use the same wheelchair, and it changes nothing but how they look.</summary>
    public class WheelchairTests
    {
        const float Frame = 1f / 60f;

        GameObject rider;
        Wheelchair chair;

        [SetUp]
        public void Make()
        {
            rider = new GameObject("Rider");
            chair = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WheelchairAssets.Path), rider.transform).GetComponent<Wheelchair>();
            // Edit mode doesn't call it.
            typeof(Wheelchair).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(chair, null);
        }

        [TearDown]
        public void Clean() => Object.DestroyImmediate(rider);

        [TestCase("Adventurer")]
        [TestCase("Birdwatcher")]
        [TestCase("DiscoChampion")]
        [TestCase("Explorer")]
        [TestCase("Painter")]
        [TestCase("Rocker")]
        public void EveryCharacterSitsOnItAndLowersTheirHead(string character)
        {
            (float sitting, _) = Sit(character, 0f);
            (float crouching, float head) = Sit(character, 1f);
            Assert.Greater(sitting, 1.25f, "eyes");
            Assert.Less(crouching, sitting - 0.2f, "the eyes go down");
            Assert.Less(head, 45f, "they still look ahead");
        }

        (float eyes, float nod) Sit(string character, float crouch)
        {
            var figure = Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Meshes/Characters/Photographer/" + character + ".blend"), rider.transform);
            HeldItems items = CameraAssets.AddItems(figure.transform);
            var bones = new PhotographerBody.Skeleton(figure.transform);
            Quaternion rest = bones.Head.rotation;
            PhotographerBody.Place(bones, items, crouch, 0f, 0f, 0f, 0f, Array.Empty<PhotoPrint>(), chair);

            Vector3 Of(string bone) => figure.GetComponentsInChildren<Transform>().First(one => one.name == bone).position;
            Assert.Less(Vector3.Distance(Wheelchair.Seat, (Of("LeftUpLeg") + Of("RightUpLeg")) / 2f), 0.005f, "on the seat");
            Assert.Less(Vector3.Distance(Wheelchair.Ankle, Of("RightFoot")), 0.01f, "the right foot on the plate");
            Assert.Less(Vector3.Distance(Vector3.Scale(Wheelchair.Ankle, new Vector3(-1f, 1f, 1f)), Of("LeftFoot")), 0.01f, "the left foot on the plate");
            Assert.Less(Vector3.Distance(Wheelchair.Lap, Of("LeftHand")), 0.03f, "the free hand on the leg, not on the wheel");
            var result = (bones.Eyes.y, Quaternion.Angle(rest, bones.Head.rotation));
            Object.DestroyImmediate(figure);
            return result;
        }

        [Test]
        public void TheWheelsRollAsFarAsTheRiderGoes()
        {
            Go(Vector3.forward * 3f, 0f, 2f);
            float meters = chair.Rolled.x * Mathf.Deg2Rad * 0.27f;
            Assert.AreEqual(6f, meters, 0.4f);
            Assert.AreEqual(chair.Rolled.x, chair.Rolled.y, 1f, "both the same");
        }

        [Test]
        public void TheyRollBackwardsToo()
        {
            Go(Vector3.back * 2f, 0f, 1f);
            Assert.Less(chair.Rolled.x, -200f);
            // Only the turn: the chair also leans with whatever ground there is in the open scene.
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, chair.transform.localEulerAngles.y), 3f, "it still looks ahead");
        }

        [Test]
        public void TurningOnTheSpotRollsThemInOppositeWays()
        {
            Go(Vector3.zero, 90f, 1f);
            Assert.Greater(chair.Rolled.x, 20f, "the left one goes ahead to turn right");
            Assert.Less(chair.Rolled.y, -20f);
        }

        [Test]
        public void AppearingInAnotherPlaceIsNotRolling()
        {
            Go(Vector3.zero, 0f, 0.1f);
            rider.transform.position = new Vector3(0f, 0f, 80f);
            Go(Vector3.zero, 0f, 0.5f);
            Assert.AreEqual(0f, chair.Rolled.x, 0.01f);
        }

        [Test]
        public void ItLiesOnItsWheelsAndNotInTheGround()
        {
            foreach (Vector3 way in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                Assert.That(Wheelchair.LyingHeight(way), Is.InRange(0.28f, 0.43f));
            }
        }

        [Test]
        public void ThePhotographerHasOneThatWaitsOutOfSight()
        {
            var photographer = AssetDatabase.LoadAssetAtPath<GameObject>(PhotographerPrefab.Path);
            var own = (Wheelchair)new SerializedObject(photographer.GetComponentInChildren<Figure>()).FindProperty("chair").objectReferenceValue;
            Assert.IsNotNull(own, "run Tools > Big Foot > Rebuild Photographer");
            Assert.IsTrue(own.transform.IsChildOf(photographer.transform.Find("Figure")), "it falls over with them");
            Assert.IsFalse(own.gameObject.activeSelf);
            Assert.IsEmpty(own.GetComponentsInChildren<Collider>(true), "it changes nothing of how they move");
            Assert.IsTrue(own.GetComponentsInChildren<Transform>(true).All(one => one.gameObject.layer == Layers.Photographer), "layer");
        }

        [Test]
        public void ItGetsSimplerFarAway()
        {
            LOD[] levels = chair.GetComponentInChildren<LODGroup>().GetLODs();
            int[] triangles = levels.Select(level => ((SkinnedMeshRenderer)level.renderers.Single()).sharedMesh.triangles.Length / 3).ToArray();
            Assert.AreEqual(3, triangles.Length);
            Assert.Less(triangles[0], 6500);
            Assert.Less(triangles[1], triangles[0] / 2);
            Assert.Less(triangles[2], triangles[1] / 2);
        }

        void Go(Vector3 speed, float degrees, float seconds)
        {
            for (float time = 0f; time < seconds; time += Frame)
            {
                rider.transform.Rotate(0f, degrees * Frame, 0f);
                rider.transform.position += speed * Frame;
                chair.Ride(rider.transform, false, false, Frame);
            }
        }
    }
}
