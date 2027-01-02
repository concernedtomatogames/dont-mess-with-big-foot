using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace DontMess.Editor
{
    /// <summary>
    /// Places the models in the scene, following <see cref="ForestLayout"/>. The same layout always gives the same forest.
    /// </summary>
    public sealed class ForestBuilder
    {
        /// <summary>Unity's own layer. It stops bodies, but nothing that looks or flies: those only ask for the world.</summary>
        const int IgnoreRaycast = 2;
        const string Models = "Assets/Meshes/Environment/";
        internal const string ForestModels = Models + "AutumnForest-new-meshes/";
        const string VanModel = "Assets/Meshes/Van.blend";
        const string GardenModel = Models + "Garden.blend";
        /// <summary>Its middle, from the cabin.</summary>
        static readonly Vector2 GardenPlace = new(-9.8f, -0.6f);
        const string NavMeshPath = "Assets/Scenes/Main/NavMesh.asset";
        const string GroundCoverPath = "Assets/Scenes/Main/GroundCover.asset";
        const string FarTreesPath = "Assets/Scenes/Main/FarTrees.asset";
        const int Trees = 1020;
        const int TreesOutside = 2100;
        const int Bushes = 380;
        const int Stumps = 60;
        const int Logs = 60;
        const int LoneRocks = 60;
        const int MushroomGroups = 180;
        const int GrassTufts = 34000;
        const int PathStones = 1200;
        /// <summary>Trees further than this from the players are always images.</summary>
        const float ModelsOutside = 55f;
        /// <summary>Small things go away when they fill less than this part of the screen's height, on Medium.</summary>
        const float SmallestOnScreen = 0.02f;
        const int LeavesUnderATree = 9;

        static readonly string[] TreeModels = { "TreeOrangeA", "TreeRedB", "TreeGoldC", "TreeOrangeD" };

        readonly ForestMaterials materials = new();
        readonly List<(Vector2 at, int hue)> planted = new();
        readonly List<FarTreePlaces.Tree> farTrees = new();
        readonly ForestLayout layout = ForestLayout.Load();
        readonly Random random = new(1967);
        readonly List<(Vector2 at, float radius)> taken = new();
        readonly Transform world;
        Collider ground;

        ForestBuilder(Transform world) => this.world = world;

        public static void Build(Transform world)
        {
            var builder = new ForestBuilder(world);
            builder.GroundAndWater();
            builder.Boat();
            builder.Fences();
            builder.Landmarks();
            builder.Rocks();
            builder.FallenLogs();
            builder.PlantTrees();
            builder.PlantTreesOutside();
            builder.ShowFarTrees();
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
            var down = new Ray(new Vector3(at.x, 150f, at.y), Vector3.down);
            if (!ground.Raycast(down, out RaycastHit hit, 250f))
            {
                throw new InvalidOperationException("There is no ground at " + at);
            }

            return hit.point;
        }

        Vector3 OnGround(Vector2 at) => OnGround(ground, at);

        void GroundAndWater()
        {
            GameObject soil = Place(world, Models + "Ground.blend", Vector3.zero);
            ground = soil.AddComponent<MeshCollider>();
            // The ground is the biggest thing in the shadow map and nothing is below it.
            foreach (Renderer part in soil.GetComponentsInChildren<Renderer>())
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                part.sharedMaterial = materials.Ground;
            }

            Physics.SyncTransforms();

            GameObject lake = Place(world, Models + "Lake.blend", new Vector3(layout.lake.x, layout.waterLevel, layout.lake.y));
            lake.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            lake.GetComponent<Renderer>().sharedMaterial = materials.Water;
            var shape = new Vector4(layout.lake.x, layout.lake.y, layout.lakeHalf.x, layout.lakeHalf.y);
            materials.Water.SetVector("_Lake", shape);
            materials.Ground.SetFloat("_WaterLevel", layout.waterLevel);
            // Bigfoot walks around the lake, not across it.
            var area = lake.AddComponent<NavMeshModifierVolume>();
            area.area = NavMesh.GetAreaFromName("Not Walkable");
            area.center = Vector3.zero;
            area.size = new Vector3(layout.lakeHalf.x * 1.5f, 5f, layout.lakeHalf.y * 1.5f);

            GameObject river = Place(world, Models + "River.blend", new Vector3(0f, layout.waterLevel, 0f));
            river.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            river.GetComponent<Renderer>().sharedMaterial = materials.River;
            // Very long, so that its waves always go to the sides. The boat is somewhere else.
            materials.River.SetVector("_Lake", new Vector4(layout.river[0].x, 0f, layout.riverHalf, 5000f));
            materials.River.SetVector("_Boat", new Vector4(9999f, 9999f, 0f, 1f));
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
                for (int i = 0; i < 6; i++)
                {
                    Rock(rocks, center + Scatter(7f), Between(1.4f, 2.6f), Between(2.4f, 4f));
                }

                for (int i = 0; i < 8; i++)
                {
                    Rock(rocks, center + Scatter(11f), Between(0.4f, 0.8f), Between(0.5f, 0.9f));
                }
            }

            for (int i = 0; i < LoneRocks; i++)
            {
                Rock(rocks, NearTheCabinMoreOften(), Between(1.2f, 2.2f), Between(2.1f, 3.4f));
            }

            // A row of them along the cliff, so nobody runs into nothing.
            for (float y = -layout.half.y; y < layout.half.y; y += Between(1.8f, 3.2f))
            {
                float radius = Between(0.6f, 1.2f);
                PlaceRock(rocks, new Vector2(CliffEdge(y) + 1.4f, y), radius, Between(0.7f, 1.3f));
            }
        }

        /// <summary>Where the ground starts to fall in the west.</summary>
        float CliffEdge(float y)
        {
            float x = layout.cliff + 11f;
            float level = OnGround(new Vector2(x, y)).y;
            while (OnGround(new Vector2(x, y)).y > level - 3f)
            {
                x -= 0.25f;
            }

            return x;
        }

        /// <summary>Where the mountain gets too steep, in the north.</summary>
        float MountainFoot(float x)
        {
            float y = layout.mountain - 9f;
            float level = OnGround(new Vector2(x, y)).y;
            while (OnGround(new Vector2(x, y)).y < level + 4f)
            {
                y += 0.25f;
            }

            return y;
        }

        /// <summary>One of three times close to his cabin, so there is always something to hide behind there.</summary>
        Vector2 NearTheCabinMoreOften()
        {
            if (random.Next(3) > 0)
            {
                return Anywhere(4f);
            }

            while (true)
            {
                float angle = Between(0f, 2f * Mathf.PI);
                Vector2 at = layout.cabin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Between(13f, 42f);
                // Not on the mountain behind it.
                if (at.y < layout.half.y - 4f)
                {
                    return at;
                }
            }
        }

        void Landmarks()
        {
            Transform landmarks = Group("Landmarks");
            foreach (ForestLayout.Landmark landmark in layout.landmarks)
            {
                Transform group = new GameObject(landmark.kind).transform;
                group.SetParent(landmarks, false);
                Vector2 at = landmark.at;
                switch (landmark.kind)
                {
                    case "StandingStones":
                        foreach ((float way, float radius, float height) in new[] { (20f, 1.3f, 6.2f), (140f, 1.1f, 4.8f), (265f, 1f, 3.7f) })
                        {
                            PlaceRock(group, at + Around(way, 2.7f), radius, height);
                        }

                        taken.Add((at, 5f));
                        break;
                    case "GiantBoulder":
                        PlaceRock(group, at, 4.2f, 5.6f);
                        PlaceRock(group, at + Around(75f, 5.2f), 1.3f, 1.8f);
                        PlaceRock(group, at + Around(200f, 5.4f), 0.9f, 1.1f);
                        taken.Add((at, 6.5f));
                        break;
                    case "GiantStump":
                        GameObject stump = Place(group, ForestModels + "Stump.blend", OnGround(at) + Vector3.down * 0.3f);
                        materials.Dress(stump);
                        stump.transform.localRotation = AnyTurn();
                        stump.transform.localScale = new Vector3(4.2f, 4.6f, 4.2f);
                        stump.AddComponent<MeshCollider>();
                        taken.Add((at, 5f));
                        break;
                    case "MushroomRing":
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 foot = OnGround(at + Around(i * 45f + Between(-9f, 9f), Between(2.8f, 3.4f)));
                            GameObject mushrooms = Place(group, ForestModels + "Mushrooms.blend", foot);
                            materials.Dress(mushrooms, i % 3 == 1 ? materials.TanCap : null);
                            mushrooms.transform.localRotation = AnyTurn();
                            mushrooms.transform.localScale = Vector3.one * Between(2.2f, 4f);
                            mushrooms.AddComponent<MeshCollider>();
                        }

                        taken.Add((at, 5f));
                        break;
                    case "LogPile":
                        float turn = Between(0f, 180f);
                        Vector3 middle = OnGround(at);
                        Quaternion along = Quaternion.Euler(0f, turn, 0f);
                        foreach ((float side, float up) in new[] { (-1.05f, 0f), (0f, 0f), (1.05f, 0f), (-0.52f, 0.82f), (0.52f, 0.82f), (0f, 1.62f) })
                        {
                            GameObject log = Place(group, ForestModels + "LogCut.blend", middle + along * new Vector3(Between(-0.25f, 0.25f), up, side));
                            materials.Dress(log);
                            log.transform.localRotation = along * Quaternion.Euler(0f, random.Next(2) * 180f, 0f);
                            AddBox(log);
                        }

                        taken.Add((at, 4f));
                        break;
                    default:
                        throw new ArgumentException("Unknown landmark in layout.json: " + landmark.kind);
                }
            }

            static Vector2 Around(float way, float distance) =>
                new Vector2(Mathf.Cos(way * Mathf.Deg2Rad), Mathf.Sin(way * Mathf.Deg2Rad)) * distance;
        }

        void FallenLogs()
        {
            Transform logs = Group("Logs");
            int count = 0;
            for (int attempt = 0; attempt < 5000 && count < Logs; attempt++)
            {
                Vector2 at = NearTheCabinMoreOften();
                if (!Take(at, 3f, 0.4f, 2.4f))
                {
                    continue;
                }

                count++;
                float way = Between(0f, 2f * Mathf.PI);
                float size = Between(0.9f, 1.35f);
                Vector2 half = new Vector2(Mathf.Cos(way), Mathf.Sin(way)) * (2f * size);
                // It lies on the ground at both ends.
                (Vector3 from, Vector3 to) = (OnGround(at - half), OnGround(at + half));
                GameObject log = Place(logs, ForestModels + (random.Next(3) > 0 ? "LogRoots" : "LogCut") + ".blend", (from + to) * 0.5f);
                materials.Dress(log);
                log.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(to - from, Vector3.up), Vector3.up);
                log.transform.localRotation = Quaternion.FromToRotation(log.transform.localRotation * Vector3.right, to - from) * log.transform.localRotation;
                log.transform.localScale = Vector3.one * size;
                var body = log.AddComponent<MeshCollider>();
                body.sharedMesh = LastMesh(log);
            }
        }

        void Rock(Transform rocks, Vector2 at, float radius, float height)
        {
            if (Take(at, radius, 0.8f, radius))
            {
                PlaceRock(rocks, at, radius, height);
            }
        }

        void PlaceRock(Transform rocks, Vector2 at, float radius, float height)
        {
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

        /// <summary>Along the road, and in a few stretches of the path.</summary>
        void Fences()
        {
            Transform fences = Group("Fences");
            Line(layout.road, 1, 0.05f, 1f, 3.9f, 2);
            Line(layout.road, 1, 0.05f, -1f, 3.9f, 2);
            Line(layout.path, 1, 0.15f, 1f, 2.7f, 3);
            Line(layout.path, 3, 0.2f, -1f, 2.7f, 3);
            Line(layout.path, 5, 0.1f, 1f, 2.7f, 2);
            Line(layout.path, 6, 0.1f, -1f, 2.7f, 2);
            // The last stretch before the cabin.
            Line(layout.path, layout.path.Length - 5, 0.2f, 1f, 2.7f, 3);

            void Line(Vector2[] way, int step, float share, float side, float distance, int count)
            {
                Vector2 ahead = (way[step + 1] - way[step]).normalized;
                FenceLine(fences, Vector2.Lerp(way[step], way[step + 1], share) + new Vector2(-ahead.y, ahead.x) * (side * distance), ahead, count);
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
            for (int attempt = 0; attempt < 60000 && planted.Count < Trees; attempt++)
            {
                Vector2 at = Anywhere(1.5f);
                if (at.y > layout.turnBack && Take(at, 0.8f, 1.9f, 2f))
                {
                    planted.Add((at, PlantTree(trees, at, true)));
                }
            }
        }

        /// <summary>
        /// Past the limits, as far as anyone can see: over the river, down in the valley and along the road. Nobody can touch
        /// them, and the ones that are never close are only an image.
        /// </summary>
        void PlantTreesOutside()
        {
            Transform trees = Group("TreesOutside");
            int count = 0;
            for (int attempt = 0; attempt < 60000 && count < TreesOutside; attempt++)
            {
                Vector2 at = Anywhere(6f - layout.outer);
                float away = Mathf.Max(Mathf.Abs(at.x) - layout.half.x, layout.turnBack - at.y);
                // Fewer where they are only a shape in the fog.
                if (away < 3f || at.y > layout.mountain || (away > ModelsOutside && random.Next(5) < 2) || !layout.IsFree(at, 0.8f)
                    || !GroundAt(at, out RaycastHit ground) || ground.textureCoord.y < -0.1f || ground.normal.y < 0.85f || !Take(at, 0.8f, 1.6f, 2f))
                {
                    continue;
                }

                count++;
                PlantTree(away < ModelsOutside ? trees : null, at, false);
            }
        }

        /// <summary>Without a parent, it is only an image. Returns its color.</summary>
        int PlantTree(Transform trees, Vector2 at, bool stops)
        {
            int hue = HueAt(at);
            int model = random.Next(TreeModels.Length);
            float width = Between(0.82f, 1.15f);
            float height = width * Between(0.92f, 1.12f);
            Quaternion turn = AnyTurn();
            Vector3 foot = OnGround(at) + Vector3.down * 0.06f;
            farTrees.Add(new FarTreePlaces.Tree
            {
                at = foot, turn = turn.eulerAngles.y, width = width, height = height, model = model, color = hue, hasModel = trees != null,
            });
            if (trees == null)
            {
                return hue;
            }

            GameObject tree = Place(trees, ForestModels + TreeModels[model] + ".blend", foot);
            materials.Dress(tree, materials.Leaves[hue]);
            tree.transform.localRotation = turn;
            tree.transform.localScale = new Vector3(width, height, width);
            if (stops)
            {
                var trunk = tree.AddComponent<CapsuleCollider>();
                trunk.radius = 0.42f;
                trunk.height = 5f;
                trunk.center = new Vector3(0f, 2f, 0f);
            }

            return hue;
        }

        void ShowFarTrees()
        {
            GameObject[] models = Array.ConvertAll(TreeModels, one => AssetDatabase.LoadAssetAtPath<GameObject>(ForestModels + one + ".blend"));
            TreeImages.Bake(models);
            materials.TreeImages.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TreeImages.ColorPath));
            materials.TreeImages.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TreeImages.NormalPath));
            materials.TreeImages.SetFloat("_Sides", TreeImages.Sides);
            materials.TreeImages.SetFloat("_Models", models.Length);
            materials.TreeImages.SetFloat("_Bottom", TreeImages.Bottom);
            materials.TreeImages.SetFloat("_ModelHeight", BlendImport.TreeLevelHeights[^1]);

            var places = ScriptableObject.CreateInstance<FarTreePlaces>();
            places.material = materials.TreeImages;
            places.imageSizes = Array.ConvertAll(models, one => TreeImages.SizeOf(BestMesh(one)));
            places.modelSizes = Array.ConvertAll(models, one => one.GetComponent<LODGroup>().size);
            places.colors = Array.ConvertAll(materials.Palette.trees, ForestPalette.Parse);
            places.trees = farTrees.ToArray();
            Save(places, FarTreesPath);

            GameObject holder = Group("FarTrees").gameObject;
            holder.SetActive(false);
            Fields.Set(holder.AddComponent<FarTrees>(), "places", places);
            holder.SetActive(true);
        }

        static void Save(Object asset, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
        }

        /// <summary>
        /// Which color of the palette grows here. It changes from west to east, with the middle one, green, all the way from the
        /// van to the cabin. The limits between colors wander, the colors next to each other mix, and a few trees grow far from
        /// their own kind.
        /// </summary>
        int HueAt(Vector2 at)
        {
            // Its own dice, so that changing the colors never moves the trees.
            var dice = new Random(random.Next());
            // The straight way from the van to the cabin, at this latitude.
            var middle = new Vector2(Mathf.Lerp(layout.van.x, layout.cabin.x, Mathf.InverseLerp(layout.van.y, layout.cabin.y, at.y)), at.y);
            // From -1 in the west to 1 in the east. It changes slowly at first, so there is a wide green area.
            float side = (at.x - middle.x) / layout.half.x;
            float east = 0.5f + 0.5f * Mathf.Sign(side) * Mathf.Pow(Mathf.Abs(side), 1.3f);
            float wander = (Wander(at) - Wander(middle)) * 0.3f;
            float mix = dice.NextDouble() < 0.14 ? 0.36f : 0.11f;
            // The sum of two dice is near the middle more often than far from it.
            float stray = (float)(dice.NextDouble() + dice.NextDouble() - 1.0) * mix;
            return Mathf.Clamp((int)((east + wander + stray) * materials.Leaves.Length), 0, materials.Leaves.Length - 1);

            static float Wander(Vector2 at) => Mathf.PerlinNoise(at.x * 0.02f + 20f, at.y * 0.02f + 20f);
        }

        void PlantBushes()
        {
            Transform bushes = Group("Bushes");
            int count = 0;
            for (int attempt = 0; attempt < 20000 && count < Bushes; attempt++)
            {
                Vector2 at = NearTheCabinMoreOften();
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
                Fit(bush);
            }
        }

        /// <summary>Its hiding place is as round as its leaves. The corners of a box would hide him behind nothing.</summary>
        internal static void Fit(GameObject bush)
        {
            var leaves = bush.AddComponent<MeshCollider>();
            leaves.sharedMesh = BestMesh(bush);
            leaves.convex = true;
            leaves.isTrigger = true;
        }

        /// <summary>Solid, with the shape of its simplest model.</summary>
        internal static void AddCollider(GameObject thing) => thing.AddComponent<MeshCollider>().sharedMesh = LastMesh(thing);

        /// <summary>For the bushes of a scene that still have boxes, so the forest doesn't have to be built again.</summary>
        public static void FitBushes(Transform world)
        {
            foreach (BoxCollider box in world.Find("Bushes").GetComponentsInChildren<BoxCollider>())
            {
                GameObject bush = box.gameObject;
                Object.DestroyImmediate(box);
                Fit(bush);
            }
        }

        void Undergrowth()
        {
            Transform undergrowth = Group("Undergrowth");
            int stumps = 0;
            for (int attempt = 0; attempt < 20000 && stumps < Stumps; attempt++)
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
                HideWhenSmall(stump);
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
                HideWhenSmall(mushrooms);
            }
        }

        void CoverTheGround()
        {
            var grass = new List<Vector4>();
            const float far = 9f;
            for (int attempt = 0; attempt < GrassTufts * 4 && grass.Count < GrassTufts; attempt++)
            {
                Vector2 at = Anywhere(-far);
                // In clumps, with almost bare ground between them.
                float clump = Mathf.PerlinNoise(at.x * 0.28f + 50f, at.y * 0.28f + 50f);
                if (GroundAt(at, out RaycastHit hit) && hit.textureCoord.x < 0.42f && hit.textureCoord.y > -0.1f && Between(0.25f, 0.75f) < clump)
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
                    if (layout.LakeShare(at) > 1.05f && LayoutIsDry(at))
                    {
                        leaves[hue].Add(Spot(at));
                    }
                }
            }

            var stones = new List<Vector4>();
            for (int attempt = 0; attempt < 120000 && stones.Count < PathStones; attempt++)
            {
                Vector2 at = Anywhere(0f);
                if (GroundAt(at, out RaycastHit hit) && hit.textureCoord.x > 0.53f && layout.LakeShare(at) > 1.02f && LayoutIsDry(at))
                {
                    stones.Add(Spot(at));
                }
            }

            foreach (List<Vector4> places_ in leaves.Append(grass).Append(stones))
            {
                places_.RemoveAll(one => IsBuiltOn(layout, one));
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
            Save(places, GroundCoverPath);

            GameObject holder = Group("GroundCover").gameObject;
            holder.SetActive(false);
            Fields.Set(holder.AddComponent<GroundCover>(), "places", places);
            holder.SetActive(true);

            bool LayoutIsDry(Vector2 at) => ForestLayout.DistanceTo(layout.river, at) > layout.riverHalf + 0.3f;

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

        /// <summary>
        /// The ground model says what it is made of in its texture coordinates: x goes from 0 on the grass to 1 on the dirt,
        /// with the edge at 0.5, and y is -1 on bare rock.
        /// </summary>
        bool GroundAt(Vector2 at, out RaycastHit hit) => ground.Raycast(new Ray(new Vector3(at.x, 150f, at.y), Vector3.down), out hit, 250f);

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

        /// <summary>For the models that have no levels of detail of their own.</summary>
        internal static void HideWhenSmall(GameObject thing)
        {
            var group = thing.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(SmallestOnScreen, thing.GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
        }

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
            Cabin();
            Garden(world, materials, layout);

            // Parked along the road, with its side to the forest.
            GameObject van = Place(world, VanModel, OnGround(layout.van));
            materials.Dress(van);
            van.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var body = van.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 1.15f, 0.2f);
            body.size = new Vector3(2.05f, 2.2f, 5.5f);
        }

        /// <summary>
        /// His vegetables, on the west side of the cabin. He waters them from there, so its open side looks at the cabin.
        /// </summary>
        static void Garden(Transform world, ForestMaterials materials, ForestLayout layout)
        {
            var ground = world.Find("Ground").GetComponent<Collider>();
            // The ground goes up a little towards the back, and it goes along.
            Vector3 front = OnGround(ground, layout.cabin + GardenPlace + new Vector2(1.4f, 0f));
            Vector3 back = OnGround(ground, layout.cabin + GardenPlace - new Vector2(1.4f, 0f));
            GameObject garden = Place(world, GardenModel, (front + back) * 0.5f);
            materials.Dress(garden);
            garden.transform.localRotation = Quaternion.LookRotation(front - back);
            // The earth between the logs, and the fence on its other three sides.
            AddBox(new Vector3(0f, 0.1f, -0.05f), new Vector3(5.3f, 0.5f, 2.9f));
            AddBox(new Vector3(0f, 0.55f, -1.85f), new Vector3(6f, 1.4f, 0.2f));
            AddBox(new Vector3(-2.95f, 0.55f, -0.5f), new Vector3(0.2f, 1.4f, 2.9f));
            AddBox(new Vector3(2.95f, 0.55f, -0.5f), new Vector3(0.2f, 1.4f, 2.9f));

            void AddBox(Vector3 center, Vector3 size)
            {
                var box = garden.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
            }
        }

        /// <summary>Only the garden and the look of the van, in a forest that is already there.</summary>
        public static void RenewGardenAndVan(Transform world)
        {
            var materials = new ForestMaterials();
            materials.Dress(world.Find("Van").gameObject);
            Transform old = world.Find("Garden");
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            ForestLayout layout = ForestLayout.Load();
            Garden(world, materials, layout);
            var places = AssetDatabase.LoadAssetAtPath<GroundCoverPlaces>(GroundCoverPath);
            foreach (GroundCoverPlaces.Kind kind in places.kinds)
            {
                kind.places = kind.places.Where(one => !IsBuiltOn(layout, one)).ToArray();
            }

            EditorUtility.SetDirty(places);
            Physics.SyncTransforms();
            var surface = world.GetComponent<NavMeshSurface>();
            surface.BuildNavMesh();
            Save(surface.navMeshData, NavMeshPath);
        }

        /// <summary>Nothing grows through the floor of the cabin and its porch, or between his vegetables.</summary>
        static bool IsBuiltOn(ForestLayout layout, Vector4 at)
        {
            Vector2 away = new Vector2(at.x, at.z) - layout.cabin;
            Vector2 inGarden = away - GardenPlace;
            return (Mathf.Abs(away.x) < 5.4f && away.y is > -6.4f and < 3.9f) || (Mathf.Abs(inGarden.x) < 1.7f && Mathf.Abs(inGarden.y) < 2.9f);
        }

        /// <summary>
        /// Bigfoot's home. Its logs are crooked, so boxes stop people instead: they are faster, and nobody gets stuck on them.
        /// The sizes are the ones of ArtSource/Cabin/cabin.py.
        /// </summary>
        void Cabin()
        {
            const float floor = 0.28f;
            // The path ends under it, and is lower than the grass around.
            const float soil = -0.26f;
            GameObject cabin = Place(world, Models + "Cabin.blend", OnGround(layout.cabin) + soil * Vector3.down);
            materials.Dress(cabin);
            // The logs of the simple one are straighter, which shows until about 45 m on Ultra.
            var group = cabin.GetComponent<LODGroup>();
            LOD[] levels = group.GetLODs();
            levels[0].screenRelativeTransitionHeight = 0.5f;
            group.SetLODs(levels);

            Box(-4.75f, 4.75f, soil, 4.8f, 3.25f, 3.75f);
            Box(-2.2f, 2.2f, 4.8f, 6.3f, 3.3f, 3.7f);
            Box(-2.2f, 2.2f, 4.8f, 6.3f, -3.7f, -3.3f);
            Box(-1.4f, 1.4f, 3.7f, 4.8f, -3.75f, -3.25f);
            foreach (int side in new[] { -1, 1 })
            {
                // Next to the door.
                Box(side * 1.4f, side * 4.75f, soil, 4.8f, -3.8f, -3.25f);
                // Around the window.
                (float inside, float outside) = (side * 4.25f, side * 4.75f);
                Box(inside, outside, soil, 1.28f, -3.5f, 3.5f);
                Box(inside, outside, 2.62f, 4.8f, -3.5f, 3.5f);
                Box(inside, outside, 1.28f, 2.62f, -3.5f, -1f);
                Box(inside, outside, 1.28f, 2.62f, 1f, 3.5f);
                Tilted("Roof", new Vector3(side * 2.65f, 5.85f, 0f), new Vector3(6.1f, 0.25f, 9.3f), new Vector3(0f, 0f, side * -29f));
                // Nobody climbs in and gets stuck, but eyes and cameras go through the glass.
                GameObject pane = Tilted("Window", new Vector3(side * 4.5f, 1.95f, 0f), new Vector3(0.5f, 1.34f, 2f), Vector3.zero);
                pane.layer = IgnoreRaycast;
                // The posts of the porch and the rails between them.
                Box(side * 1.85f, side * 2.2f, floor, 3.9f, -5.5f, -5.12f);
                Box(side * 4.18f, side * 4.55f, floor, 3.9f, -5.5f, -5.12f);
                Box(side * 2.2f, side * 4.18f, floor, 1.25f, -5.45f, -5.27f);
            }

            Box(-5f, 5f, soil, floor, -5.6f, 3.5f);
            // Over both steps, so that nobody has to jump.
            Tilted("Step", new Vector3(0f, -0.036f, -6.2f), new Vector3(3.5f, 0.1f, 1.36f), new Vector3(-23.4f, 0f, 0f));
            Tilted("PorchRoof", new Vector3(0f, 4.42f, -4.7f), new Vector3(10f, 0.2f, 2.6f), new Vector3(-17f, 0f, 0f));
            // The open door and the chimney.
            Box(1.75f, 4.4f, floor, 3.55f, -4.08f, -3.8f);
            Box(4.65f, 5.85f, soil, 8f, 1.45f, 3.05f);

            // His couch looks at the TV, and the yogurt machine at whoever comes in. Their boxes reach the wall behind them, so
            // that nobody falls into the gap.
            Furniture("Couch", new Vector3(-3.1f, floor, 0.6f), 90f, new Vector3(3.4f, 1.8f, 0.88f), 1.3f);
            Furniture("TV", new Vector3(3.6f, floor, 0.6f), -90f, new Vector3(1.4f, 1.65f, 0.45f), 0.8f);
            Furniture("YogurtMachine", new Vector3(0.6f, floor, 2.7f), 180f, new Vector3(1.8f, 2.5f, 0.5f), 0.7f);

            void Box(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                var box = cabin.AddComponent<BoxCollider>();
                box.center = new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f;
                box.size = new Vector3(Mathf.Abs(x1 - x0), y1 - y0, z1 - z0);
            }

            GameObject Tilted(string name, Vector3 center, Vector3 size, Vector3 turn)
            {
                var holder = new GameObject(name) { isStatic = true, layer = cabin.layer };
                holder.transform.SetParent(cabin.transform, false);
                holder.transform.localPosition = center;
                holder.transform.localRotation = Quaternion.Euler(turn);
                holder.AddComponent<BoxCollider>().size = size;
                return holder;
            }

            // size.z is only the part in front of its middle.
            void Furniture(string model, Vector3 at, float turn, Vector3 size, float behind)
            {
                GameObject thing = Place(cabin.transform, Models + model + ".blend", at);
                materials.Dress(thing);
                thing.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
                var box = thing.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, size.y * 0.5f, (size.z - behind) * 0.5f);
                box.size = new Vector3(size.x, size.y, size.z + behind);
            }
        }

        /// <summary>
        /// Walls that nobody sees, right where the mountain and the cliff stop people anyway, and along the middle of the river.
        /// Nobody gets that far: the water throws them out before, see River.cs, and in the south they turn around.
        /// </summary>
        void Edges()
        {
            Transform edges = Group("Edges");
            const float step = 6f;
            (float west, float east) = (layout.cliff - 12f, layout.river[0].x + 14f);
            (float south, float north) = (layout.turnBack - 14f, layout.mountain + 12f);
            var foot = new List<Vector2>();
            for (float x = west; x <= east; x += step)
            {
                foot.Add(new Vector2(x, MountainFoot(Mathf.Clamp(x, layout.cliff + 12f, layout.half.x + 4f)) + 0.5f));
            }

            var cliff = new List<Vector2>();
            var river = new List<Vector2>();
            for (float y = south - 6f; y <= north; y += step)
            {
                cliff.Add(new Vector2(CliffEdge(Mathf.Clamp(y, south, layout.half.y - 4f)) + 0.6f, y));
                river.Add(new Vector2(MiddleOfRiver(y), y));
            }

            Wall(foot);
            Wall(cliff);
            Wall(river);
            Wall(new List<Vector2> { new(west, south), new(east, south) });

            // It goes from north to south.
            float MiddleOfRiver(float y)
            {
                for (int i = 1; i < layout.river.Length; i++)
                {
                    (Vector2 from, Vector2 to) = (layout.river[i - 1], layout.river[i]);
                    if (y >= to.y)
                    {
                        return Mathf.Lerp(to.x, from.x, Mathf.InverseLerp(to.y, from.y, y));
                    }
                }

                return layout.river[^1].x;
            }

            void Wall(List<Vector2> line)
            {
                for (int i = 1; i < line.Count; i++)
                {
                    Vector2 way = line[i] - line[i - 1];
                    Vector2 middle = (line[i] + line[i - 1]) * 0.5f;
                    var wall = new GameObject("Edge") { isStatic = true };
                    wall.transform.SetParent(edges, false);
                    wall.transform.localPosition = new Vector3(middle.x, 5f, middle.y);
                    wall.transform.localRotation = Quaternion.LookRotation(new Vector3(way.x, 0f, way.y));
                    wall.AddComponent<BoxCollider>().size = new Vector3(0.6f, 24f, way.magnitude + 0.4f);
                }
            }
        }

        /// <summary>Only the walls that nobody sees. Bigfoot's map ends before them, so it stays as it is.</summary>
        public static void RenewEdges(Transform world)
        {
            Object.DestroyImmediate(world.Find("Edges").gameObject);
            var builder = new ForestBuilder(world) { ground = world.Find("Ground").GetComponent<Collider>() };
            builder.Edges();
        }

        void BakeNavMesh()
        {
            var surface = world.gameObject.AddComponent<NavMeshSurface>();
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            // Only where players can be, not the mountain or the other side of the river.
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(0f, 3f, (layout.half.y + layout.turnBack) * 0.5f);
            surface.size = new Vector3(layout.half.x * 2f, 30f, layout.half.y - layout.turnBack);
            surface.layerMask = 1 << Layers.World;
            surface.BuildNavMesh();
            Save(surface.navMeshData, NavMeshPath);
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

        internal static GameObject Place(Transform parent, string model, Vector3 at)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            if (asset == null)
            {
                throw new FileNotFoundException("Missing model. See ArtSource/Props/build_props.py, ArtSource/Forest/forest_models.py and ArtSource/Cabin/build_home.py", model);
            }

            var thing = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            // Unity would copy the mesh of every tree into one huge mesh, and there are too many.
            GameObjectUtility.SetStaticEditorFlags(thing, (StaticEditorFlags)~0 & ~StaticEditorFlags.BatchingStatic);
            thing.transform.SetParent(parent, false);
            thing.transform.localPosition = at;
            return thing;
        }
    }
}
