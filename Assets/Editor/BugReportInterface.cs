using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;

namespace DontMess.Editor
{
    /// <summary>Builds the window of F8, with the paper of the menu.</summary>
    public static class BugReportInterface
    {
        public static void Build(GameObject holder)
        {
            // Over the menu too.
            AddCanvas(holder, 60);
            holder.AddComponent<GraphicRaycaster>();
            var voice = holder.AddComponent<AudioSource>();
            voice.playOnAwake = false;

            var events = new GameObject("Events", typeof(EventSystem));
            events.transform.SetParent(holder.transform, false);
            // Writing an "s" must not move to the next button.
            events.GetComponent<EventSystem>().sendNavigationEvents = false;
            var input = events.AddComponent<InputSystemUIInputModule>();
            input.deselectOnBackgroundClick = false;
            MenuInterface.UseActions(input);

            GameObject window = Child(holder.transform, "Window");
            MenuInterface.FillParent(window);
            // Behind the paper, the game is darker and can't be clicked.
            Image shade = MenuInterface.Block(window.transform, "Shade", new Color(Brown.r, Brown.g, Brown.b, 0.6f));
            shade.raycastTarget = true;
            Fill(shade.rectTransform, 0f, 0f, 0f, 0f);

            Image top = Sheet(window.transform, "Title", new Vector2(0f, 468f), new Vector2(760f, 100f), -0.8f);
            Text title = Write(top.transform, "Words", Chunky, 46, Brown, TextAnchor.MiddleCenter);
            MenuInterface.Shrinks(title, 46);
            Fill(title.rectTransform, 30f, 2f, 30f, 8f);
            title.text = GameText.BugTitle;

            Image frame = Sheet(window.transform, "Picture", new Vector2(0f, 160f), new Vector2(828f, 486f), 0.6f);
            GameObject space = Child(frame.transform, "Space");
            Fill((RectTransform)space.transform, 28f, 26f, 28f, 26f);
            RawImage picture = Child(space.transform, "Screen").AddComponent<RawImage>();
            picture.raycastTarget = false;
            var shape = picture.gameObject.AddComponent<AspectRatioFitter>();
            shape.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

            Image paper = Sheet(window.transform, "Field", new Vector2(0f, -222f), new Vector2(1420f, 260f), 0f);
            Text words = Write(paper.transform, "Text", Hand, 36, Brown, TextAnchor.UpperLeft);
            Fill(words.rectTransform, 44f, 26f, 44f, 30f);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.verticalOverflow = VerticalWrapMode.Truncate;
            words.supportRichText = false;
            Text empty = Write(paper.transform, "Placeholder", Hand, 36, new Color(Brown.r, Brown.g, Brown.b, 0.5f), TextAnchor.UpperLeft);
            Fill(empty.rectTransform, 44f, 26f, 44f, 30f);
            empty.text = GameText.BugQuestion;
            InputField field = Choice<InputField>(paper);
            field.textComponent = words;
            field.placeholder = empty;
            field.lineType = InputField.LineType.MultiLineNewline;
            field.customCaretColor = true;
            field.caretColor = Brown;
            field.caretWidth = 3;
            field.selectionColor = new Color(Orange.r, Orange.g, Orange.b, 0.5f);
            // It is always the one being written, so it doesn't need to stand out.
            ColorBlock colors = field.colors;
            colors.highlightedColor = colors.selectedColor = colors.pressedColor = Color.white;
            field.colors = colors;

            var reporter = holder.AddComponent<BugReporter>();
            Fields.Set(reporter, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(reporter, "voice", voice);
            Fields.Set(reporter, "window", window);
            Fields.Set(reporter, "events", events);
            Fields.Set(reporter, "title", title);
            Fields.Set(reporter, "pictureImage", picture);
            Fields.Set(reporter, "pictureShape", shape);
            Fields.Set(reporter, "wordsField", field);
            Fields.Set(reporter, "saveButton", MakeButton(window.transform, "Save", GameText.BugSave, -250f, 680f, -0.8f));
            Fields.Set(reporter, "cancelButton", MakeButton(window.transform, "Cancel", GameText.BugCancel, 390f, 480f, 0.8f));
            window.SetActive(false);
            events.SetActive(false);
        }

        static Image Sheet(Transform parent, string name, Vector2 place, Vector2 size, float tilt)
        {
            Image paper = Paper(parent, name, place, size);
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            return paper;
        }

        static Button MakeButton(Transform parent, string name, string words, float x, float width, float tilt)
        {
            Image paper = Sheet(parent, name, new Vector2(x, -430f), new Vector2(width, 104f), tilt);
            Text label = Write(paper.transform, "Label", Chunky, 42, Brown, TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 0f, 0f, 0f, 6f);
            label.text = words;
            return Choice<Button>(paper);
        }

        // In the menu, passing over something chooses it. Here that would take the keyboard away from the field.
        static T Choice<T>(Image paper) where T : Selectable
        {
            T item = MenuInterface.Selectable<T>(paper);
            Object.DestroyImmediate(paper.GetComponent<MenuChoice>());
            return item;
        }
    }
}
