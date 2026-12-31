using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class LakeTests
    {
        Lake lake;
        Collider ground;

        [OneTimeSetUp]
        public void OpenTheForest()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            Physics.SyncTransforms();
            lake = Object.FindAnyObjectByType<Lake>();
            ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
        }

        Vector3 Ground(float degrees, float away)
        {
            Vector3 at = lake.transform.position + Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * away;
            Assert.IsTrue(ground.Raycast(new Ray(at + Vector3.up * 40f, Vector3.down), out RaycastHit hit, 80f));
            return hit.point;
        }

        [Test]
        public void NobodyCanCrossIt()
        {
            for (float degrees = 0f; degrees < 360f; degrees += 5f)
            {
                Assert.IsTrue(lake.IsIn(Ground(degrees, 6f)), degrees + " degrees from north");
            }
        }

        [Test]
        public void TheLandAroundItIsNotWater()
        {
            // Northwest of the lake there are dips that are lower than the water.
            for (float degrees = 0f; degrees < 360f; degrees += 5f)
            {
                for (float away = 23f; away < 40f; away += 1f)
                {
                    Vector3 place = Ground(degrees, away);
                    Assert.IsFalse(lake.IsIn(place), away + " m away, " + degrees + " degrees from north");
                    Assert.AreEqual(place, lake.OutOfWater(place), "a photo stays where it falls, " + away + " m away, " + degrees + " degrees from north");
                }
            }
        }

        [Test]
        public void TheShoreIsDryAndNear([Values(0.5f, 6f, 9f)] float away)
        {
            for (float degrees = 0f; degrees < 360f; degrees += 5f)
            {
                Vector3 from = Ground(degrees, away);
                Vector3 shore = lake.ShoreFrom(from);
                Assert.Greater(shore.y, lake.Level + 0.05f, "dry, from " + degrees + " degrees");
                Assert.Less(Vector3.Distance(from, shore), 26f, "near, from " + degrees + " degrees");
                Assert.IsFalse(Physics.CheckCapsule(shore + Vector3.up * 0.8f, shore + Vector3.up * 1.4f, 0.4f, 1 << Layers.World,
                    QueryTriggerInteraction.Ignore), "room to land, from " + degrees + " degrees");
            }
        }

        [Test]
        public void PhotosDoNotStayInTheWater()
        {
            for (float degrees = 0f; degrees < 360f; degrees += 10f)
            {
                Assert.Greater(lake.OutOfWater(Ground(degrees, 7f)).y, lake.Level, degrees + " degrees from north");
            }
        }

        [Test]
        public void ALongerWayOutNeedsMoreSpeed()
        {
            Vector3 near = PhotographerMovement.TossTo(new Vector3(3f, 0.6f, 0f));
            Vector3 far = PhotographerMovement.TossTo(new Vector3(0f, 0.6f, 12f));
            Assert.Greater(far.z, near.x);
            Assert.AreEqual(0f, near.z, 0.001f);
            Assert.AreEqual(near.y, far.y, 0.001f, "the same time in the air");
        }

        [Test]
        public void ASplatFollowsTheGroundAndNotAStone()
        {
            var slope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            try
            {
                // Far above the forest.
                Quaternion turn = Quaternion.Euler(12f, 0f, 0f);
                slope.transform.SetPositionAndRotation(new Vector3(0f, 200f, 0f), turn);
                slope.transform.localScale = new Vector3(20f, 1f, 20f);
                Vector3 top = slope.transform.position + turn * Vector3.up * 0.5f;
                stone.transform.position = top + new Vector3(0.25f, 0f, 0f);
                stone.transform.localScale = Vector3.one * 0.7f;
                Physics.SyncTransforms();
                Assert.IsTrue(YogurtSplash.FindGround(top + Vector3.up * 0.8f, 2.6f, out Vector3 point, out Vector3 normal));
                Assert.Less(Vector3.Angle(normal, turn * Vector3.up), 5f, "the slope of the ground");
                Assert.AreEqual(top.y, point.y, 0.12f, "on the ground, under the top of the stone");
            }
            finally
            {
                Object.DestroyImmediate(slope);
                Object.DestroyImmediate(stone);
            }
        }
    }
}
