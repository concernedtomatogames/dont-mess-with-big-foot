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
    /// Places the gray-box models in the scene, following <see cref="ForestLayout"/>. The same layout always gives the
    /// same forest. TO-DO 3.13 to 3.15 replace the models with final art.
    /// </summary>
    public sealed class ForestBuilder
    {
        const string Models = "Assets/Meshes/Environment/";
        const string VanModel = "Assets/Meshes/Van.blend";
        const string NavMeshPath = "Assets/Scenes/Main/NavMesh.asset";
        const int Trees = 430;
        const int Bushes = 60;
        const float WaterLevel = -0.35f;

        // From red and yellow in the west to blue and purple in the east.
        static readonly Color[] TreeColors =
        {
            new(0.72f, 0.20f, 0.14f), new(0.86f, 0.42f, 0.14f), new(0.92f, 0.70f, 0.20f), new(0.62f, 0.68f, 0.20f),
            new(0.30f, 0.56f, 0.20f), new(0.18f, 0.52f, 0.36f), new(0.16f, 0.48f, 0.56f), new(0.24f, 0.36f, 0.70f),
            new(0.46f, 0.27f, 0.62f),
        };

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
            builder.Rocks();
            builder.PlantTrees();
            builder.PlantBushes();
            builder.CabinAndVan();
            builder.Edges();
            builder.BakeNavMesh();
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
            Physics.SyncTransforms();

            GameObject lake = Place(world, Models + "Lake.blend", new Vector3(layout.lake.x, WaterLevel, layout.lake.y));
            lake.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Bigfoot walks around the lake, not across it.
            var area = lake.AddComponent<NavMeshModifierVolume>();
            area.area = NavMesh.GetAreaFromName("Not Walkable");
            area.center = Vector3.zero;
            area.size = new Vector3(layout.lakeHalf.x * 1.5f, 5f, layout.lakeHalf.y * 1.5f);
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

            GameObject rock = Place(rocks, Models + "Rock" + random.Next(1, 4) + ".blend", OnGround(at) + Vector3.up * (height * 0.25f));
            rock.transform.localRotation = AnyTurn();
            rock.transform.localScale = new Vector3(radius, height * 0.75f, radius);
            rock.AddComponent<MeshCollider>().convex = true;
        }

        void PlantTrees()
        {
            var materials = new Material[TreeColors.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = GrayBoxMaterials.Get("Tree" + i, TreeColors[i]);
            }

            Transform trees = Group("Trees");
            int planted = 0;
            for (int attempt = 0; attempt < 20000 && planted < Trees; attempt++)
            {
                // The rows past the edge hide the end of the world.
                Vector2 at = Anywhere(1.5f - layout.edgeWidth);
                bool outside = Mathf.Abs(at.x) > layout.half.x + 0.5f || Mathf.Abs(at.y) > layout.half.y + 0.5f;
                if (!Take(at, 0.6f, outside ? 0.8f : 1.5f, outside ? 1f : 1.7f))
                {
                    continue;
                }

                planted++;
                GameObject tree = Place(trees, Models + (random.Next(5) < 2 ? "RoundTree" : "Pine") + ".blend", OnGround(at));
                tree.transform.localRotation = AnyTurn();
                tree.transform.localScale = Vector3.one * Between(0.9f, 1.4f);
                float east = Mathf.InverseLerp(-layout.half.x, layout.half.x, at.x + at.y * 0.12f) + Between(-0.05f, 0.05f);
                tree.GetComponent<Renderer>().sharedMaterial = materials[Mathf.Clamp((int)(east * materials.Length), 0, materials.Length - 1)];
                if (!outside)
                {
                    var trunk = tree.AddComponent<CapsuleCollider>();
                    trunk.radius = 0.3f;
                    trunk.height = 5f;
                    trunk.center = new Vector3(0f, 2f, 0f);
                }
            }
        }

        void PlantBushes()
        {
            Transform bushes = Group("Bushes");
            int planted = 0;
            for (int attempt = 0; attempt < 5000 && planted < Bushes; attempt++)
            {
                Vector2 at = Anywhere(3f);
                if (!Take(at, 0.3f, 0.9f, 1.2f))
                {
                    continue;
                }

                planted++;
                GameObject bush = Place(bushes, Models + "Bush.blend", OnGround(at) + Vector3.down * 0.1f);
                bush.layer = Layers.Bush;
                bush.transform.localRotation = AnyTurn();
                bush.transform.localScale = Vector3.one * Between(1.1f, 1.5f);
                bush.AddComponent<BoxCollider>().isTrigger = true;
            }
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
                throw new FileNotFoundException("Missing model. See ArtSource/Props/build_props.py", model);
            }

            var thing = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            thing.isStatic = true;
            thing.transform.SetParent(parent, false);
            thing.transform.localPosition = at;
            return thing;
        }
    }
}
