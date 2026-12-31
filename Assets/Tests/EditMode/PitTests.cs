using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess.Tests
{
    public sealed class PitTests
    {
        const float Radius = 3f;
        static readonly Vector3 Bottom = new(0f, -2.6f, 0f);

        [TestCase(-4f, 0f, 9f, 0f, true, "someone on the other side")]
        [TestCase(-4f, 0f, 0f, 0f, true, "someone in it")]
        [TestCase(-6f, 0f, 9f, 0f, false, "too far from the edge")]
        [TestCase(-4f, 0f, -9f, 0f, false, "he goes away from it")]
        [TestCase(-4f, 0f, -4f, 9f, false, "he goes past it")]
        [TestCase(-3.5f, 2.4f, 9f, 2.6f, false, "he only touches its side")]
        [TestCase(-4f, 0f, -2.9f, 0f, false, "someone on this side of it")]
        public void HeOnlyFallsInOnTheStraightWayToSomeone(float x, float z, float toX, float toZ, bool falls, string why) =>
            Assert.AreEqual(falls, Pit.IsBefore(Bottom, Radius, new Vector3(x, 0f, z), new Vector3(toX, 0f, toZ)), why);

        [Test]
        public void HeSeesItWhenHeComesDownTheRamp() =>
            Assert.IsFalse(Pit.IsBefore(Bottom, Radius, new Vector3(-4f, -1.8f, 0f), new Vector3(9f, 0f, 0f)));

        [Test]
        public void OnlySomeoneWhoRunsFallsInAndThenHeGoesHome()
        {
            Vector3 home = Vector3.right * 30f;
            var mind = new BigFootMind(() => home, () => 5f);
            Assert.IsFalse(mind.FallIn(Vector3.forward), "he walks around it when he is calm");
            var someone = new List<Sighting> { new() { Id = 1, Position = Vector3.forward * 10f, ShareSeen = 1f, Suspicion = 5f } };
            for (int i = 0; i < 90 && mind.State != BigFootState.Chase; i++)
            {
                mind.Think(1f / 30f, Vector3.zero, false, someone);
            }

            Assert.IsTrue(mind.FallIn(Vector3.forward));
            Assert.AreEqual(BigFootState.InPit, mind.State);
            Assert.IsFalse(mind.HasTarget);
            Assert.IsFalse(mind.Slip(Vector3.zero), "he is already on the ground");
            Assert.IsFalse(mind.ChangePlans(true));
            float seconds = 0f;
            for (; seconds < 20f && mind.State == BigFootState.InPit; seconds += 1f / 30f)
            {
                mind.Think(1f / 30f, Vector3.zero, false, new List<Sighting>());
                Assert.IsTrue(mind.Speed == 0f || mind.State != BigFootState.InPit);
            }

            Assert.That(seconds, Is.InRange(5f, 9f), "long enough for a photo, and to run away");
            Assert.AreEqual(BigFootState.Wander, mind.State);
            Assert.AreEqual(home, mind.Goal);
        }

        [Test]
        public void EveryPitIsDeepAndHeCanWalkOut()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            var pits = Object.FindObjectsByType<Pit>();
            Assert.AreEqual(DontMess.Editor.ForestLayout.Load().pits.Length, pits.Length);
            Assert.IsTrue(NavMesh.SamplePosition(GameObject.Find("/World/BigFootHome").transform.position, out NavMeshHit home, 2f, NavMesh.AllAreas));
            var ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
            foreach (Pit pit in pits)
            {
                Vector3 away = pit.Bottom - pit.transform.forward * (pit.Radius + 1.3f);
                float drop = DontMess.Editor.ForestBuilder.OnGround(ground, new Vector2(away.x, away.z)).y - pit.Bottom.y;
                Assert.That(drop, Is.InRange(1.8f, 3.5f), "deep, opposite its ramp, at " + pit.Bottom);
                Assert.IsTrue(NavMesh.SamplePosition(pit.Bottom, out NavMeshHit bottom, 1.5f, NavMesh.AllAreas), "floor at " + pit.Bottom);
                Assert.Less(Mathf.Abs(bottom.position.y - pit.Bottom.y), 0.6f, "not on the edge, at " + pit.Bottom);
                var path = new NavMeshPath();
                NavMesh.CalculatePath(bottom.position, home.position, NavMesh.AllAreas, path);
                Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, "way out of " + pit.Bottom);
            }

            Assert.IsNull(pits.FirstOrDefault(one => one.Radius < 2f));
        }

        [Test]
        public void HeCanBeLuredStraightIntoEveryPit()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            var ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
            foreach (Pit pit in Object.FindObjectsByType<Pit>())
            {
                int ways = 0;
                for (float turn = 60f; turn <= 300f; turn += 15f)
                {
                    // Not from its ramp, which is in front.
                    Vector3 way = Quaternion.Euler(0f, turn, 0f) * pit.transform.forward;
                    Vector3 from = On(pit.Bottom + way * 9f);
                    if (!NavMesh.SamplePosition(from, out NavMeshHit stands, 0.5f, NavMesh.AllAreas)
                        || !NavMesh.Raycast(stands.position, On(pit.Bottom - way * 4.8f), out NavMeshHit edge, NavMesh.AllAreas))
                    {
                        continue;
                    }

                    Vector3 off = edge.position - pit.Bottom;
                    off.y = 0f;
                    ways += off.magnitude < pit.Radius + 1.9f && edge.position.y - pit.Bottom.y > 1.4f ? 1 : 0;
                }

                Assert.GreaterOrEqual(ways, 4, "free ways to its edge, at " + pit.Bottom);
            }

            Vector3 On(Vector3 place) => DontMess.Editor.ForestBuilder.OnGround(ground, new Vector2(place.x, place.z));
        }
    }
}
