using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;
using static DontMess.Editor.MenuInterface;

namespace DontMess.Editor
{
    /// <summary>Builds the pages of the studio and the object that the network shares. Colors are the ones of palette.md.</summary>
    public static class StudioInterface
    {
        public const string PrefabPath = "Assets/Prefabs/Studio.prefab";

        // To the right of the column of the menu.
        const float BoardX = 420f;

        public static Studio RebuildPrefab()
        {
            var root = new GameObject("Studio", typeof(NetworkObject), typeof(Studio));
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<Studio>();
        }

        /// <param name="board">The cork in the studio, where the photos hang.</param>
        /// <param name="lineUp">The group, who pose there.</param>
        public static void Build(Menu menu, Transform board, LineUp lineUp)
        {
            var page = menu.gameObject.AddComponent<StudioPage>();
            Fields.Set(menu, "studio", page);

            Transform studio = Page(menu, "Studio", "studioPage");
            Heading(studio, "Title", nameof(GameText.StudioTitle));
            Fields.Set(page, "levelRow", MakeOption(studio, "Level", nameof(GameText.LevelRow), 0));
            Fields.Set(page, "levelNote", RowNote(studio, "LevelNote", 1));
            Fields.Set(menu, "characterButton", SmallButton(studio, "Character", nameof(GameText.YourCharacter), 2));
            Fields.Set(menu, "albumsButton", SmallButton(studio, "Albums", nameof(GameText.AlbumsTitle), 3));
            Fields.Set(menu, "studioSettingsButton", SmallButton(studio, "Settings", nameof(GameText.Settings), 4));
            Fields.Set(menu, "studioLeaveButton", SmallButton(studio, "Leave", nameof(GameText.LeaveGroup), 5));
            // Apart from the others, because nothing goes on without it.
            (Button go, Text goLabel) = ChangingButton(studio, "Go", nameof(GameText.ContinueToTheBags), 6.8f);
            MakePrimary(go);
            Fields.Set(page, "goButton", go);
            Fields.Set(page, "goLabel", goLabel);
            // Over the title.
            Text address = RowNote(studio, "HostAddress", -3);
            Fields.Set(menu, "studioAddress", address.transform.parent.gameObject);
            Fields.Set(menu, "studioAddressLabel", address);

            BuildWall(studio, board, page);
            BuildAlbums(menu, page);
            CharacterInterface.Build(menu, lineUp);
            PackingInterface.Build(menu);
        }

        static void BuildWall(Transform studio, Transform board, StudioPage page)
        {
            Image list = Paper(studio, "People", new Vector2(BoardX, 482f), new Vector2(1080f, 76f));
            Text people = Write(list.transform, "Words", Hand, 32, Brown, TextAnchor.MiddleCenter);
            Shrinks(people, 32);
            Fill(people.rectTransform, 36f, 4f, 36f, 10f);
            Fields.Set(page, "people", people);

            var frames = new Object[GroupProgress.WallSize];
            var labels = new Object[GroupProgress.WallSize];
            for (int i = 0; i < frames.Length; i++)
            {
                // Four in a row, none of them straight.
                var place = new Vector2((i % 4 - 1.5f) * 318f, (1 - i / 4) * 316f);
                Image paper = Paper(board, "Photo" + i, place, new Vector2(240f, 296f));
                paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (i * 7 % 5 - 2) * 1.1f);
                RawImage picture = Child(paper.transform, "Picture").AddComponent<RawImage>();
                picture.raycastTarget = false;
                Place(picture.rectTransform, new Vector2(0f, 34f), new Vector2(200f, 200f));
                Text label = Write(paper.transform, "Label", Hand, 24, Brown, TextAnchor.MiddleCenter);
                Shrinks(label, 24);
                Place(label.rectTransform, new Vector2(0f, -104f), new Vector2(204f, 62f));
                Tape(paper.transform, new Vector2(i * 5 % 7 * 6f - 18f, 138f), (i * 11 % 5 - 2) * 3.5f);
                frames[i] = picture;
                labels[i] = label;
            }

            Fields.Set(page, "frames", frames);
            Fields.Set(page, "frameLabels", labels);
            Image empty = Paper(board, "EmptyWall", Vector2.zero, new Vector2(760f, 150f));
            Text words = Write(empty.transform, "Words", Hand, 40, Brown, TextAnchor.MiddleCenter);
            Fill(words.rectTransform, 30f, 0f, 30f, 6f);
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            Say(words, nameof(GameText.EmptyWall));
            Fields.Set(page, "emptyWall", empty.gameObject);
        }

        static void BuildAlbums(Menu menu, StudioPage page)
        {
            Transform albums = Page(menu, "Albums", "albumsPage");
            Heading(albums, "Title", nameof(GameText.AlbumsTitle));
            Fields.Set(menu, "albumsBackButton", SmallButton(albums, "Back", nameof(GameText.Back), 0));
            ScrapbookPage(albums, new Vector2(BoardX, 4f), new Vector2(1070f, 1040f));
            int count = Albums.All.Count;
            var stamps = new Object[count];
            var names = new Object[count];
            var rewards = new Object[count];
            for (int i = 0; i < count; i++)
            {
                Image paper = Paper(albums, Albums.All[i].Id, new Vector2(BoardX, 420f - i * 138f), new Vector2(1000f, 128f));
                paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 0.6f : -0.5f);
                Text name = Write(paper.transform, "Name", Chunky, 38, Brown, TextAnchor.MiddleLeft);
                Fill(name.rectTransform, 48f, 58f, 48f, 14f);
                Text reward = Write(paper.transform, "Reward", Hand, 32, Brown, TextAnchor.MiddleLeft);
                Shrinks(reward, 32);
                Fill(reward.rectTransform, 48f, 16f, 48f, 68f);
                names[i] = name;
                rewards[i] = reward;
                stamps[i] = Stamp(paper.transform, nameof(GameText.AlbumStamp), new Vector2(338f, 4f), new Vector2(236f, 81f), Teal, 5f - i % 3 * 3f);
            }

            Fields.Set(page, "albumNames", names);
            Fields.Set(page, "albumRewards", rewards);
            Fields.Set(page, "albumStamps", stamps);
        }

        internal static void Heading(Transform page, string name, string key) => MenuInterface.Title(page, name, key, 96, 400f);

        /// <summary>A button whose words change.</summary>
        /// <param name="key">What it says in the scene, before the game writes on it.</param>
        internal static (Button, Text) ChangingButton(Transform page, string name, string key, float row)
        {
            Button button = SmallButton(page, name, key, row);
            Object.DestroyImmediate(button.GetComponentInChildren<GameLabel>());
            Text label = button.GetComponentInChildren<Text>();
            Shrinks(label, 38);
            return (button, label);
        }

        /// <summary>Words that change, in the place of a row.</summary>
        internal static Text RowNote(Transform page, string name, int row)
        {
            Text words = Write(Row(page, name, 760f, row).transform, "Label", Hand, 32, Brown, TextAnchor.MiddleCenter);
            Shrinks(words, 32);
            Fill(words.rectTransform, 36f, 4f, 36f, 10f);
            return words;
        }
    }
}
