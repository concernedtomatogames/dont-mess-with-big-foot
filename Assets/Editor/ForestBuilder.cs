using System;
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Random = System.Random;

namespace DontMess.Editor
{
    /// <summary>
    /// Places the models in the scene, following <see cref="ForestLayout"/>. The same layout always gives the same forest.
    /// </summary>
    public sealed class ForestBuilder
    {
        const string Models = "Assets/Meshes/Environment/";
        const string ForestModels = Models + "AutumnForest-new-meshes/";
        const string VanModel = "Assets/Meshes/Van.blend";
        const string NavMeshPath = "Assets/Scenes/Main/NavMesh.asset";
        const string GroundCoverPath = "Assets/Scenes/Main/GroundCover.asset";
        const int Trees = 330;
        const int Bushes = 110;
        const int Stumps = 24;
        const int MushroomGroups = 60;
        const int GrassTufts = 11000;
        const int PathStones = 420;
        const int LeavesUnderATree = 9;

        static readonly string[] TreeModels = { "TreeOrangeA", "TreeRedB", "TreeGoldC", "TreeOrangeD" };

        readonly ForestMaterials materials = new();
        readonly List<(Vector2 at, int hue)> planted = new();
        readonly ForestLayout layout = ForestLayout.Load();
        readonly Random random = new(1967);
        readonly List<(Vector2 at, float radius)> taken = new();
        readonly Transform world;
        Collider ground;

        ForestBuilder(Transform world) => this.world = world;

        public static void Build(Transform world)
        {
            var builder = new ForestBuilder(world);
            builder.GroundAndLake();
            builder.Boat();
            builder.Fences();
            builder.Rocks();
            builder.PlantTrees();
            builder.PlantBushes();
            builder.Undergrowth();
            builder.CoverTheGround();
            builder.CabinAndVan();
            builder.Edges();
            builder.BakeNavMesh();
            ForestLight.Apply(builder.materials.Palette);
        }

        /// <summary>The place on the map as a point on the ground of the open scene.</summary>
        public static Vector3 OnGround(Collider ground, Vector2 at)
        {
            var down = new Ray(new Vector3(at.x, 50f, at.y), Vector3.down);
            if (!ground.Raycast(down, out RaycastHit hit, 100f))
            {
                throw new InvalidOperationException("There is no ground at " + at);
            }

            return hit.point;
        }

        Vector3 OnGround(Vector2 at) => OnGround(ground, at);

        void GroundAndLake()
        {
            GameObject soil = Place(world, Models + "Ground.blend", Vector3.zero);
            ground = soil.AddComponent<MeshCollider>();
            // The ground is the biggest thing in the shadow map and nothing is below it.
            soil.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            soil.GetComponent<Renderer>().sharedMaterial = materials.Ground;
            Physics.SyncTransforms();

            GameObject lake = Place(world, Models + "Lake.blend", new Vector3(layout.lake.x, layout.waterLevel, layout.lake.y));
            lake.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            lake.GetComponent<Renderer>().sharedMaterial = materials.Water;
            var shape = new Vector4(layout.lake.x, layout.lake.y, layout.lakeHalf.x, layout.lakeHalf.y);
            materials.Water.SetVector("_Lake", shape);
            materials.Ground.SetVector("_Lake", shape);
            materials.Ground.SetFloat("_WaterLevel", layout.waterLevel);
            // Bigfoot walks around the lake, not across it.
            var area = lake.AddComponent<NavMeshModifierVolume>();
            area.area = NavMesh.GetAreaFromName("Not Walkable");
            area.center = Vector3.zero;
            area.size = new Vector3(layout.lakeHalf.x * 1.5f, 5f, layout.lakeHalf.y * 1.5f);
        }

