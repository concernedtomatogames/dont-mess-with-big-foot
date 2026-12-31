using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>
    /// The places of Bigfoot's routine in the scene, and the TV that can be turned on. It uses the furniture that
    /// <see cref="ForestBuilder"/> puts in the cabin, and doesn't change the forest.
    /// </summary>
    public static class RoutinePlaces
    {
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string PlacesName = "RoutinePlaces";
        const string TvName = "Television";
        /// <summary>The floor of the cabin, from its own origin. See ForestBuilder.</summary>
        const float Floor = 0.28f;
        /// <summary>Free ground around him, for his belly and his arms.</summary>
        const float Room = 1.1f;
        const float TreeNearest = 13f;
        const float TreeFurthest = 60f;
        const int TreesForNaps = 3;

        /// <summary>Only these places and the TV, without a new forest.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Routine In Scene")]
        public static void Rebuild()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Build(GameObject.Find("/World").transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>His animations, his prefab and the places, in one launch of Unity.</summary>
        [MenuItem("Tools/Big Foot/Rebuild Everything Of His Routine")]
        public static void RebuildEverything()
        {
            BigFootClips.Rebuild();
            BigFootCharacter.RebuildPrefab();
            Rebuild();
        }

        public static void Build(Transform world)
        {
            Remove(world, PlacesName);
            Physics.SyncTransforms();
            Transform places = Child(world, PlacesName);
            Transform cabin = world.Find("Cabin");
            var ground = world.Find("Ground").GetComponent<Collider>();
            ForestLayout layout = ForestLayout.Load();

            // In front of the bucket under the tap, as far as his belly needs.
            Inside(BigFootState.MakingYogurt, new Vector3(-0.1f, Floor, 1.26f), 0f);

            // The hollow that he has made in the cushions. His back touches the pillows.
            var sits = new Vector3(-2.9f, Floor + 0.7f, 0.85f);
            var beforeCouch = new Vector3(-1.35f, Floor, 0.85f);
            foreach (BigFootState activity in new[] { BigFootState.WatchingTv, BigFootState.Sleeping })
            {
                Seat(Inside(activity, beforeCouch, 90f), cabin.TransformPoint(sits), cabin.rotation * Quaternion.Euler(0f, 90f, 0f));
            }

            // There is no model of his garden yet. It would be on the west side of the cabin, in front of him.
            Vector2 garden = FindRoom(ground, layout.cabin + new Vector2(-7.2f, -0.6f), 5f, at => at.x < layout.cabin.x - 6.3f);
            Outside(BigFootState.Watering, garden, 270f);

            var shore = new Vector2(layout.lake.x - layout.lakeHalf.x - 5f, layout.lake.y);
            Outside(BigFootState.Dancing, FindRoom(ground, shore, 6f, at => at.x <= shore.x + 0.5f), 90f);

            PlacesForNaps();
            BuildTv(cabin.Find("TV"));
            IngredientPlaces.Build(world, places, layout);
            PlacePits();

            RoutineSpot Inside(BigFootState activity, Vector3 at, float turn) =>
                Spot(places, activity, cabin.TransformPoint(at), cabin.rotation * Quaternion.Euler(0f, turn, 0f));

            RoutineSpot Outside(BigFootState activity, Vector2 at, float turn) =>
                Spot(places, activity, ForestBuilder.OnGround(ground, at), Quaternion.Euler(0f, turn, 0f));

            void PlacePits()
            {
                Remove(world, "Pits");
                Transform pits = Child(world, "Pits");
                foreach (ForestLayout.Pit one in layout.pits)
                {
                    Transform pit = Child(pits, "Pit");
                    pit.SetPositionAndRotation(ForestBuilder.OnGround(ground, one.center), Quaternion.LookRotation(new Vector3(one.ramp.x, 0f, one.ramp.y)));
                    pit.gameObject.AddComponent<Pit>().Fill(layout.pitRadius);
                }
            }

            void PlacesForNaps()
            {
                var used = new List<Vector2>();
                foreach (Transform tree in world.Find("Trees").Cast<Transform>().OrderBy(one => Vector2.Distance(Flat(one.position), layout.cabin)))
                {
                    Vector2 trunk = Flat(tree.position);
                    float away = Vector2.Distance(trunk, layout.cabin);
                    // Not all of them on the same side of the cabin.
                    if (away < TreeNearest || away > TreeFurthest || used.Any(one => Vector2.Distance(one, trunk) < 18f)
                        || !tree.TryGetComponent(out CapsuleCollider bark))
                    {
                        continue;
                    }

                    float radius = bark.radius * tree.localScale.x;
                    for (float turn = 0f; turn < 360f; turn += 30f)
                    {
                        Quaternion facing = Quaternion.Euler(0f, turn, 0f);
                        Vector2 way = Flat(facing * Vector3.forward);
                        Vector2 stands = trunk + way * (radius + 1.75f);
                        // His back is against the trunk.
                        Vector2 sitsAt = trunk + way * (radius + 0.6f);
                        if (HasRoom(ground, stands + way * 0.2f) && Mathf.Abs(ForestBuilder.OnGround(ground, stands).y - ForestBuilder.OnGround(ground, sitsAt).y) < 0.2f)
                        {
                            Seat(Outside(BigFootState.Sleeping, stands, turn), ForestBuilder.OnGround(ground, sitsAt), facing);
                            used.Add(trunk);
                            break;
                        }
                    }

                    if (used.Count == TreesForNaps)
                    {
                        return;
                    }
                }

                throw new InvalidOperationException("Only " + used.Count + " trees have room for Bigfoot to sleep under them");
            }
        }

        static RoutineSpot Spot(Transform places, BigFootState activity, Vector3 at, Quaternion turn)
        {
            Transform place = Child(places, activity.ToString());
            place.SetPositionAndRotation(at, turn);
            var spot = place.gameObject.AddComponent<RoutineSpot>();
            spot.Fill(activity, null);
            return spot;
        }

        static void Seat(RoutineSpot spot, Vector3 at, Quaternion turn)
        {
            Transform seat = Child(spot.transform, "Seat");
            seat.SetPositionAndRotation(at, turn);
            spot.Fill(spot.Activity, seat);
        }

        /// <summary>The nearest place to this one without rocks, trees or bushes around.</summary>
        internal static Vector2 FindRoom(Collider ground, Vector2 wish, float furthest, Func<Vector2, bool> isGood)
        {
            for (float away = 0f; away <= furthest; away += 0.5f)
            {
                for (float turn = 0f; turn < 360f; turn += 30f)
                {
                    Vector2 at = wish + away * Flat(Quaternion.Euler(0f, turn, 0f) * Vector3.forward);
                    if (isGood(at) && HasRoom(ground, at))
                    {
                        return at;
                    }
                }
            }

            throw new InvalidOperationException("There is no room for Bigfoot near " + wish);
        }

        internal static bool HasRoom(Collider ground, Vector2 at)
        {
            Vector3 feet = ForestBuilder.OnGround(ground, at);
            return !Physics.CheckCapsule(feet + (Room + 0.3f) * Vector3.up, feet + 2.6f * Vector3.up, Room, Layers.BlocksSight, QueryTriggerInteraction.Collide);
        }

        static void BuildTv(Transform tv)
        {
            Remove(tv, TvName);
            if (tv.TryGetComponent(out TvSet old))
            {
                Object.DestroyImmediate(old);
            }

            Transform holder = Child(tv, TvName);
            // The middle of its glass. See tv() in ArtSource/Cabin/furniture.py.
            holder.localPosition = new Vector3(-0.155f, 1.17f, 0.44f);

            var voice = holder.gameObject.AddComponent<AudioSource>();
            voice.clip = CameraAssets.Load<AudioClip>(SoundAssets.Folder + "tv.wav");
            voice.loop = true;
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            // Someone outside hears that he is at home, but not from the forest.
            voice.minDistance = 2f;
            voice.maxDistance = 24f;
            voice.dopplerLevel = 0f;

            // Towards the couch and without shadows, so that it doesn't light the forest behind the wall.
            var glow = holder.gameObject.AddComponent<Light>();
            glow.type = LightType.Spot;
            glow.spotAngle = 140f;
            glow.innerSpotAngle = 60f;
            glow.range = 7f;
            glow.intensity = 14f;
            glow.color = ForestPalette.Parse(Glow);
            glow.shadows = LightShadows.None;
            glow.enabled = false;

            var set = tv.gameObject.AddComponent<TvSet>();
            Fields.Set(set, "models", tv.GetComponentsInChildren<Renderer>().Cast<Object>().ToArray());
            Fields.Set(set, "on", ForestMaterials.Television());
            Fields.Set(set, "off", ForestMaterials.Get("Furniture", "Dont Mess/Painted Model"));
            Fields.Set(set, "glow", glow);
            Fields.Set(set, "voice", voice);
            Fields.Set(set, "click", CameraAssets.Load<AudioClip>(SoundAssets.Folder + "tv-click.wav"));
            Fields.Set(set, "screen", holder);
        }

        /// <summary>The light of the TV. See palette.md.</summary>
        const string Glow = "A8DCE8";

        static Vector2 Flat(Vector3 place) => new(place.x, place.z);

        static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static void Remove(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }
        }
    }
}
