using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// What the menu shows while a player chooses who they are, in two pages: first the character, its color, their name and if they go in a
    /// wheelchair, and then what it wears. <see cref="LineUp"/> shows it, next to the friends. What they don't have yet can be tried on, but they leave
    /// with the last thing that is theirs. <see cref="Menu"/> opens the pages.
    /// </summary>
    public sealed class CharacterPage : MonoBehaviour
    {
        [SerializeField] LineUp lineUp;

        [Header("Character")]
        [SerializeField] InputField nameField;
        [Tooltip("What they are called if they write nothing.")]
        [SerializeField] Text usualName;
        [SerializeField] MenuOption characterRow;
        [SerializeField] Text aboutCharacter;
        [SerializeField] MenuOption colorRow;
        [Tooltip("One for each color, in the order of ClothesColor.All.")]
        [SerializeField] Button[] swatches;
        [SerializeField] RectTransform swatchMark;
        [SerializeField] MenuOption movesRow;
        [SerializeField] Button clothesButton;
        [SerializeField] Button doneButton;

        [Header("Clothes")]
        [SerializeField] MenuOption hatRow;
        [SerializeField] MenuOption glassesRow;
        [SerializeField] MenuOption outfitRow;
        [SerializeField] GameObject clothesNote;
        [SerializeField] Text clothesNoteLabel;
        [SerializeField] Button clothesBackButton;
        [SerializeField] Button clothesDoneButton;

        Look shown;
        bool isOpen;

        public Button ClothesButton => clothesButton;

        public Button DoneButton => doneButton;

        public Button ClothesBackButton => clothesBackButton;

        public Button ClothesDoneButton => clothesDoneButton;

        public GameObject FirstRow => characterRow.gameObject;

        public GameObject FirstClothesRow => hatRow.gameObject;

        public bool IsWriting => isOpen && nameField.isFocused;

        public void StopWriting() => nameField.DeactivateInputField();

        static T[] All<T>() where T : Enum => (T[])Enum.GetValues(typeof(T));

        void Awake()
        {
            characterRow.Chosen += index => Become((CharacterKind)index);
            hatRow.Chosen += index => Try(shown.With((Hat)index), Looks.ItemOf((Hat)index));
            glassesRow.Chosen += index => Try(shown.With((Glasses)index), Looks.ItemOf((Glasses)index));
            outfitRow.Chosen += index => Try(shown.With((Outfit)index), Looks.ItemOf((Outfit)index));
            colorRow.Chosen += Dye;
            movesRow.Chosen += index => SitDown(index == 1);
            for (int i = 0; i < swatches.Length; i++)
            {
                int color = i;
                swatches[i].onClick.AddListener(() => Dye(color));
            }

            nameField.characterLimit = PlayerName.Longest;
            nameField.onEndEdit.AddListener(Rename);
        }

        void OnEnable() => GameText.LanguageChanged += WriteAgain;

        void OnDisable() => GameText.LanguageChanged -= WriteAgain;

        /// <summary>Call it when one of its pages opens.</summary>
        public void Write()
        {
            isOpen = true;
            Progress.Player.Choose(Looks.ItemOf(Looks.Chosen.Character));
            int slot = Studio.Current.TryGetMe(out Studio.Member me) ? me.Slot : 0;
            shown = Looks.Chosen;
            shown.Color = (byte)shown.ColorFor(slot);
            nameField.SetTextWithoutNotify(Progress.Player.Name);
            usualName.text = PlayerName.Usual.Length > 0 ? PlayerName.Usual : GameText.Photographer(slot);
            WriteAgain();
        }

        /// <summary>Call it when the menu shows anything else.</summary>
        public void Close()
        {
            if (isOpen)
            {
                isOpen = false;
                lineUp.Preview = null;
                Progress.Player.Save();
            }
        }

        void Become(CharacterKind character) =>
            Try(shown.With(character).With(Looks.GlassesAs(character)), Looks.ItemOf(character));

        void Try(Look wanted, Unlock item)
        {
            shown = wanted;
            if (Progress.Player.Choose(item))
            {
                Studio.Current.Bring();
            }

            WriteAgain();
        }

        void Dye(int color)
        {
            shown.Color = (byte)color;
            Progress.Player.Color = ClothesColor.All[color].Id;
            Studio.Current.Bring();
            WriteAgain();
        }

        void SitDown(bool sits)
        {
            shown.InWheelchair = sits;
            Progress.Player.InWheelchair = sits;
            Studio.Current.Bring();
            WriteAgain();
        }

        void Rename(string wanted)
        {
            Progress.Player.Name = wanted;
            nameField.SetTextWithoutNotify(Progress.Player.Name);
            if (Studio.Current != null)
            {
                Studio.Current.Bring();
            }
        }

        void WriteAgain()
        {
            if (!isOpen)
            {
                return;
            }

            lineUp.Preview = shown;
            static string Name(Unlock item) => Progress.Player.Has(item) ? GameText.Of(item) : GameText.Locked(item);
            characterRow.Show(All<CharacterKind>().Select(one => Name(Looks.ItemOf(one))).ToArray(), (int)shown.Character);
            Unlock character = Looks.ItemOf(shown.Character);
            aboutCharacter.text = Progress.Player.Has(character) ? GameText.About(shown.Character) : PackingPage.NeedsFor(character);
            colorRow.Show(ClothesColor.All.Select(GameText.Of).ToArray(), shown.Color);
            swatchMark.position = swatches[shown.Color].transform.position;
            movesRow.Show(new[] { GameText.OnFoot, GameText.InWheelchair }, shown.InWheelchair ? 1 : 0);

            hatRow.Show(All<Hat>().Select(one => Name(Looks.ItemOf(one))).ToArray(), (int)shown.Hat);
            glassesRow.Show(All<Glasses>().Select(one => Name(Looks.ItemOf(one))).ToArray(), (int)shown.Glasses);
            outfitRow.Show(All<Outfit>().Select(one => Name(Looks.ItemOf(one))).ToArray(), (int)shown.Outfit);
            Unlock[] missing = new[] { Looks.ItemOf(shown.Hat), Looks.ItemOf(shown.Glasses), Looks.ItemOf(shown.Outfit) }
                .Where(one => !Progress.Player.Has(one)).ToArray();
            clothesNote.SetActive(missing.Length > 0);
            clothesNoteLabel.text = string.Join("\n", missing.Select(PackingPage.NeedsFor).Distinct());
        }
    }
}