        /// <summary>Bigfoot's boat, with its bow on the sand and its stern in the water.</summary>
        void Boat()
        {
            // From its middle to where each end rests, and how deep the stern lies. Any deeper and the lake would show inside.
            const float reach = 1.7f;
            const float depth = 0.13f;
            float turn = layout.boat.turn * Mathf.Deg2Rad;
            var ahead = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
            Vector3 bow = OnGround(layout.boat.at + ahead * reach) + Vector3.down * 0.06f;
            var stern = new Vector3(layout.boat.at.x - ahead.x * reach, layout.waterLevel - depth, layout.boat.at.y - ahead.y * reach);

            GameObject boat = Place(world, ForestModels + "Boat.blend", (bow + stern) * 0.5f);
            materials.Dress(boat);
            // The waves would show over its floor, so the water has a hole of the shape of the hull.
            materials.Water.SetVector("_Boat", new Vector4(layout.boat.at.x, layout.boat.at.y, ahead.x, ahead.y));
            // It leans a little, to the side of the oar that rests in the water.
            boat.transform.localRotation = Quaternion.LookRotation(bow - stern) * Quaternion.Euler(0f, 0f, -2.5f);
            // One box for the wide part and one for the bow. The oars don't stop anybody.
            AddHullBox(new Vector3(0f, 0.42f, -0.45f), new Vector3(2.1f, 0.84f, 2.9f));
            AddHullBox(new Vector3(0f, 0.5f, 1.55f), new Vector3(1.3f, 1f, 1.1f));
            taken.Add((layout.boat.at, 2.5f));

            void AddHullBox(Vector3 center, Vector3 size)
            {
                var box = boat.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
            }
        }

        void Rocks()
        {
            Transform rocks = Group("Rocks");
            foreach (Vector2 center in layout.rockGroups)
            {
                // Big enough to hide someone standing, with small ones around that only get in the way.
                for (int i = 0; i < 5; i++)
                {
                    Rock(rocks, center + Scatter(7f), Between(1.4f, 2.4f), Between(2.4f, 3.6f));
                }

                for (int i = 0; i < 8; i++)
                {
                    Rock(rocks, center + Scatter(11f), Between(0.4f, 0.8f), Between(0.5f, 0.9f));
                }
            }

            for (int i = 0; i < 14; i++)
            {
                Rock(rocks, Anywhere(4f), Between(1.2f, 1.9f), Between(2.1f, 3f));
            }
        }

        void Rock(Transform rocks, Vector2 at, float radius, float height)
        {
            if (!Take(at, radius, 0.8f, radius))
            {
                return;
            }

            GameObject rock = Place(rocks, ForestModels + (random.Next(2) == 0 ? "RockA" : "RockB") + ".blend", OnGround(at));
            materials.Dress(rock);
            Bounds size = BestMesh(rock).bounds;
            rock.transform.localRotation = AnyTurn();
            rock.transform.localScale = new Vector3(radius / size.extents.x, height / size.max.y, radius / size.extents.z);
            // Nobody can tell the difference by bumping into it.
            var body = rock.AddComponent<MeshCollider>();
            body.sharedMesh = LastMesh(rock);
            body.convex = true;
        }

        /// <summary>Along the road on both sides of the van, and in a few stretches of the path.</summary>
        void Fences()
        {
            Transform fences = Group("Fences");
            foreach (float side in new[] { -1f, 1f })
            {
                FenceLine(fences, new Vector2(side * 11f, layout.roadY + 3.4f), new Vector2(side, 0f), 6);
            }

            Vector2[] path = layout.path;
            FenceLine(fences, Beside(2, 0.15f, 1f), (path[3] - path[2]).normalized, 2);
            FenceLine(fences, Beside(4, 0.1f, -1f), (path[5] - path[4]).normalized, 2);
            FenceLine(fences, Beside(5, 0.1f, 1f), (path[6] - path[5]).normalized, 2);

            Vector2 Beside(int step, float share, float side)
            {
                Vector2 ahead = (path[step + 1] - path[step]).normalized;
                return Vector2.Lerp(path[step], path[step + 1], share) + new Vector2(-ahead.y, ahead.x) * (side * 2.7f);
            }
        }

        void FenceLine(Transform fences, Vector2 start, Vector2 ahead, int count)
        {
            const float length = 2.5f;
            for (int i = 0; i < count; i++)
            {
                Vector2 at = start + ahead * (length * (i + 0.5f));
                Vector3 from = OnGround(at - ahead * (length * 0.5f));
                Vector3 to = OnGround(at + ahead * (length * 0.5f));
                GameObject fence = Place(fences, ForestModels + "Fence.blend", (from + to) * 0.5f);
                materials.Dress(fence);
                fence.transform.localRotation = Quaternion.FromToRotation(Vector3.right, to - from);
                AddBox(fence);
                taken.Add((at, 1.5f));
            }
        }

