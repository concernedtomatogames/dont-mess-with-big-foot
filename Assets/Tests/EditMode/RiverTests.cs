using System.Linq;
using NUnit.Framework;
using DontMess.Editor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class RiverTests
    {
        River river;
        Collider ground;
        ForestLayout layout;

        [OneTimeSetUp]
        public void OpenTheForest()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            Physics.SyncTransforms();
            river = Object.FindAnyObjectByType<River>();
            ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
            layout = ForestLayout.Load();
        }

        // Where players can be: not under the mountain, and not where they turn around in the south.
        float[] Heights() => Enumerable.Range(0, 200).Select(i => layout.turnBack + 4f + i * 3f).TakeWhile(y => y < layout.half.y - 12f).ToArray();

        Vector3 Ground(float x, float y)
        {
            Assert.IsTrue(ground.Raycast(new Ray(new Vector3(x, 40f, y), Vector3.down), out RaycastHit hit, 80f), "ground at " + x + ", " + y);
            return hit.point;
        }

        /// <summary>From the bank to the east, until the water is too deep.</summary>
        Vector3 WalkIn(float y)
        {
            for (float x = layout.half.x - 4f; x < layout.half.x + 30f; x += 0.1f)
            {
                Vector3 feet = Ground(x, y);
                if (river.IsIn(feet))
                {
                    return feet;
                }
            }

            Assert.Fail("nobody gets wet at " + y);
            return default;
        }

        [Test]
        public void ItThrowsEveryoneOutBeforeTheWall()
        {
            foreach (float y in Heights())
            {
                Vector3 feet = WalkIn(y);
                // A body is half a meter wide, and someone who runs or jumps goes on for a bit.
                bool isFree = !Physics.Raycast(feet + Vector3.up, Vector3.right, out RaycastHit wall, 3f, 1 << Layers.World, QueryTriggerInteraction.Ignore);
                Assert.IsTrue(isFree, "no wall near the shore at " + feet + ", but there is " + (wall.collider != null ? wall.collider.name : ""));
            }
        }

        [Test]
        public void TheShoreIsDryNearAndOnThisSide([Values(0f, 2f, 4f)] float deeper)
        {
            foreach (float y in Heights())
            {
                Vector3 edge = WalkIn(y);
                Vector3 from = Ground(edge.x + deeper, y);
                Vector3 shore = river.ShoreFrom(from);
                Assert.Greater(shore.y, river.Level + 0.05f, "dry, from " + from);
                Assert.Less(shore.x, edge.x, "on the side of the forest, from " + from);
                Assert.Less(Vector3.Distance(from, shore), 16f, "near, from " + from);
                Assert.IsFalse(river.IsIn(shore), "out of the water, from " + from);
                Assert.IsFalse(Physics.CheckCapsule(shore + Vector3.up * 0.8f, shore + Vector3.up * 1.4f, 0.4f, 1 << Layers.World,
                    QueryTriggerInteraction.Ignore), "room to land, from " + from);
            }
        }

        [Test]
        public void PhotosDoNotStayInTheWater()
        {
            foreach (float y in Heights())
            {
                Vector3 from = WalkIn(y) + Vector3.right;
                Assert.Greater(river.OutOfWater(from).y, river.Level, "from " + from);
            }
        }

        [Test]
        public void TheForestIsNotWater()
        {
            foreach (float y in Heights())
            {
                for (float x = 60f; x < layout.half.x - 2f; x += 3f)
                {
                    Vector3 place = Ground(x, y);
                    Assert.IsFalse(river.IsIn(place), "at " + place);
                    Assert.AreEqual(place, river.OutOfWater(place), "a photo stays where it falls, at " + place);
                }
            }
        }
    }
}
