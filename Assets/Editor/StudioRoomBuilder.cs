using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess.Editor
{
    /// <summary>
    /// Puts the studio in the scene, next to the van, so that it shows through the window. The model is
    /// Assets/Meshes/Environment/Studio.blend, and the numbers here are the ones of ArtSource/Studio/studio.py.
    /// </summary>
    public static class StudioRoomBuilder
    {
        const string Model = "Assets/Meshes/Environment/Studio.blend";
        // Its middle, from the van. It looks north, towards the forest.
        static readonly Vector2 FromVan = new(4.2f, -8.6f);
        // Over the grass.
        const float FloorHeight = 0.35f;
        static readonly Vector3 Eyes = new(0f, 1.35f, -0.5f);
        // The cork of the wall: its middle, and how far in front of it the photos hang.
        static readonly Vector3 Board = new(0.93f, 1.47f, 2f);
        static readonly Vector3[] Lamps = { new(-1.04f, 2.05f, 0.35f), new(1.56f, 2.05f, 0.55f) };
        const float MetersPerPixel = 0.00182f;

        public static StudioRoom Build(GameObject holder)
        {
            ForestLayout layout = ForestLayout.Load();
            var ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
            Vector2 middle = layout.van + FromVan;
            float floor = new[] { -2.6f, 0f, 2.9f }.SelectMany(x => new[] { -2.6f, 0f, 2.1f }.Select(y => ForestBuilder.OnGround(ground, middle + new Vector2(x, y)).y)).Max();
            holder.transform.position = new Vector3(middle.x, floor + FloorHeight, middle.y);

            Transform room = Child(holder.transform, "Room").transform;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(Model), room);
            new ForestMaterials().Dress(model);
            foreach (Vector3 at in Lamps)
            {
                var lamp = Child(room, "Lamp").AddComponent<Light>();
                lamp.transform.localPosition = at;
                lamp.type = LightType.Point;
                lamp.range = 5f;
                lamp.intensity = 2.2f;
                lamp.color = ForestPalette.Parse(ForestPalette.Load().sun);
                lamp.shadows = LightShadows.None;
            }

            // Their camera, on the bench.
            var polaroid = (GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(CameraAssets.PolaroidPath), room);
            polaroid.transform.SetLocalPositionAndRotation(new Vector3(1.68f, 0.71f, 1.86f), Quaternion.Euler(0f, 205f, 0f));

            // A canvas replaces the transform of its object.
            var canvas = Child(room, "Board").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var board = (RectTransform)canvas.transform;
            board.sizeDelta = new Vector2(1300f, 980f);
            board.localPosition = Board;
            board.localScale = MetersPerPixel * Vector3.one;
            // So that the words on the photos stay sharp.
            board.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;

            Transform wall = Child(holder.transform, "WallView").transform;
            wall.localPosition = Eyes;
            Transform things = Child(holder.transform, "ThingsView").transform;
            things.SetLocalPositionAndRotation(new Vector3(0.9f, 1.4f, -0.3f), Quaternion.Euler(3f, -52f, 0f));

            LineUpBuilder.Build(room);
            Transform people = Child(holder.transform, "PeopleView").transform;
            people.SetLocalPositionAndRotation(LineUpBuilder.PeopleView, Quaternion.Euler(0f, 90f, 0f));
            Transform clothes = Child(holder.transform, "ClothesView").transform;
            clothes.SetLocalPositionAndRotation(LineUpBuilder.ClothesView, Quaternion.Euler(0f, 90f, 0f));

            var studio = holder.AddComponent<StudioRoom>();
            Fields.Set(studio, "room", room.gameObject);
            Fields.Set(studio, "wall", wall);
            Fields.Set(studio, "things", things);
            Fields.Set(studio, "people", people);
            Fields.Set(studio, "clothes", clothes);
            return studio;
        }

        /// <summary>Where the photos go. See <see cref="StudioInterface"/>.</summary>
        public static Transform BoardOf(StudioRoom room) => room.transform.Find("Room/Board");

        static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }
    }
}