        void PlantTrees()
        {
            Transform trees = Group("Trees");
            for (int attempt = 0; attempt < 20000 && planted.Count < Trees; attempt++)
            {
                // The rows past the edge hide the end of the world.
                Vector2 at = Anywhere(1.5f - layout.edgeWidth);
                bool outside = Mathf.Abs(at.x) > layout.half.x + 0.5f || Mathf.Abs(at.y) > layout.half.y + 0.5f;
                if (!Take(at, 0.8f, outside ? 1f : 1.9f, outside ? 1.2f : 2f))
                {
                    continue;
                }

                int hue = HueAt(at);
                planted.Add((at, hue));
                GameObject tree = Place(trees, ForestModels + TreeModels[random.Next(TreeModels.Length)] + ".blend", OnGround(at) + Vector3.down * 0.06f);
                materials.Dress(tree, materials.Leaves[hue]);
                tree.transform.localRotation = AnyTurn();
                float width = Between(0.82f, 1.15f);
                tree.transform.localScale = new Vector3(width, width * Between(0.92f, 1.12f), width);
                if (!outside)
                {
                    var trunk = tree.AddComponent<CapsuleCollider>();
                    trunk.radius = 0.42f;
                    trunk.height = 5f;
                    trunk.center = new Vector3(0f, 2f, 0f);
                }
            }
        }

        /// <summary>
        /// Which color of the palette grows here. It changes from west to east, with the middle one, green, at the cabin. The
        /// limits between colors wander, the colors next to each other mix, and a few trees grow far from their own kind.
        /// </summary>
        int HueAt(Vector2 at)
        {
            // Its own dice, so that changing the colors never moves the trees.
            var dice = new Random(random.Next());
            Vector2 away = at - layout.cabin;
            // From -1 in the west to 1 in the east. It changes slowly at first, so there is a wide green area.
            float side = (away.x + away.y * 0.12f) / layout.half.x;
            float east = 0.5f + 0.5f * Mathf.Sign(side) * Mathf.Pow(Mathf.Abs(side), 1.3f);
            float wander = (Wander(at) - Wander(layout.cabin)) * 0.3f;
            float mix = dice.NextDouble() < 0.14 ? 0.36f : 0.11f;
            // The sum of two dice is near the middle more often than far from it.
            float stray = (float)(dice.NextDouble() + dice.NextDouble() - 1.0) * mix;
            return Mathf.Clamp((int)((east + wander + stray) * materials.Leaves.Length), 0, materials.Leaves.Length - 1);

            static float Wander(Vector2 at) => Mathf.PerlinNoise(at.x * 0.035f + 20f, at.y * 0.035f + 20f);
        }

        void PlantBushes()
        {
            Transform bushes = Group("Bushes");
            int count = 0;
            for (int attempt = 0; attempt < 5000 && count < Bushes; attempt++)
            {
                Vector2 at = Anywhere(3f);
                if (!Take(at, 0.3f, 0.9f, 1.2f))
                {
                    continue;
                }

                count++;
                GameObject bush = Place(bushes, ForestModels + (random.Next(2) == 0 ? "BushGold" : "BushRed") + ".blend", OnGround(at) + Vector3.down * 0.26f);
                // A neighbor of the color of the trees around it, so it stands out a little.
                int hue = Mathf.Clamp(HueAt(at) + random.Next(-1, 2), 0, materials.Leaves.Length - 1);
                materials.Dress(bush, materials.Leaves[hue]);
                bush.layer = Layers.Bush;
                bush.transform.localRotation = AnyTurn();
                bush.transform.localScale = Vector3.one * Between(0.9f, 1.25f);
                AddBox(bush).isTrigger = true;
            }
        }

