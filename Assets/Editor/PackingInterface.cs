using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;
using static DontMess.Editor.MenuInterface;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>
    /// Builds the page where the players pack: what they choose in the column on the left, and on the page of the scrapbook a
    /// card for each thing and what the others bring. Colors are the ones of palette.md.
    /// </summary>
    public static class PackingInterface
    {
        // To the right of the column of the menu, like the wall of the studio.
        const float BoardX = 420f;
        const float CardStep = 262f;
        const float CardWidth = 250f;

        public static void Build(Menu menu)
        {
            var page = menu.gameObject.AddComponent<PackingPage>();
            Fields.Set(menu, "packing", page);
            Transform holder = Page(menu, "Packing", "packingPage");
            var art = CameraAssets.Load<DistractionArt>(DistractionAssets.ArtPath);
            Fields.Set(page, "art", art);

            StudioInterface.Heading(holder, "Title", nameof(GameText.PackingTitle));
            Fields.Set(page, "cameraRow", MakeOption(holder, "Camera", nameof(GameText.CameraRow), 0));
            Fields.Set(page, "skinRow", MakeOption(holder, "Skin", nameof(GameText.SkinRow), 1));
            Fields.Set(page, "outfitRow", MakeOption(holder, "Outfit", nameof(GameText.OutfitRow), 2));
            Fields.Set(page, "slotRows",
                MakeOption(holder, "Slot1", nameof(GameText.FirstSlot), 3),
                MakeOption(holder, "Slot2", nameof(GameText.SecondSlot), 4),
                MakeOption(holder, "Slot3", nameof(GameText.ThirdSlot), 5));
            (Button ready, Text readyLabel) = StudioInterface.ChangingButton(holder, "Ready", nameof(GameText.Ready), 6);
            Fields.Set(page, "readyButton", ready);
            Fields.Set(page, "readyLabel", readyLabel);
            (Button back, Text backLabel) = StudioInterface.ChangingButton(holder, "Back", nameof(GameText.Back), 7);
            Fields.Set(page, "backButton", back);
            Fields.Set(page, "backLabel", backLabel);

            ScrapbookPage(holder, new Vector2(BoardX, 0f), new Vector2(1070f, 1050f));
            SerializedProperty List(string name, int size)
            {
                SerializedProperty list = new SerializedObject(page).FindProperty(name);
                list.arraySize = size;
                return list;
            }

            SerializedProperty cards = List("cameraCards", CameraModel.All.Count);
            for (int i = 0; i < cards.arraySize; i++)
            {
                BuildCard(holder, cards.GetArrayElementAtIndex(i), CameraModel.All[i].Kind + "Camera", i, 395f, 220f, null);
            }

            cards.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            cards = List("distractionCards", (int)DistractionKind.Treat);
            for (int i = 0; i < cards.arraySize; i++)
            {
                var kind = (DistractionKind)((int)DistractionKind.Toy + i);
                BuildCard(holder, cards.GetArrayElementAtIndex(i), kind.ToString(), i, 75f, 384f, art.Of(kind).picture);
            }

            cards.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            SerializedProperty lines = List("lines", Session.MaxPlayers);
            for (int i = 0; i < lines.arraySize; i++)
            {
                BuildLine(holder, lines.GetArrayElementAtIndex(i), i);
            }

            lines.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <param name="picture">Null if it has none.</param>
        static void BuildCard(Transform page, SerializedProperty card, string name, int column, float y, float height, Sprite picture)
        {
            var place = new Vector2(BoardX + (column - 1.5f) * CardStep, y);
            Image paper = Paper(page, name, place, new Vector2(CardWidth, height));
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (column * 7 % 5 - 2) * 0.6f);
            float top = height * 0.5f;
            if (picture != null)
            {
                Image photo = Child(paper.transform, "Picture").AddComponent<Image>();
                photo.sprite = picture;
                photo.raycastTarget = false;
                Place(photo.rectTransform, new Vector2(0f, top - 98f), new Vector2(150f, 150f));
                top -= 164f;
            }

            Text title = Write(paper.transform, "Title", Chunky, 26, Brown, TextAnchor.MiddleCenter);
            Shrinks(title, 26);
            Place(title.rectTransform, new Vector2(0f, top - 38f), new Vector2(206f, 40f));
            Text note = Write(paper.transform, "Note", Hand, 25, Brown, TextAnchor.UpperCenter);
            Shrinks(note, 25);
            Place(note.rectTransform, new Vector2(0f, top - 106f), new Vector2(206f, 90f));
            GameObject stamp = Stamp(paper.transform, nameof(GameText.Packed), new Vector2(0f, 34f - height * 0.5f), new Vector2(190f, 46f), Teal, 3f - column * 2f);
            Text stampLabel = stamp.GetComponentInChildren<Text>();
            Object.DestroyImmediate(stampLabel.GetComponent<GameLabel>());
            Shrinks(stampLabel, 24);
            Fill(stampLabel.rectTransform, 14f, 4f, 14f, 6f);

            var button = Selectable<Button>(paper);
            ColorBlock colors = button.colors;
            // A locked camera says how to get it, so it must still be easy to read.
            colors.disabledColor = new Color(0.78f, 0.78f, 0.78f);
            button.colors = colors;
            Set(card, "button", button);
            Set(card, "title", title);
            Set(card, "note", note);
            Set(card, "stamp", stamp);
            Set(card, "stampLabel", stampLabel);
        }

        static void BuildLine(Transform page, SerializedProperty line, int row)
        {
            Image paper = Paper(page, "Player" + row, new Vector2(BoardX, -162f - row * 59f), new Vector2(1020f, 56f));
            paper.pixelsPerUnitMultiplier = 2f;
            Text Words(string name, float left, float width)
            {
                Text words = Write(paper.transform, name, Hand, 29, Brown, TextAnchor.MiddleLeft);
                Shrinks(words, 29);
                Place(words.rectTransform, new Vector2(left + width * 0.5f - 510f, 2f), new Vector2(width, 40f));
                return words;
            }

            Set(line, "root", paper.gameObject);
            Set(line, "photographer", Words("Photographer", 36f, 290f));
            Set(line, "camera", Words("Camera", 340f, 260f));
            SerializedProperty bag = line.FindPropertyRelative("bag");
            bag.arraySize = DistractionSet.Slots;
            for (int slot = 0; slot < DistractionSet.Slots; slot++)
            {
                Image picture = Child(paper.transform, "Slot" + (slot + 1)).AddComponent<Image>();
                picture.raycastTarget = false;
                Place(picture.rectTransform, new Vector2(130f + slot * 52f, 1f), new Vector2(44f, 44f));
                bag.GetArrayElementAtIndex(slot).objectReferenceValue = picture;
            }

            GameObject ready = Stamp(paper.transform, nameof(GameText.Ready), new Vector2(390f, 1f), new Vector2(170f, 46f), Teal, 1.5f);
            Text word = ready.GetComponentInChildren<Text>();
            Shrinks(word, 22);
            Fill(word.rectTransform, 12f, 4f, 12f, 6f);
            Set(line, "ready", ready);
        }

        static void Set(SerializedProperty holder, string field, Object value) =>
            (holder.FindPropertyRelative(field) ?? throw new ArgumentException("PackingPage has no field " + field)).objectReferenceValue = value;
    }
}
