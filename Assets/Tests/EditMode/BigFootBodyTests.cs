using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    /// <summary>How much of Bigfoot a photo shows, measured with his real model.</summary>
    public class BigFootBodyTests
    {
        // Far from everything in whatever scene is open.
        static readonly Vector3 Place = new(0f, 5000f, 0f);

        GameObject bigFoot;
        BigFootBody body;
        Camera camera;
        GameObject wall;

        [SetUp]
        public void SetUp()
        {
            bigFoot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BigFoot.prefab"), Place, Quaternion.identity);
            body = bigFoot.GetComponent<BigFootBody>();
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.aspect = 16f / 9f;
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.05f;
            LookFrom(new Vector3(0f, 1.6f, 7f), new Vector3(0f, 1.5f, 0f));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(bigFoot);
            Object.DestroyImmediate(camera.gameObject);
            if (wall != null)
            {
                Object.DestroyImmediate(wall);
            }
        }

        void LookFrom(Vector3 eye, Vector3 at)
        {
            camera.transform.position = Place + eye;
            camera.transform.LookAt(Place + at);
        }

        void Hide(Vector3 middle, Vector3 size, int layer, bool trigger)
        {
            wall = new GameObject("Wall") { layer = layer };
            wall.transform.position = Place + middle;
            var box = wall.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = trigger;
            Physics.SyncTransforms();
        }

        [Test]
        public void HisPointsCoverEveryPartOfHim()
        {
            BodyPart[] parts = body.Points.Select(one => one.part).Distinct().ToArray();
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(BodyPart)), parts);
            float[] heights = body.Points.Select(one => one.bone.TransformPoint(one.position).y - Place.y).ToArray();
            Assert.Less(heights.Min(), 0.35f, "feet");
            Assert.Greater(heights.Max(), 2.6f, "head");
            Assert.That(body.Points.Length, Is.InRange(60, 120));
        }

        [Test]
        public void InTheOpenAllOfHimShowsInTheMiddle()
        {
            PhotoFacts photo = body.Look(camera);
            Assert.AreEqual(1f, photo.Visible, 0.001f);
            Assert.AreEqual(0.5f, photo.Middle.x, 0.05f);
            Assert.That(photo.Height, Is.InRange(0.3f, 0.6f));
            Assert.IsFalse(photo.OnlyHandsOrFeet);
        }

        [Test]
        public void ComingCloserMakesHimTaller()
        {
            float far = body.Look(camera).Height;
            LookFrom(new Vector3(0f, 1.6f, 5f), new Vector3(0f, 1.5f, 0f));
            Assert.Greater(body.Look(camera).Height, far * 1.2f);
        }

        [Test]
        public void ZoomingDoesNotBringTheCameraNearer()
        {
            PhotoFacts plain = body.Look(camera);
            Assert.That(plain.Distance, Is.InRange(5.8f, 7f));
            camera.fieldOfView = 40f;
            PhotoFacts zoomed = body.Look(camera);
            Assert.Greater(zoomed.Height, plain.Height * 1.2f);
            Assert.AreEqual(plain.Distance, zoomed.Distance, 0.01f);
        }

        [Test]
        public void HeIsNotInAPhotoOfSomethingElse()
        {
            camera.transform.Rotate(0f, 180f, 0f);
            Assert.AreEqual(0f, body.Look(camera).Visible);
        }

        [Test]
        public void HalfOutOfTheFrameIsCutOff()
        {
            // The edge of the photo goes through his middle, and he is still on the screen.
            float edge = Mathf.Atan(Mathf.Tan(27.5f * Mathf.Deg2Rad) * PhotoFrame.Side) * Mathf.Rad2Deg;
            camera.transform.Rotate(0f, edge, 0f, Space.World);
            Assert.AreEqual(0.5f, body.Look(camera).Visible, 0.15f);
        }

        [TestCase(Layers.World, false)]
        [TestCase(Layers.Bush, true)]
        public void WallsAndBushesHideHim(int layer, bool trigger)
        {
            Hide(new Vector3(0f, 0.6f, 3f), new Vector3(6f, 2f, 0.3f), layer, trigger);
            float half = body.Look(camera).Visible;
            Assert.That(half, Is.InRange(0.25f, 0.75f), "behind a low wall");
            Object.DestroyImmediate(wall);
            Hide(new Vector3(0f, 2f, 3f), new Vector3(8f, 8f, 0.3f), layer, trigger);
            Assert.AreEqual(0f, body.Look(camera).Visible, "behind a high wall");
        }

        [Test]
        public void OnlyHisFeetUnderAFence()
        {
            Hide(new Vector3(0f, 4.22f, 1.2f), new Vector3(8f, 8f, 0.1f), Layers.World, false);
            LookFrom(new Vector3(0f, 0.15f, 5f), new Vector3(0f, 0.15f, 0f));
            PhotoFacts photo = body.Look(camera);
            Assert.Greater(photo.Visible, 0f);
            Assert.IsTrue(photo.OnlyHandsOrFeet, "parts seen: " + System.Convert.ToString(body.PartsSeen, 2));
        }

        [Test]
        public void TheFrameIsASquareInTheMiddleOfTheScreen()
        {
            Assert.AreEqual(new Vector2(0.5f, 0.5f), PhotoFrame.FromViewport(new Vector2(0.5f, 0.5f), 16f / 9f));
            float top = 0.5f + PhotoFrame.Side / 2f;
            Assert.AreEqual(1f, PhotoFrame.FromViewport(new Vector2(0.5f, top), 16f / 9f).y, 0.0001f);
            Assert.AreEqual(1f, PhotoFrame.FromViewport(new Vector2(0.5f + PhotoFrame.Side / 2f * 9f / 16f, 0.5f), 16f / 9f).x, 0.0001f);
        }
    }
}
