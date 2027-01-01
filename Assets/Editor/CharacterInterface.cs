using UnityEngine;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;
using static DontMess.Editor.MenuInterface;

namespace DontMess.Editor
{
    /// <summary>
    /// Builds the two pages where the players choose who they are and what they wear. They only use the left side of the screen: the
    /// rest is for the group, who pose in the studio. Colors are the ones of palette.md.
    /// </summary>
    public static class CharacterInterface
    {
        const float SwatchSize = 42f;
        const float SwatchStep = 57f;

        public static void Build(Menu menu, LineUp lineUp)
        {
            var page = menu.gameObject.AddComponent<CharacterPage>();
            Fields.Set(menu, "character", page);
            Fields.Set(page, "lineUp", lineUp);
            BuildCharacter(menu, page);
            BuildClothes(menu, page);
        }

        static void BuildCharacter(Menu menu, CharacterPage page)
        {
            Transform holder = Page(menu, "Character", "characterPage");
            StudioInterface.Heading(holder, "Title", nameof(GameText.YourCharacter));
            InputField name = SmallField(holder, "Name", nameof(GameText.NameRow), 0);
            Fields.Set(page, "nameField", name);
            Fields.Set(page, "usualName", name.placeholder);
            Fields.Set(page, "characterRow", MakeOption(holder, "Who", nameof(GameText.CharacterRow), 1));
            Fields.Set(page, "aboutCharacter", StudioInterface.RowNote(holder, "About", 2));
            Fields.Set(page, "colorRow", MakeOption(holder, "Color", nameof(GameText.ColorRow), 3));

            Transform row = Row(holder, "Swatches", 760f, 4).transform;
            // Under all of them, a little bigger than the chosen one.
            Image mark = Block(row, "Mark", Brown);
            Place(mark.rectTransform, Vector2.zero, (SwatchSize + 14f) * Vector2.one);
            Fields.Set(page, "swatchMark", mark.rectTransform);
            var swatches = new Object[ClothesColor.All.Count];
            for (int i = 0; i < swatches.Length; i++)
            {
                Image paint = Block(row, ClothesColor.All[i].Id, ClothesColor.All[i].Value);
                Place(paint.rectTransform, new Vector2((i - (swatches.Length - 1) * 0.5f) * SwatchStep, 3f), SwatchSize * Vector2.one);
                paint.raycastTarget = true;
                var button = paint.gameObject.AddComponent<Button>();
                button.targetGraphic = paint;
                // Only for the mouse. Everyone else has the row over them, which goes through the same colors.
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                swatches[i] = button;
            }

            Fields.Set(page, "swatches", swatches);
            Fields.Set(page, "movesRow", MakeOption(holder, "Moves", nameof(GameText.MovesRow), 5));
            Fields.Set(page, "clothesButton", SmallButton(holder, "Clothes", nameof(GameText.ToTheClothes), 6));
            Fields.Set(page, "doneButton", SmallButton(holder, "Back", nameof(GameText.Back), 7));
        }

        static void BuildClothes(Menu menu, CharacterPage page)
        {
            Transform holder = Page(menu, "Clothes", "clothesPage");
            StudioInterface.Heading(holder, "Title", nameof(GameText.ClothesTitle));
            Fields.Set(page, "hatRow", MakeOption(holder, "Hat", nameof(GameText.HatRow), 0));
            Fields.Set(page, "glassesRow", MakeOption(holder, "Glasses", nameof(GameText.GlassesRow), 1));
            Fields.Set(page, "outfitRow", MakeOption(holder, "Outfit", nameof(GameText.OutfitRow), 2));
            Text note = StudioInterface.RowNote(holder, "Needs", 3);
            Fields.Set(page, "clothesNote", note.transform.parent.gameObject);
            Fields.Set(page, "clothesNoteLabel", note);
            Fields.Set(page, "clothesDoneButton", SmallButton(holder, "Done", nameof(GameText.Done), 4));
            Fields.Set(page, "clothesBackButton", SmallButton(holder, "Back", nameof(GameText.Back), 5));
        }
    }
}
