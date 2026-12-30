using DontMess.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess.Tests
{
    /// <summary>The map can be played: Bigfoot can go everywhere he needs to, and nothing blocks a place.</summary>
    public class ForestTests
    {
        ForestLayout layout;
        Collider ground;

        [OneTimeSetUp]
        public void OpenTheScene()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            layout = ForestLayout.Load();
            ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
        }

        Vector3 At(Vector2 place) => ForestBuilder.OnGround(ground, place);

        bool OnNavMesh(Vector2 place, float reach, out Vector3 point)
        {
            bool found = NavMesh.SamplePosition(At(place), out NavMeshHit hit, reach, NavMesh.AllAreas);
            point = hit.position;
            return found;
        }

        void AssertWalkable(Vector2 from, Vector2 to, string what)
        {
            Assert.IsTrue(OnNavMesh(from, 2f, out Vector3 start), what + ": no way to stand at the start");
            Assert.IsTrue(OnNavMesh(to, 2f, out Vector3 end), what + ": no way to stand at the end");
            var path = new NavMeshPath();
            NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path);
            Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, what);
        }

        [Test]
        public void BigFootCanWalkFromHisCouchToEveryPlace()
        {
            Vector2 home = layout.cabin + new Vector2(0.5f, 0f);
            AssertWalkable(home, layout.spawn, "van");
            AssertWalkable(home, layout.lake - new Vector2(layout.lakeHalf.x * 1.15f, 0f), "lake shore");
            foreach (Vector2 rocks in layout.rockGroups)
            {
                AssertWalkable(home, rocks + new Vector2(0f, -12f), "rocks at " + rocks);
            }
        }

        [Test]
        public void EveryPitHasAWayOut()
        {
            foreach (ForestLayout.Pit pit in layout.pits)
            {
                Assert.Less(At(pit.center).y, -2f, "depth of the pit at " + pit.center);
                AssertWalkable(pit.center, layout.cabin, "pit at " + pit.center);
            }
        }

        [Test]
        public void BigFootDoesNotWalkOnTheLake()
        {
            Assert.IsFalse(OnNavMesh(layout.lake, 3f, out _));
        }

        [Test]
        public void ThePathIsClearForAPhotographer()
        {
            for (int i = 1; i < layout.path.Length; i++)
            {
                for (float share = 0f; share <= 1f; share += 0.1f)
                {
                    Vector3 feet = At(Vector2.Lerp(layout.path[i - 1], layout.path[i], share));
                    bool blocked = Physics.CheckCapsule(
                        feet + Vector3.up * 0.9f, feet + Vector3.up * 1.4f, 0.4f, 1 << Layers.World, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(blocked, "Something is on the path at " + feet);
                }
            }
        }

        [Test]
        public void LayersMatchTheProjectSettings()
        {
            Assert.AreEqual(Layers.Photographer, LayerMask.NameToLayer("Photographer"));
            Assert.AreEqual(Layers.BigFoot, LayerMask.NameToLayer("BigFoot"));
            Assert.AreEqual(Layers.Bush, LayerMask.NameToLayer("Bush"));
        }
    }
}
