using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess.Editor
{
    /// <summary>Puts the group in front of the red curtain of the studio, each one with their name over their head.</summary>
    public static class LineUpBuilder
    {
        /// <summary>Where the camera is while the players choose who they are. It looks towards the curtain, which is in the east.</summary>
        public static readonly Vector3 PeopleView = new(-2f, 1.18f, 0.6f);
        public static readonly Vector3 ClothesView = new(-1f, 1.35f, 0.36f);

        // The player of this computer, and then their friends, one on each side by turns.
        static readonly Vector3[] Places =
        {
            new(0.9f, 0f, -0.25f), new(2.2f, 0f, -1.27f), new(2f, 0f, 0.30f), new(1.7f, 0f, -1.97f), new(2.1f, 0f, 0.86f), new(2.4f, 0f, -1.84f),
        };

        // By turns, so that the names of two neighbors don't cover each other.
        static readonly float[] NameHeights = { 1.97f, 2.0f, 2.0f, 2.0f, 2.14f, 2.16f };
        const float MetersPerPixel = 0.0022f;
        // The friends are farther away.
        const float FriendMetersPerPixel = 0.0031f;

        public static LineUp Build(Transform room)
        {
            var lineUp = new GameObject("LineUp").AddComponent<LineUp>();
            lineUp.transform.SetParent(room, false);
            var people = new Object[Session.MaxPlayers];
            for (int i = 0; i < people.Length; i++)
            {
                people[i] = BuildPerson(lineUp.transform, i);
            }

            Fields.Set(lineUp, "people", people);
            return lineUp;
        }

        internal static StudioFigure BuildPerson(Transform parent, int index)
        {
            var person = new GameObject("Person" + index).AddComponent<StudioFigure>();
            person.transform.SetParent(parent, false);
            person.transform.localPosition = Places[index];
            Vector3 toCamera = PeopleView - Places[index];
            toCamera.y = 0f;
            person.transform.localRotation = Quaternion.LookRotation(toCamera);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(FigurePrefab.Path), person.transform);
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = PhotographerPrefab.BuildController();

            var canvas = new GameObject("Name").AddComponent<Canvas>();
            canvas.transform.SetParent(person.transform, false);
            canvas.renderMode = RenderMode.WorldSpace;
            var tag = (RectTransform)canvas.transform;
            tag.sizeDelta = new Vector2(220f, 56f);
            tag.localPosition = NameHeights[index] * Vector3.up;
            // Words are read from behind their canvas.
            tag.localRotation = Quaternion.Euler(0f, 180f, 0f);
            tag.localScale = (index == 0 ? MetersPerPixel : FriendMetersPerPixel) * Vector3.one;
            canvas.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            Image paper = CameraInterface.Paper(tag, "Paper", Vector2.zero, new Vector2(220f, 56f));
            paper.pixelsPerUnitMultiplier = 2f;
            Text label = CameraInterface.Write(paper.transform, "Label", CameraInterface.Hand, 32, CameraInterface.Brown, TextAnchor.MiddleCenter);
            MenuInterface.Shrinks(label, 32);
            CameraInterface.Fill(label.rectTransform, 16f, 2f, 16f, 6f);

            Fields.Set(person, "figure", model.GetComponent<Figure>());
            Fields.Set(person, "animator", animator);
            Fields.Set(person, "label", label);
            Fields.Set(person, "shift", index * 3.7f);
            return person;
        }
    }
}
