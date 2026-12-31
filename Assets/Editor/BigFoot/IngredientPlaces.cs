using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace DontMess.Editor
{
    /// <summary>
    /// Berry bushes, beehives and mushrooms, and where Bigfoot stands to take from them. They look for free places in the forest
    /// that is already there, with their own dice, so they never move a tree.
    /// </summary>
    public static class IngredientPlaces
    {
        const string GroupName = "Ingredients";
        /// <summary>Not at his door: they are there to bring him out of his cabin.</summary>
        const float Nearest = 26f;
        /// <summary>From the middle of the way between the lake and the cabin.</summary>
        const float Furthest = 105f;
        const float Closest = 8f;
        const float BetweenTwo = 14f;
        const float BetweenTheSame = 38f;
        /// <summary>He bends down in front of them, so the ground has to be almost flat.</summary>
        const float MostSlope = 0.2f;

        readonly struct Kind
        {
            public readonly Ingredient Ingredient;
            public readonly string Model;
            public readonly int Count;
            public readonly float Scale;
            /// <summary>Free ground around its middle.</summary>
            public readonly float Radius;
            /// <summary>From its middle to where he stands, so that his hands get there and his belly doesn't.</summary>
            public readonly float Away;
            /// <summary>How deep it goes into the ground.</summary>
            public readonly float Sunk;

            public Kind(Ingredient ingredient, string model, int count, float scale, float radius, float away, float sunk) =>
                (Ingredient, Model, Count, Scale, Radius, Away, Sunk) = (ingredient, model, count, scale, radius, away, sunk);
        }

        static readonly Kind[] Kinds =
        {
            new(Ingredient.Berries, "BerryBush", 6, 1f, 1.3f, 1.65f, 0.1f),
            new(Ingredient.Honey, "Beehive", 5, 1f, 1.1f, 1.55f, 0f),
            new(Ingredient.Mushrooms, "Mushrooms", 6, 1.5f, 0.7f, 1.3f, 0f),
        };

        public static void Build(Transform world, Transform places, ForestLayout layout)
        {
            Transform old = world.Find(GroupName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            Transform group = new GameObject(GroupName).transform;
            group.SetParent(world, false);
            var ground = world.Find("Ground").GetComponent<Collider>();
            var materials = new ForestMaterials();
            var random = new Random(2009);
            var used = new List<(Vector2 at, Ingredient what)>();
            Vector3 home = ForestBuilder.OnGround(ground, layout.cabin + new Vector2(0f, -7.8f));
            Physics.SyncTransforms();
            foreach (Kind kind in Kinds)
            {
                int count = 0;
                for (int attempt = 0; attempt < 6000 && count < kind.Count; attempt++)
                {
                    // Around the middle of the forest in turns, so that they are on every side of it.
                    float side = (count + (float)random.NextDouble()) * 360f / kind.Count;
                    Vector2 at = (layout.lake + layout.cabin) * 0.5f + Way(side) * Mathf.Lerp(Closest, Furthest, (float)random.NextDouble());
                    if (Vector2.Distance(at, layout.cabin) < Nearest || Mathf.Abs(at.x) > layout.half.x - 8f || Mathf.Abs(at.y) > layout.half.y - 8f || !layout.IsFree(at, kind.Radius + 0.5f)
                        || used.Any(one => Vector2.Distance(one.at, at) < (one.what == kind.Ingredient ? BetweenTheSame : BetweenTwo))
                        || !IsEmpty(ground, at, kind.Radius) || !FindFront(out float turn))
                    {
                        continue;
                    }

                    used.Add((at, kind.Ingredient));
                    count++;
                    Plant(kind, at, turn);

                    bool FindFront(out float front)
                    {
                        float first = (float)random.NextDouble() * 360f;
                        for (front = first; front < first + 360f; front += 30f)
                        {
                            Vector2 stands = at + Way(front) * kind.Away;
                            if (layout.IsFree(stands, 0.5f) && RoutinePlaces.HasRoom(ground, stands)
                                && Mathf.Abs(ForestBuilder.OnGround(ground, stands).y - ForestBuilder.OnGround(ground, at).y) < MostSlope
                                && CanGo(home, ForestBuilder.OnGround(ground, stands)))
                            {
                                return true;
                            }
                        }

                        return false;
                    }
                }

                if (count < kind.Count)
                {
                    throw new InvalidOperationException("Only " + count + " free places for " + kind.Ingredient);
                }
            }

            void Plant(Kind kind, Vector2 at, float turn)
            {
                GameObject model = ForestBuilder.Place(group, ForestBuilder.ForestModels + kind.Model + ".blend", ForestBuilder.OnGround(ground, at) + kind.Sunk * Vector3.down);
                // Its front looks at him.
                model.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
                model.transform.localScale = Vector3.one * kind.Scale;
                switch (kind.Ingredient)
                {
                    case Ingredient.Berries:
                        // The leaves of its neighbors, and a place to hide like any other bush.
                        materials.Dress(model, LeavesNear(at));
                        model.layer = Layers.Bush;
                        ForestBuilder.Fit(model);
                        break;
                    case Ingredient.Honey:
                        materials.Dress(model);
                        ForestBuilder.AddCollider(model);
                        // The map of where he can walk was made without it.
                        var obstacle = model.AddComponent<NavMeshObstacle>();
                        obstacle.shape = NavMeshObstacleShape.Capsule;
                        obstacle.center = 0.7f * Vector3.up;
                        obstacle.radius = 0.5f;
                        obstacle.height = 1.4f;
                        obstacle.carving = true;
                        break;
                    default:
                        materials.Dress(model);
                        ForestBuilder.HideWhenSmall(model);
                        break;
                }

                Transform place = new GameObject(kind.Ingredient.ToString()).transform;
                place.SetParent(places, false);
                place.SetPositionAndRotation(ForestBuilder.OnGround(ground, at + Way(turn) * kind.Away), Quaternion.Euler(0f, turn + 180f, 0f));
                place.gameObject.AddComponent<RoutineSpot>().Fill(kind.Ingredient);
            }

            Material LeavesNear(Vector2 at) => world.Find("Bushes").Cast<Transform>()
                .OrderBy(one => (new Vector2(one.position.x, one.position.z) - at).sqrMagnitude).First()
                .GetComponentInChildren<Renderer>().sharedMaterial;
        }

        static Vector2 Way(float degrees) => new(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));

        static bool IsEmpty(Collider ground, Vector2 at, float radius)
        {
            Vector3 foot = ForestBuilder.OnGround(ground, at);
            // Over the ground, which may go up a bit to one side.
            return !Physics.CheckCapsule(foot + (radius + 0.35f) * Vector3.up, foot + (radius + 1.2f) * Vector3.up, radius, Layers.BlocksSight, QueryTriggerInteraction.Collide);
        }

        static bool CanGo(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(from, out NavMeshHit start, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out NavMeshHit end, 0.3f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }
    }
}