        void Undergrowth()
        {
            Transform undergrowth = Group("Undergrowth");
            int stumps = 0;
            for (int attempt = 0; attempt < 5000 && stumps < Stumps; attempt++)
            {
                Vector2 at = Anywhere(4f);
                if (!Take(at, 0.6f, 0.8f, 0.8f))
                {
                    continue;
                }

                stumps++;
                GameObject stump = Place(undergrowth, ForestModels + "Stump.blend", OnGround(at));
                materials.Dress(stump);
                stump.transform.localRotation = AnyTurn();
                stump.transform.localScale = Vector3.one * Between(0.9f, 1.3f);
                AddBox(stump);
            }

            // Mushrooms like the foot of a tree.
            int groups = 0;
            for (int attempt = 0; attempt < 5000 && groups < MushroomGroups; attempt++)
            {
                float angle = Between(0f, 2f * Mathf.PI);
                Vector2 at = planted[random.Next(planted.Count)].at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Between(1.3f, 2.2f);
                if (!layout.IsFree(at, 0.3f) || Mathf.Abs(at.x) > layout.half.x || Mathf.Abs(at.y) > layout.half.y)
                {
                    continue;
                }

                groups++;
                GameObject mushrooms = Place(undergrowth, ForestModels + "Mushrooms.blend", OnGround(at));
                materials.Dress(mushrooms, random.Next(5) < 2 ? materials.TanCap : null);
                mushrooms.transform.localRotation = AnyTurn();
                mushrooms.transform.localScale = Vector3.one * Between(0.7f, 1.25f);
            }
        }

        void CoverTheGround()
        {
            var grass = new List<Vector4>();
            float far = layout.edgeWidth - 1f;
            for (int attempt = 0; attempt < GrassTufts * 4 && grass.Count < GrassTufts; attempt++)
            {
                Vector2 at = Anywhere(-far);
                // In clumps, with almost bare ground between them.
                float clump = Mathf.PerlinNoise(at.x * 0.28f + 50f, at.y * 0.28f + 50f);
                if (DirtAt(at) < 0.42f && Between(0.25f, 0.75f) < clump)
                {
                    grass.Add(Spot(at));
                }
            }

            var leaves = new List<Vector4>[materials.Leaves.Length];
            for (int i = 0; i < leaves.Length; i++)
            {
                leaves[i] = new List<Vector4>();
            }

            foreach ((Vector2 tree, int hue) in planted)
            {
                for (int i = 0; i < LeavesUnderATree; i++)
                {
                    float angle = Between(0f, 2f * Mathf.PI);
                    Vector2 at = tree + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Between(0.7f, 4.2f);
                    if (Mathf.Abs(at.x) < layout.half.x + far && Mathf.Abs(at.y) < layout.half.y + far && layout.LakeShare(at) > 1.05f)
                    {
                        leaves[hue].Add(Spot(at));
                    }
                }
            }

            var stones = new List<Vector4>();
            for (int attempt = 0; attempt < 60000 && stones.Count < PathStones; attempt++)
            {
                Vector2 at = Anywhere(0f);
                if (DirtAt(at) > 0.53f && layout.LakeShare(at) > 1.02f)
                {
                    stones.Add(Spot(at));
                }
            }

            // In random order, because GroundCover draws only the first ones of each cell when they are far away.
            Shuffle(grass);
            var kinds = new List<GroundCoverPlaces.Kind> { Kind("GrassTuft", materials.Grass, 0.7f, 1.5f, grass) };
            kinds.Add(Kind("PathStone", materials.Shared("Autumn_Stone"), 0.22f, 0.75f, stones));
            for (int i = 0; i < leaves.Length; i++)
            {
                Shuffle(leaves[i]);
                kinds.Add(Kind("FallenLeaves", materials.Leaves[i], 0.8f, 1.3f, leaves[i]));
            }

            var places = ScriptableObject.CreateInstance<GroundCoverPlaces>();
            places.kinds = kinds.ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(GroundCoverPath));
            AssetDatabase.DeleteAsset(GroundCoverPath);
            AssetDatabase.CreateAsset(places, GroundCoverPath);

            GameObject holder = Group("GroundCover").gameObject;
            holder.SetActive(false);
            Fields.Set(holder.AddComponent<GroundCover>(), "places", places);
            holder.SetActive(true);

            Vector4 Spot(Vector2 at)
            {
                Vector3 point = OnGround(at);
                // Two decimals are enough, and they keep the file small.
                return new Vector4(Round(point.x), Round(point.y), Round(point.z), Round(Between(0f, 1f)));
            }

            static float Round(float value) => Mathf.Round(value * 100f) / 100f;

            static GroundCoverPlaces.Kind Kind(string model, Material material, float smallest, float largest, List<Vector4> at) => new()
            {
                mesh = BestMesh(AssetDatabase.LoadAssetAtPath<GameObject>(ForestModels + model + ".blend")),
                material = material, smallest = smallest, largest = largest, places = at.ToArray(),
            };
        }

