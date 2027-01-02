using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class VanWheelsTests
    {
        const float Frame = 1f / 60f;

        GameObject van;
        VanWheels wheels;

        [SetUp]
        public void Make()
        {
            van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Meshes/Van.blend"));
            wheels = van.AddComponent<VanWheels>();
            // The editor doesn't call it.
            typeof(VanWheels).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(wheels, null);
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(van);

        Transform Bone(string name) => van.GetComponentsInChildren<Transform>().Single(one => one.name == name);

        /// <summary>The mesh as it is seen now, from the van.</summary>
        Vector3[] Corners()
        {
            var part = van.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            part.BakeMesh(baked, true);
            Vector3[] corners = baked.vertices.Select(one => van.transform.InverseTransformPoint(part.transform.TransformPoint(one))).ToArray();
            Object.DestroyImmediate(baked);
            return corners;
        }

        void Drive(float meters, float degrees = 0f)
        {
            for (float gone = 0f; gone < meters; gone += 0.1f)
            {
                van.transform.Rotate(0f, degrees * 0.1f / meters, 0f);
                van.transform.position += 0.1f * van.transform.forward;
                wheels.Roll(Frame);
            }
        }

        [Test]
        public void TheyRollOnceForEachTurnOfTheRoad()
        {
            Drive(2f * Mathf.PI * 0.39f);
            Assert.AreEqual(360f, wheels.Rolled, 15f);
        }

        [Test]
        public void OnlyTheWheelsTurnAndTheyStayInTheirPlace()
        {
            Vector3[] before = Corners();
            Drive(0.6f);
            Vector3[] after = Corners();
            int moved = 0;
            for (int i = 0; i < before.Length; i++)
            {
                if (Vector3.Distance(before[i], after[i]) < 0.01f)
                {
                    continue;
                }

                moved++;
                Vector3 at = before[i];
                Assert.Less(at.y, 0.79f, "nothing of the body turns");
                float axle = at.z > 0f ? 2.08f : -1.48f;
                float far = new Vector2(at.y - 0.39f, at.z - axle).magnitude;
                Assert.AreEqual(far, new Vector2(after[i].y - 0.39f, after[i].z - axle).magnitude, 0.01f, "around its own axle");
                Assert.AreEqual(at.x, after[i].x, 0.01f, "not to the side");
            }

            Assert.Greater(moved, 100);
        }

        [Test]
        public void TheTopOfAWheelGoesForward()
        {
            Transform wheel = Bone("FrontLeft");
            Vector3 top = wheel.InverseTransformPoint(wheel.position + 0.3f * Vector3.up);
            Vector3 from = van.transform.InverseTransformPoint(wheel.TransformPoint(top));
            Drive(0.1f);
            Assert.Greater(van.transform.InverseTransformPoint(wheel.TransformPoint(top)).z, from.z + 0.05f);
        }

        [Test]
        public void TheFrontOnesSteerWhereItGoes()
        {
            Transform front = Bone("FrontRight");
            Transform back = Bone("BackRight");
            (Quaternion frontRest, Quaternion backRest) = (front.localRotation, back.localRotation);
            Drive(4f, 50f);
            // What is left without the roll is how the axle points.
            Vector3 Axle(Transform wheel, Quaternion rest) => van.transform.InverseTransformDirection(
                wheel.rotation * Quaternion.Inverse(wheel.parent.rotation * rest) * van.transform.right);
            Assert.Less(Axle(front, frontRest).z, -0.15f, "to the right");
            Assert.AreEqual(0f, Axle(back, backRest).z, 0.01f, "the back ones don't");
        }

        [Test]
        public void ShakingAndAppearingElsewhereDoNotRollThem()
        {
            van.transform.position += 0.02f * Vector3.up;
            wheels.Roll(Frame);
            van.transform.position += 30f * Vector3.forward;
            wheels.Roll(Frame);
            Assert.AreEqual(0f, wheels.Rolled);
        }
    }
}
