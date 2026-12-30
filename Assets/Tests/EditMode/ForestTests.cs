using System.Collections.Generic;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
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
        public void TheWaterKnowsHowDeepItIs()
        {
            Mesh water = GameObject.Find("/World/Lake").GetComponent<MeshFilter>().sharedMesh;
            Vector3[] corners = water.vertices;
            Vector2[] shore = water.uv;
            Vector2 half = layout.lakeHalf;
            for (int i = 0; i < corners.Length; i += 7)
            {
                Vector2 at = layout.lake + new Vector2(corners[i].x, corners[i].z);
                Assert.AreEqual(layout.waterLevel - At(at).y, shore[i].x, 0.02f, "depth at " + at);
                Assert.AreEqual(shore[i].x > 0f, shore[i].y > 0f, "side of the shore at " + at);
                Assert.Less(Mathf.Abs(shore[i].y), half.y, "distance to the shore at " + at);
            }
        }

        [Test]
        public void TheWavesNeverReachTheEndOfTheWater()
        {
            var lake = GameObject.Find("/World/Lake").GetComponent<MeshRenderer>();
            Mesh water = lake.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] corners = water.vertices;
            Vector2[] shore = water.uv;
            int[] triangles = water.triangles;
            // Only the triangles on the border have an edge that no other one shares.
            var edges = new Dictionary<(Vector3, Vector3), float>();
            for (int i = 0; i < triangles.Length; i++)
            {
                int a = triangles[i];
                int b = triangles[i % 3 == 2 ? i - 2 : i + 1];
                if (!edges.Remove((corners[b], corners[a])))
                {
                    edges.Add((corners[a], corners[b]), Mathf.Max(shore[a].x, shore[b].x));
                }
            }

            Assert.Greater(edges.Count, 20);
            float highest = lake.sharedMaterial.GetFloat("_ShoreWave");
            foreach (KeyValuePair<(Vector3, Vector3), float> edge in edges)
            {
                Assert.Less(edge.Value, -highest, "water at the border, " + edge.Key.Item1);
            }
        }

        [Test]
        public void TheBoatRestsOnTheSandWithItsSternInTheWater()
        {
            Transform boat = GameObject.Find("/World/Boat").transform;
            float water = GameObject.Find("/World/Lake").transform.position.y;
            Vector3 bow = boat.TransformPoint(new Vector3(0f, 0.08f, 1.7f));
            Vector3 stern = boat.TransformPoint(new Vector3(0f, 0.04f, -1.7f));
            Assert.AreEqual(At(new Vector2(bow.x, bow.z)).y, bow.y, 0.12f, "bow on the sand");
            Assert.Less(stern.y, water, "stern in the water");
            Assert.Less(At(new Vector2(stern.x, stern.z)).y, stern.y, "stern above the bottom of the lake");
            float blade = boat.TransformPoint(new Vector3(2.35f, -0.03f, 0.42f)).y;
            Assert.AreEqual(water, blade, 0.08f, "blade of the oar in the water");
            // The water is a flat sheet, so it would show over the boards of the floor.
            foreach (float side in new[] { -0.7f, 0.7f })
            {
                Assert.Greater(boat.TransformPoint(new Vector3(side, 0.22f, -1.6f)).y, water, "floor above the water");
            }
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
        public void TheFogHasTheColorOfTheSky()
        {
            Assert.IsTrue(RenderSettings.fog);
            // The sky has an HDR color, which is already linear. Unity converts the one of the fog when it draws.
            Color horizon = RenderSettings.skybox.GetColor("_Horizon");
            Color fog = RenderSettings.fogColor.linear;
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(horizon[i], fog[i], 0.01f, "channel " + i);
            }
        }

        [Test]
        public void TheForestHasSeveralKindsOfTrees()
        {
            var kinds = new HashSet<Mesh>();
            foreach (Transform tree in GameObject.Find("/World/Trees").transform)
            {
                kinds.Add(tree.GetComponentInChildren<MeshFilter>().sharedMesh);
            }

            Assert.GreaterOrEqual(kinds.Count, 3);
        }

        // Unity doesn't draw the back of a face, so one that looks inwards is a hole. Blender doesn't show it.
        [TestCase("TreeOrangeA")]
        [TestCase("TreeRedB")]
        [TestCase("TreeGoldC")]
        [TestCase("TreeOrangeD")]
        [TestCase("BushGold")]
        [TestCase("BushRed")]
        [TestCase("RockA")]
        [TestCase("RockB")]
        [TestCase("Boat")]
        public void NoFaceLooksInwards(string model)
        {
            string path = "Assets/Meshes/Environment/AutumnForest-new-meshes/" + model + ".blend";
            foreach (MeshFilter level in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = level.sharedMesh;
                Vector3[] corners = mesh.vertices;
                Vector3[] normals = mesh.normals;
                int[] triangles = mesh.triangles;
                int wrong = 0;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    (int a, int b, int c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
                    Vector3 face = Vector3.Cross(corners[b] - corners[a], corners[c] - corners[a]);
                    // Slivers are too small to see and have no clear direction.
                    if (face.magnitude > 0.0005f && Vector3.Dot(face.normalized, (normals[a] + normals[b] + normals[c]).normalized) < -0.1f)
                    {
                        wrong++;
                    }
                }

                Assert.AreEqual(0, wrong, level.name);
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