        /// <summary>From 0 on the grass to 1 on the dirt, with the edge at 0.5. The ground model says it.</summary>
        float DirtAt(Vector2 at)
        {
            return ground.Raycast(new Ray(new Vector3(at.x, 50f, at.y), Vector3.down), out RaycastHit hit, 100f) ? hit.textureCoord.x : 1f;
        }

        void Shuffle(List<Vector4> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (list[i], list[other]) = (list[other], list[i]);
            }
        }

        static Mesh BestMesh(GameObject model) => model.GetComponentsInChildren<MeshFilter>()[0].sharedMesh;

        static Mesh LastMesh(GameObject model) => model.GetComponentsInChildren<MeshFilter>()[^1].sharedMesh;

        static BoxCollider AddBox(GameObject thing)
        {
            Bounds size = BestMesh(thing).bounds;
            var box = thing.AddComponent<BoxCollider>();
            box.center = size.center;
            box.size = size.size;
            return box;
        }

        void CabinAndVan()
        {
            GameObject cabin = Place(world, Models + "Cabin.blend", OnGround(layout.cabin));
            cabin.AddComponent<MeshCollider>();
            // His couch looks at the TV, and the yogurt machine at whoever comes in.
            Furniture(cabin.transform, "Couch", new Vector3(-3.1f, 0.06f, 0.6f), 90f);
            Furniture(cabin.transform, "TV", new Vector3(3.6f, 0.06f, 0.6f), -90f);
            Furniture(cabin.transform, "YogurtMachine", new Vector3(0.6f, 0.06f, 2.7f), 180f);

            // Parked along the road, with its side to the forest.
            GameObject van = Place(world, VanModel, OnGround(layout.van));
            van.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var body = van.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 1.15f, 0.2f);
            body.size = new Vector3(2.05f, 2.2f, 5.5f);
        }

        static void Furniture(Transform cabin, string model, Vector3 at, float turn)
        {
            GameObject thing = Place(cabin, Models + model + ".blend", at);
            thing.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            thing.AddComponent<BoxCollider>();
        }

        void Edges()
        {
            Transform edges = Group("Edges");
            foreach (float side in new[] { -1f, 1f })
            {
                Wall(new Vector3(side * (layout.half.x + 0.5f), 5f, 0f), new Vector3(1f, 20f, layout.half.y * 2f + 2f));
                Wall(new Vector3(0f, 5f, side * (layout.half.y + 0.5f)), new Vector3(layout.half.x * 2f + 2f, 20f, 1f));
            }

            void Wall(Vector3 at, Vector3 size)
            {
                var wall = new GameObject("Edge") { isStatic = true };
                wall.transform.SetParent(edges, false);
                wall.transform.localPosition = at;
                wall.AddComponent<BoxCollider>().size = size;
            }
        }

        void BakeNavMesh()
        {
            var surface = world.gameObject.AddComponent<NavMeshSurface>();
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.collectObjects = CollectObjects.Children;
            surface.layerMask = 1 << Layers.World;
            surface.BuildNavMesh();
            Directory.CreateDirectory(Path.GetDirectoryName(NavMeshPath));
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }

        /// <summary>Reserves the place if nothing is there yet.</summary>
        bool Take(Vector2 at, float radius, float gap, float reserved)
        {
            if (!layout.IsFree(at, radius))
            {
                return false;
            }

            foreach ((Vector2 other, float otherRadius) in taken)
            {
                if (Vector2.Distance(at, other) < radius + gap + otherRadius)
                {
                    return false;
                }
            }

            taken.Add((at, reserved));
            return true;
        }

        float Between(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

        Quaternion AnyTurn() => Quaternion.Euler(0f, Between(0f, 360f), 0f);

        Vector2 Scatter(float distance) => new(Between(-distance, distance), Between(-distance, distance));

        Vector2 Anywhere(float margin) => new(
            Between(margin - layout.half.x, layout.half.x - margin), Between(margin - layout.half.y, layout.half.y - margin));

        Transform Group(string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(world, false);
            return group;
        }

        static GameObject Place(Transform parent, string model, Vector3 at)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            if (asset == null)
            {
                throw new FileNotFoundException("Missing model. See ArtSource/Props/build_props.py and ArtSource/Forest/refine_meshes.py", model);
            }

            var thing = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            thing.isStatic = true;
            thing.transform.SetParent(parent, false);
            thing.transform.localPosition = at;
            return thing;
        }
    }
}
