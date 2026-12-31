using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
        public void PlayersFindTheLakeFirstAndTheCabinAtTheOtherEnd()
        {
            float walked = 0f;
            float toTheLake = float.PositiveInfinity;
            for (int i = 1; i < layout.path.Length; i++)
            {
                walked += Vector2.Distance(layout.path[i - 1], layout.path[i]);
                // From there it is next to them.
                if (float.IsInfinity(toTheLake) && layout.LakeShare(layout.path[i]) < 1.6f)
                {
                    toTheLake = walked;
                }
            }

            Assert.Less(toTheLake, walked * 0.45f, "meters to the lake, of " + walked);
            Assert.Greater(layout.cabin.y, layout.half.y * 0.65f, "the cabin in the north");
            Assert.Greater(Vector2.Distance(layout.spawn, layout.cabin), 150f, "a long way to the cabin");
        }

        [Test]
        public void TheLakeIsInSightFromThePath()
        {
            foreach (Vector2 stands in new[] { new Vector2(1f, -47.5f), layout.path[4], layout.path[5] })
            {
                Vector3 eyes = At(stands) + 1.6f * Vector3.up;
                int seen = 0;
                var hidden = new List<string>();
                foreach (Vector2 part in new[] { Vector2.zero, new Vector2(-8f, 4f), new Vector2(-5f, -5f), new Vector2(3f, 5f) })
                {
                    Vector2 at = layout.lake + part;
                    var water = new Vector3(at.x, layout.waterLevel + 0.05f, at.y);
                    if (!Physics.Linecast(eyes, water, out RaycastHit hit, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                    {
                        seen++;
                    }
                    else if (hit.collider.name != "Boat")
                    {
                        hidden.Add(hit.collider.name + " at " + hit.point);
                    }
                }

                // Whoever sees the boat has found the lake too.
                CollectionAssert.IsEmpty(hidden, "in front of the water, seen from " + stands);
                Assert.GreaterOrEqual(seen, 2, "parts of the water that can be seen from " + stands);
            }
        }

        [Test]
        public void BigFootStartsTheDayAtTheLake()
        {
            Transform start = GameObject.Find("/World/BigFootStart").transform;
            var at = new Vector2(start.position.x, start.position.z);
            Assert.That(layout.LakeShare(at), Is.InRange(1.1f, 2f), "on the shore, but dry");
            Assert.Greater(Vector2.Distance(at, layout.spawn), 60f, "not in sight of the van");
            Assert.Greater(Vector2.Distance(at, layout.cabin), 60f, "far from his cabin");
            Assert.AreEqual(3, layout.Shores.Length);
            foreach (Vector2 shore in layout.Shores)
            {
                Assert.Greater(layout.LakeShare(shore), 1.15f, "dry at " + shore);
                AssertWalkable(at, shore, "shore at " + shore);
            }

            AssertWalkable(at, layout.cabin + new Vector2(0.5f, 0f), "his couch");
        }

        [Test]
        public void TheVanHasRoomToTurnAroundWhenItArrives()
        {
            for (float x = -5.5f; x <= 4.5f; x += 1.25f)
            {
                for (float y = -12f; y <= 2f; y += 1f)
                {
                    // Next to it there is only the ground.
                    if (Mathf.Abs(x) < 3.5f && Mathf.Abs(y) < 2f)
                    {
                        continue;
                    }

                    Vector3 feet = At(layout.van + new Vector2(x, y));
                    Assert.IsFalse(Physics.CheckSphere(feet + 1.4f * Vector3.up, 0.6f, 1 << Layers.World, QueryTriggerInteraction.Ignore), "something at " + feet);
                }
            }
        }

        [Test]
        public void NoTreeHidesTheVanWhenItArrives()
        {
            Transform van = GameObject.Find("/World/Van").transform;
            // VanTrips.ArrivalView
            Vector3 camera = van.TransformPoint(new Vector3(5.5f, 0f, 11f));
            var from = new Vector2(camera.x, camera.z);
            foreach (Vector2 to in new[] { layout.van, layout.van + new Vector2(-4f, -4f), layout.van + new Vector2(2f, -12f) })
            {
                foreach (Transform tree in GameObject.Find("/World/Trees").transform)
                {
                    var trunk = new Vector2(tree.position.x, tree.position.z);
                    // Their leaves have no collider.
                    Assert.Greater(ForestLayout.DistanceTo(new[] { from, to }, trunk), 2.4f, "the tree at " + trunk + " is in the way to " + to);
                }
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

        [TestCase("Lake")]
        [TestCase("River")]
        public void TheWaterKnowsHowDeepItIs(string name)
        {
            Transform place = GameObject.Find("/World/" + name).transform;
            Mesh water = place.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] corners = water.vertices;
            Vector2[] shore = water.uv;
            Vector2 half = layout.lakeHalf;
            for (int i = 0; i < corners.Length; i += 7)
            {
                Vector2 at = new Vector2(place.position.x + corners[i].x, place.position.z + corners[i].z);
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
                    // The path ends under the porch, where one walks on the boards and not on the soil.
                    if (Physics.Raycast(feet + Vector3.up * 0.6f, Vector3.down, out RaycastHit floor, 0.6f, 1 << Layers.World,
                        QueryTriggerInteraction.Ignore))
                    {
                        feet = floor.point;
                    }

                    bool blocked = Physics.CheckCapsule(
                        feet + Vector3.up * 0.9f, feet + Vector3.up * 1.4f, 0.4f, 1 << Layers.World, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(blocked, "Something is on the path at " + feet);
                }
            }
        }

        [Test]
        public void NobodyCanLeaveTheForest()
        {
            var middle = new Vector3(0f, 0f, -5f);
            for (int degrees = 0; degrees < 360; degrees++)
            {
                Vector3 way = Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;
                // Low enough for someone who crouches in the river, and higher than anyone can jump.
                foreach (float height in new[] { 0f, 5f, 12f })
                {
                    var ray = new Ray(middle + Vector3.up * height, way);
                    bool closed = Physics.RaycastAll(ray, 260f, 1 << Layers.World).Any(hit => hit.collider.name == "Edge");
                    Assert.IsTrue(closed, "a wall " + degrees + " degrees from north, " + height + " m high");
                }
            }
        }

        [Test]
        public void PlayersTurnAroundBeforeTheEndOfTheRoad()
        {
            var exit = GameObject.Find("/World/ForestExit").GetComponent<ForestExit>();
            Assert.IsFalse(exit.IsLeaving(At(layout.spawn)), "at the start");
            Assert.IsFalse(exit.IsLeaving(At(layout.van - new Vector2(0f, 6f))), "behind the van");
            Assert.IsTrue(exit.IsLeaving(At(new Vector2(4f, layout.turnBack - 1f))), "on the road out");
            // Nothing they could get stuck on when they walk back.
            for (float x = -layout.half.x + 3f; x < layout.half.x; x += 1.5f)
            {
                if (ForestLayout.DistanceTo(layout.road, new Vector2(x, layout.turnBack)) < 5f)
                {
                    // The fences next to the road.
                    continue;
                }

                for (float z = -2.5f; z <= 3f; z += 0.5f)
                {
                    Vector3 feet = At(new Vector2(x, layout.turnBack + z));
                    Assert.IsFalse(Physics.CheckCapsule(feet + Vector3.up * 0.9f, feet + Vector3.up * 1.4f, 0.3f, 1 << Layers.World,
                        QueryTriggerInteraction.Ignore), "something at " + feet);
                }
            }
        }

        [Test]
        public void EveryTreeHasItsImageInTheSamePlace()
        {
            var places = AssetDatabase.LoadAssetAtPath<FarTreePlaces>("Assets/Scenes/Main/FarTrees.asset");
            var images = new HashSet<Vector2>(places.trees.Where(tree => tree.hasModel).Select(tree => new Vector2(tree.at.x, tree.at.z)));
            int models = 0;
            foreach (string group in new[] { "Trees", "TreesOutside" })
            {
                foreach (Transform tree in GameObject.Find("/World/" + group).transform)
                {
                    models++;
                    Assert.IsTrue(images.Contains(new Vector2(tree.position.x, tree.position.z)), "image of the tree at " + tree.position);
                }
            }

            Assert.AreEqual(images.Count, models);
            Assert.Greater(places.trees.Length, models + 500, "trees that are only an image");
            Assert.AreEqual(BlendImport.TreeLevelHeights[^1], places.material.GetFloat("_ModelHeight"), 1e-5f);
        }

        [Test]
        public void OnlyTreesGoAwayWhileTheyAreStillBig()
        {
            int groups = 0;
            foreach (LODGroup group in GameObject.Find("/World").GetComponentsInChildren<LODGroup>())
            {
                groups++;
                bool isTree = group.transform.parent.name.StartsWith("Trees");
                float last = group.GetLODs()[^1].screenRelativeTransitionHeight;
                // Only trees have an image that takes over.
                Assert.LessOrEqual(last, isTree ? BlendImport.TreeLevelHeights[^1] + 1e-4f : 0.0201f, group.transform.parent.name + "/" + group.name);
            }

            Assert.Greater(groups, 1000);
        }

        [Test]
        public void TheChunksOfTheGroundAreTheWholeGround()
        {
            GameObject soil = GameObject.Find("/World/Ground");
            Assert.IsFalse(soil.GetComponent<Renderer>().enabled, "the whole ground is only for the collider");
            Mesh[] chunks = soil.GetComponentsInChildren<MeshFilter>().Where(one => one.gameObject != soil).Select(one => one.sharedMesh).ToArray();
            Assert.Greater(chunks.Length, 100);
            Assert.AreEqual(soil.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0), chunks.Sum(one => one.GetIndexCount(0)));
        }

        [Test]
        public void NothingIsDrawnBehindTheFog()
        {
            Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            Assert.GreaterOrEqual(Camera.main.farClipPlane, RenderSettings.fogEndDistance);
            Assert.Less(Camera.main.farClipPlane, RenderSettings.fogEndDistance + 10f);
            Assert.GreaterOrEqual(layout.outer, RenderSettings.fogEndDistance, "the world ends behind the fog");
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

        [Test]
        public void TreesChangeColorFromWestToEastButMixed()
        {
            const int strips = 6;
            var hues = new List<int>[strips];
            for (int i = 0; i < strips; i++)
            {
                hues[i] = new List<int>();
            }

            foreach (Transform tree in GameObject.Find("/World/Trees").transform)
            {
                var own = new HashSet<string>();
                foreach (Renderer level in tree.GetComponentsInChildren<Renderer>())
                {
                    foreach (Material material in level.sharedMaterials)
                    {
                        if (material.name.StartsWith("Leaves"))
                        {
                            own.Add(material.name);
                        }
                    }
                }

                Assert.AreEqual(1, own.Count, "colors of the tree at " + tree.position);
                float east = Mathf.InverseLerp(-layout.half.x, layout.half.x, tree.position.x);
                hues[Mathf.Min((int)(east * strips), strips - 1)].Add(int.Parse(own.First().Substring("Leaves".Length)));
            }

            for (int i = 0; i < strips; i++)
            {
                // The ends of the gradient have other colors on one side only.
                int fewest = i == 0 || i == strips - 1 ? 4 : 5;
                Assert.GreaterOrEqual(hues[i].Distinct().Count(), fewest, "different colors in strip " + i);
                if (i > 0)
                {
                    // It changes slowly around the cabin, where the forest is green.
                    Assert.Greater(hues[i].Average(), hues[i - 1].Average() + 0.5, "strip " + i + " is further along the gradient");
                    Assert.Less(hues[i].Min(), hues[i - 1].Max(), "strips " + (i - 1) + " and " + i + " share colors");
                }
            }
        }

        [Test]
        public void TheTreesAroundTheVanAndTheCabinAreGreen([Values(true, false)] bool isCabin)
        {
            Vector2 middle = isCabin ? layout.cabin : layout.spawn;
            var greens = new List<bool>();
            foreach (Transform tree in GameObject.Find("/World/Trees").transform)
            {
                if (Vector2.Distance(new Vector2(tree.position.x, tree.position.z), middle) < 20f)
                {
                    Material leaves = tree.GetComponentInChildren<Renderer>().sharedMaterials.First(one => one.name.StartsWith("Leaves"));
                    Color color = leaves.GetColor("_BaseColor");
                    greens.Add(color.g > color.r && color.g > color.b);
                }
            }

            Assert.Greater(greens.Count, 8);
            Assert.Greater(greens.Count(green => green), greens.Count * 0.6f);
        }

        [Test]
        public void ThePaletteDocumentHasEveryColorOfTheForest()
        {
            string document = File.ReadAllText("palette.md");
            string palette = File.ReadAllText("ArtSource/Forest/palette.json");
            MatchCollection colors = Regex.Matches(palette, "\"([0-9A-F]{6})\"");
            Assert.Greater(colors.Count, 30);
            foreach (Match color in colors)
            {
                StringAssert.Contains("#" + color.Groups[1].Value, document);
            }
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
            AssertNoFaceLooksInwards("Assets/Meshes/Environment/AutumnForest-new-meshes/" + model + ".blend");
        }

        [TestCase("Cabin")]
        [TestCase("Couch")]
        [TestCase("TV")]
        [TestCase("YogurtMachine")]
        public void BigFootsHomeIsWholeAndPainted(string model)
        {
            string path = "Assets/Meshes/Environment/" + model + ".blend";
            AssertNoFaceLooksInwards(path);
            foreach (MeshFilter level in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshFilter>())
            {
                // Its shade is in the colors of the vertices. Without them it would be black or flat.
                Color[] paint = level.sharedMesh.colors;
                Assert.AreEqual(level.sharedMesh.vertexCount, paint.Length, level.name);
                Assert.Less(paint.Min(one => one.g), 0.45f, level.name + ": shade in the corners");
                Assert.Greater(paint.Max(one => one.g), 0.68f, level.name + ": light outside");
            }

            Transform placed = GameObject.Find("/World/Cabin").transform;
            placed = model == "Cabin" ? placed : placed.Find(model);
            foreach (Material material in placed.GetComponentsInChildren<Renderer>().SelectMany(one => one.sharedMaterials))
            {
                StringAssert.StartsWith("Assets/Materials/Forest/", AssetDatabase.GetAssetPath(material));
            }
        }

        [Test]
        public void BigFootFitsThroughHisDoor()
        {
            Physics.SyncTransforms();
            Vector3 cabin = GameObject.Find("/World/Cabin").transform.position;
            // From in front of the step to the middle of the cabin. He is 3 m tall.
            for (float z = -7f; z <= 0f; z += 0.25f)
            {
                Vector3 feet = cabin + new Vector3(0f, 0.4f, z);
                Collider[] touched = Physics.OverlapCapsule(feet + 0.8f * Vector3.up, feet + 2.3f * Vector3.up, 0.8f, 1 << Layers.World);
                CollectionAssert.IsEmpty(touched.Select(one => one.name), "at " + z);
            }
        }

        // Once, a player ended up behind something here and couldn't get out for the rest of the match.
        [Test]
        public void NobodyGetsTrappedInTheCabin()
        {
            Physics.SyncTransforms();
            const float step = 0.15f;
            const int columns = 100;
            const int rows = 104;
            const int bodies = (1 << Layers.World) | (1 << 2);
            Vector3 corner = GameObject.Find("/World/Cabin").transform.position + new Vector3(-7.5f, 0f, -9f);
            var free = new bool[columns, rows];
            for (int i = 0; i < columns; i++)
            {
                for (int j = 0; j < rows; j++)
                {
                    Vector3 at = corner + new Vector3(i * step, 0f, j * step);
                    float soil = At(new Vector2(at.x, at.z)).y;
                    bool inside = Mathf.Abs(i * step - 7.5f) < 5.3f && j * step is > 2.6f and < 12.8f;
                    // Above the floor, the step and the grass, but lower than anything that is in the way.
                    at.y = inside ? corner.y + 0.38f : soil + 0.35f;
                    free[i, j] = !Physics.CheckCapsule(at + 0.3f * Vector3.up, at + 1.45f * Vector3.up, 0.29f, bodies, QueryTriggerInteraction.Ignore);
                }
            }

            Assert.IsTrue(free[0, 0], "the corner outside");
            Assert.IsTrue(free[columns / 2, 60], "the middle of the cabin");
            var next = new Queue<(int, int)>();
            var reached = new bool[columns, rows];
            next.Enqueue((0, 0));
            reached[0, 0] = true;
            while (next.Count > 0)
            {
                (int i, int j) = next.Dequeue();
                foreach ((int a, int b) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                {
                    if (a is >= 0 and < columns && b is >= 0 and < rows && free[a, b] && !reached[a, b])
                    {
                        reached[a, b] = true;
                        next.Enqueue((a, b));
                    }
                }
            }

            var trapped = new List<Vector2>();
            for (int i = 0; i < columns; i++)
            {
                for (int j = 0; j < rows; j++)
                {
                    if (free[i, j] && !reached[i, j])
                    {
                        trapped.Add(new Vector2(i * step - 7.5f, j * step - 9f));
                    }
                }
            }

            CollectionAssert.IsEmpty(trapped, "places without a way out, from the middle of the cabin");
        }

        [Test]
        public void BigFootStartsOnTheNavMesh()
        {
            Vector3 home = GameObject.Find("/World/BigFootHome").transform.position;
            Assert.IsTrue(NavMesh.SamplePosition(home, out NavMeshHit hit, 0.5f, NavMesh.AllAreas));
            Assert.Less(Vector3.Distance(home, hit.position), 0.3f);
        }

        static void AssertNoFaceLooksInwards(string path)
        {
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

        [Test]
        public void BushesHideOnlyWhatIsBehindTheirLeaves()
        {
            foreach (Transform bush in GameObject.Find("/World/Bushes").transform)
            {
                var leaves = bush.GetComponent<Collider>();
                Assert.IsTrue(leaves is MeshCollider { convex: true, isTrigger: true }, bush.name + " is as round as it looks");
                Bounds size = leaves.bounds;
                Assert.IsTrue(leaves.Raycast(new Ray(size.center + 10f * Vector3.up, Vector3.down), out _, 20f), "its middle hides something");
                // A box would have leaves there.
                Vector3 corner = size.center + 0.95f * size.extents;
                Assert.Greater(Vector3.Distance(leaves.ClosestPoint(corner), corner), 0.05f, "its corner is empty");
            }
        }
    }
}
