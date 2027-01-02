using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;

namespace DontMess.Editor
{
    /// <summary>Builds the menu: strips of paper in a column on the left, over the forest. Colors are the ones of palette.md.</summary>
    public static class MenuInterface
    {
        const float Middle = 420f;
        const float Step = 124f;
        const float Top = 90f;
        // Just enough for every row between the hint and the buttons at the bottom.
        const float RowStep = 47.5f;
        const float RowHeight = 45f;
        const float FirstRow = 402f;

        static readonly Color Highlight = ForestPalette.Parse("E8843C");
        internal static readonly Color Teal = ForestPalette.Parse("2F7F79");
        static readonly Color BrightTeal = ForestPalette.Parse("37958E");

        public static void Build(GameObject holder, Session session, Transform view, StudioRoom room)
        {
            // Over everything else.
            AddCanvas(holder, 40);
            holder.AddComponent<GraphicRaycaster>();
            holder.AddComponent<AudioSource>().playOnAwake = false;

            var events = new GameObject("Events", typeof(EventSystem));
            events.transform.SetParent(holder.transform, false);
            var input = events.AddComponent<InputSystemUIInputModule>();
            // A click beside the buttons must not leave the gamepad without a place to start from.
            input.deselectOnBackgroundClick = false;
            UseActions(input);

            GameObject title = Child(holder.transform, "Title");
            FillParent(title);
            Title(title.transform, "Start", nameof(GameText.TitleStart), 84, 420f);
            Title(title.transform, "End", nameof(GameText.TitleEnd), 168, 290f);

            var menu = holder.AddComponent<Menu>();
            Fields.Set(menu, "session", session);
            Fields.Set(menu, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(menu, "view", view);
            Fields.Set(menu, "room", room);
            Fields.Set(menu, "events", events);
            Fields.Set(menu, "title", title);

            Transform main = Page(menu, "Main", "mainPage");
            Fields.Set(menu, "hostButton", MakeButton(main, "Host", nameof(GameText.Host), 0));
            Fields.Set(menu, "joinButton", MakeButton(main, "Join", nameof(GameText.Join), 1));
            Fields.Set(menu, "settingsButton", MakeButton(main, "Settings", nameof(GameText.Settings), 2));
            Fields.Set(menu, "quitButton", MakeButton(main, "Quit", nameof(GameText.Quit), 3));

            Transform join = Page(menu, "Join", "joinPage");
            Fields.Set(menu, "addressField", MakeField(join, "Address", GameText.Address, 0));
            Fields.Set(menu, "addressLabel", join.Find("Address/Label").GetComponent<Text>());
            Fields.Set(menu, "connectButton", MakeButton(join, "Connect", nameof(GameText.Connect), 1));
            Fields.Set(menu, "joinBackButton", MakeButton(join, "Back", nameof(GameText.Back), 2));

            Transform connecting = Page(menu, "Connecting", "connectingPage");
            Fields.Set(menu, "connectingLabel", Note(connecting, "Words", GameText.Connecting, 0));
            Fields.Set(menu, "cancelButton", MakeButton(connecting, "Cancel", nameof(GameText.Cancel), 1));

            Transform pause = Page(menu, "Pause", "pausePage");
            Fields.Set(menu, "resumeButton", MakeButton(pause, "Resume", nameof(GameText.KeepPlaying), 0));
            Fields.Set(menu, "pauseSettingsButton", MakeButton(pause, "Settings", nameof(GameText.Settings), 1));
            Fields.Set(menu, "leaveButton", MakeButton(pause, "Leave", nameof(GameText.Leave), 2));
            Text address = Note(pause, "HostAddress", "", 3);
            Fields.Set(menu, "hostAddress", address.transform.parent.gameObject);
            Fields.Set(menu, "hostAddressLabel", address);

            Button back = BuildControls(menu, events);
            BuildSettings(menu, back);
            StudioInterface.Build(menu, StudioRoomBuilder.BoardOf(room), room.GetComponentInChildren<LineUp>(true));

            Image message = Strip(holder.transform, "Message", -460f, new Vector2(700f, 92f), 0.8f);
            Text words = Write(message.transform, "Words", Hand, 34, Brown, TextAnchor.MiddleCenter);
            Shrinks(words, 34);
            Fill(words.rectTransform, 40f, 0f, 40f, 6f);
            Fields.Set(menu, "message", message.gameObject);
            Fields.Set(menu, "messageLabel", words);
        }

        /// <summary>One page that leads to three, because all the settings don't fit in one.</summary>
        /// <param name="tableBack">The button that goes back from the table of the buttons.</param>
        static void BuildSettings(Menu menu, Button tableBack)
        {
            // Higher than the others, so there is room for a message under it.
            Transform settings = Page(menu, "Settings", "settingsPage");
            Fields.Set(menu, "gameSettingsButton", MakeButton(settings, "Game", nameof(GameText.GameSettings), -1));
            Fields.Set(menu, "screenSettingsButton", MakeButton(settings, "Screen", nameof(GameText.ScreenSettings), 0));
            Fields.Set(menu, "controlSettingsButton", MakeButton(settings, "Controls", nameof(GameText.Controls), 1));
            Fields.Set(menu, "resetButton", MakeButton(settings, "Reset", nameof(GameText.ResetSettings), 2));
            Button back = MakeButton(settings, "Back", nameof(GameText.Back), 3);

            var rows = menu.gameObject.AddComponent<SettingRows>();
            Fields.Set(menu, "rows", rows);

            Transform game = Page(menu, "GameSettings", "gameSettingsPage");
            Fields.Set(rows, "language", MakeOption(game, "Language", nameof(GameText.LanguageSetting), 0));
            Fields.Set(rows, "volume", MakeSlider(game, "Volume", nameof(GameText.Volume), 1));
            Fields.Set(rows, "music", MakeSlider(game, "Music", nameof(GameText.MusicVolume), 2));
            Fields.Set(rows, "effects", MakeSlider(game, "Effects", nameof(GameText.EffectsVolume), 3));
            Fields.Set(rows, "shake", MakeOption(game, "Shake", nameof(GameText.ScreenShake), 4));
            Fields.Set(rows, "microphone", MakeOption(game, "Microphone", nameof(GameText.MicrophoneSetting), 5));
            Fields.Set(rows, "calibrate", MakeOption(game, "Calibrate", nameof(GameText.CalibrateSetting), 6));
            Button gameBack = SmallButton(game, "Back", nameof(GameText.Back), 7);

            Transform screen = Page(menu, "ScreenSettings", "screenSettingsPage");
            Fields.Set(rows, "quality", MakeOption(screen, "Quality", nameof(GameText.Quality), 0));
            Fields.Set(rows, "resolution", MakeOption(screen, "Resolution", nameof(GameText.Resolution), 1));
            Fields.Set(rows, "fullscreen", MakeOption(screen, "Fullscreen", nameof(GameText.WindowMode), 2));
            Fields.Set(rows, "vSync", MakeOption(screen, "VSync", nameof(GameText.VSync), 3));
            Fields.Set(rows, "frameLimit", MakeOption(screen, "FrameLimit", nameof(GameText.FrameLimit), 4));
            Button screenBack = SmallButton(screen, "Back", nameof(GameText.Back), 5);

            Transform controls = Page(menu, "ControlSettings", "controlSettingsPage");
            Fields.Set(rows, "mouse", MakeSlider(controls, "Mouse", nameof(GameText.MouseSensitivity), 0));
            Fields.Set(rows, "stick", MakeSlider(controls, "Stick", nameof(GameText.StickSensitivity), 1));
            Fields.Set(rows, "verticalLook", MakeOption(controls, "VerticalLook", nameof(GameText.VerticalLook), 2));
            Fields.Set(rows, "raiseCamera", MakeOption(controls, "RaiseCamera", nameof(GameText.RaiseCamera), 3));
            Fields.Set(rows, "crouch", MakeOption(controls, "Crouch", nameof(GameText.Crouch), 4));
            Fields.Set(rows, "sprint", MakeOption(controls, "Sprint", nameof(GameText.Sprint), 5));
            Fields.Set(menu, "controlsButton", SmallButton(controls, "Buttons", nameof(GameText.ChangeButtons), 6));
            Button controlsBack = SmallButton(controls, "Back", nameof(GameText.Back), 7);

            Fields.Set(menu, "settingsBackButtons", back, gameBack, screenBack, controlsBack, tableBack);
        }

        /// <summary>
        /// A table in the middle of the screen, because it needs the whole height and the proof meter is on the left. The
        /// names of the buttons are written by <see cref="ControlsPage"/>.
        /// </summary>
        /// <returns>The button that goes back.</returns>
        static Button BuildControls(Menu menu, GameObject events)
        {
            const float nameX = -270f;
            const float keyX = 105f;
            const float padX = 370f;
            GameObject holder = Child(menu.transform, "Controls");
            FillParent(holder);
            Transform page = holder.transform;

            Image top = Paper(page, "Hint", new Vector2(0f, 480f), new Vector2(1060f, 84f));
            Text hint = Write(top.transform, "Words", Hand, 36, Brown, TextAnchor.MiddleCenter);
            Shrinks(hint, 36);
            Fill(hint.rectTransform, 36f, 4f, 36f, 10f);

            int count = KeyBindings.Shown.Count;
            var keys = new Button[count];
            var pads = new Button[count];
            int moves = 0;
            int lastPad = 0;
            for (int i = 0; i < count; i++)
            {
                PlayerAction action = KeyBindings.Shown[i];
                float y = FirstRow - i * RowStep;
                Image name = Small(page, action + "Name", new Vector2(nameX, y), 470f);
                Text words = Write(name.transform, "Label", Hand, 31, Brown, TextAnchor.MiddleLeft);
                Fill(words.rectTransform, 32f, 0f, 16f, 4f);
                Say(words, action.NameKey);
                keys[i] = Cell(page, action + "Key", new Vector2(keyX, y), 270f);
                if (action.HasGamepadButton)
                {
                    pads[i] = Cell(page, action + "Pad", new Vector2(padX, y), 250f);
                    lastPad = i;
                }
                else if (action.Part != null)
                {
                    moves++;
                }
            }

            // Moving is for the stick, and can't change.
            float middle = FirstRow - (moves - 1) * RowStep / 2f;
            Image stick = Paper(page, "Stick", new Vector2(padX, middle), new Vector2(250f, (moves - 1) * RowStep + RowHeight));
            Text stickName = Write(stick.transform, "Label", Chunky, 28, Brown, TextAnchor.MiddleCenter);
            Fill(stickName.rectTransform, 0f, 0f, 0f, 4f);
            Say(stickName, nameof(GameText.LeftStick));

            // The distractions are at the end, and a gamepad has no buttons for them.
            int slots = count - 1 - lastPad;
            middle = FirstRow - (count - 1 - (slots - 1) / 2f) * RowStep;
            Image zoom = Paper(page, "Slots", new Vector2(padX, middle), new Vector2(250f, (slots - 1) * RowStep + RowHeight));
            Text zoomName = Write(zoom.transform, "Label", Chunky, 28, Brown, TextAnchor.MiddleCenter);
            Shrinks(zoomName, 28);
            Fill(zoomName.rectTransform, 14f, 0f, 14f, 4f);
            Say(zoomName, nameof(GameText.ZoomButtons));

            Button reset = Cell(page, "Reset", new Vector2(-190f, -482f), 360f, nameof(GameText.ResetControls));
            Button back = Cell(page, "Back", new Vector2(190f, -482f), 360f, nameof(GameText.Back));
            foreach (Button big in new[] { reset, back })
            {
                ((RectTransform)big.transform).sizeDelta = new Vector2(360f, 84f);
                big.GetComponentInChildren<Text>().resizeTextMaxSize = 40;
            }

            for (int i = 0; i < count; i++)
            {
                bool last = i == count - 1;
                Go(keys[i], i == 0 ? back : keys[i - 1], last ? reset : keys[i + 1], null, pads[i]);
                if (pads[i] != null)
                {
                    Go(pads[i], pads[i - 1] != null ? pads[i - 1] : keys[i - 1], i == lastPad ? back : pads[i + 1], keys[i], null);
                }
            }

            Go(reset, keys[count - 1], keys[0], null, back);
            Go(back, pads[lastPad], keys[0], reset, null);

            var controls = holder.AddComponent<ControlsPage>();
            Fields.Set(controls, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(controls, "events", events);
            Fields.Set(controls, "voice", menu.GetComponent<AudioSource>());
            Fields.Set(controls, "hint", hint);
            Fields.Set(controls, "keys", (Object[])keys);
            Fields.Set(controls, "gamepadButtons", (Object[])pads);
            Fields.Set(controls, "resetButton", reset);
            Fields.Set(menu, "controlsPage", controls);
            return back;
        }

        // Unity guesses where each direction goes, and in a table with a hole it guesses wrong.
        static void Go(Selectable from, Selectable up, Selectable down, Selectable left, Selectable right) =>
            from.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = left,
                selectOnRight = right,
            };

        static Image Small(Transform parent, string name, Vector2 place, float width)
        {
            Image paper = Paper(parent, name, place, new Vector2(width, RowHeight));
            // The torn edge of the big strips would eat a small one.
            paper.pixelsPerUnitMultiplier = 2f;
            return paper;
        }

        /// <param name="key">Null if the words are the name of a button, which <see cref="ControlsPage"/> writes.</param>
        static Button Cell(Transform parent, string name, Vector2 place, float width, string key = null)
        {
            Image paper = Small(parent, name, place, width);
            Text label = Write(paper.transform, "Label", Chunky, 28, Brown, TextAnchor.MiddleCenter);
            Shrinks(label, 28);
            Fill(label.rectTransform, 14f, 2f, 14f, 6f);
            if (key != null)
            {
                Say(label, key);
            }

            return Selectable<Button>(paper);
        }

        /// <summary>Long words get smaller instead of leaving the paper.</summary>
        internal static void Shrinks(Text text, int size)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>The ones of the project. They stay the same whatever the player changes on the controls page.</summary>
        internal static void UseActions(InputSystemUIInputModule input)
        {
            const string path = "Assets/InputSystem_Actions.inputactions";
            var asset = CameraAssets.Load<InputActionAsset>(path);
            InputActionReference Find(string name)
            {
                foreach (Object one in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    // Unity keeps a hidden copy of each one for older projects.
                    if (one is InputActionReference reference && (one.hideFlags & HideFlags.HideInHierarchy) == 0
                        && reference.action == asset.FindAction("UI/" + name, true))
                    {
                        return reference;
                    }
                }

                throw new System.ArgumentException(path + " has no UI/" + name);
            }

            input.actionsAsset = asset;
            input.move = Find("Navigate");
            input.submit = Find("Submit");
            input.cancel = Find("Cancel");
            input.point = Find("Point");
            input.leftClick = Find("Click");
            input.rightClick = Find("RightClick");
            input.middleClick = Find("MiddleClick");
            input.scrollWheel = Find("ScrollWheel");
            input.trackedDevicePosition = null;
            input.trackedDeviceOrientation = null;
        }

        internal static Transform Page(Menu menu, string name, string field)
        {
            GameObject page = Child(menu.transform, name);
            FillParent(page);
            Fields.Set(menu, field, page);
            return page.transform;
        }

        internal static void FillParent(GameObject thing) => Fill((RectTransform)thing.transform, 0f, 0f, 0f, 0f);

        internal static void Title(Transform parent, string name, string key, int size, float height)
        {
            Text text = Write(parent, name, Chunky, size, Cream, TextAnchor.MiddleCenter);
            Say(text, key);
            Place(text.rectTransform, new Vector2(Middle, height), new Vector2(760f, size * 1.2f));
            KeepLeft(text.rectTransform);
            text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 2f);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Brown;
            outline.effectDistance = new Vector2(4f, -4f);
            var shade = text.gameObject.AddComponent<Shadow>();
            shade.effectColor = Brown;
            shade.effectDistance = new Vector2(0f, -9f);
        }

        /// <summary>Next to the left side of the screen, however wide it is.</summary>
        static void KeepLeft(RectTransform thing) => thing.anchorMin = thing.anchorMax = new Vector2(0f, 0.5f);

        static Image Strip(Transform parent, string name, float height, Vector2 size, float tilt)
        {
            Image paper = Paper(parent, name, new Vector2(Middle, height), size);
            KeepLeft(paper.rectTransform);
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            return paper;
        }

        static float HeightOf(int row) => Top - row * Step;

        static float TiltOf(int row) => row % 2 == 0 ? -1.2f : 1f;

        static Button MakeButton(Transform parent, string name, string key, int row)
        {
            Image paper = Strip(parent, name, HeightOf(row), new Vector2(520f, 108f), TiltOf(row));
            Text label = Write(paper.transform, "Label", Chunky, 46, Brown, TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 0f, 0f, 0f, 6f);
            Say(label, key);
            return Selectable<Button>(paper);
        }

        internal static T Selectable<T>(Image paper) where T : Selectable
        {
            paper.raycastTarget = true;
            var item = paper.gameObject.AddComponent<T>();
            item.targetGraphic = paper;
            item.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = Highlight,
                selectedColor = Highlight,
                pressedColor = Orange,
                disabledColor = Color.gray,
                colorMultiplier = 1f,
                fadeDuration = 0.06f,
            };
            paper.gameObject.AddComponent<MenuChoice>();
            return item;
        }

        /// <summary>Its words change, so <see cref="Menu"/> writes them.</summary>
        static Text Note(Transform parent, string name, string words, int row)
        {
            Image paper = Strip(parent, name, HeightOf(row), new Vector2(620f, 96f), TiltOf(row));
            Text label = Write(paper.transform, "Label", Hand, 40, Brown, TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 0f, 0f, 0f, 6f);
            label.text = words;
            return label;
        }

        static InputField MakeField(Transform parent, string name, string words, int row)
        {
            Image paper = Strip(parent, name, HeightOf(row), new Vector2(620f, 108f), TiltOf(row));
            Text label = Write(paper.transform, "Label", Hand, 42, Brown, TextAnchor.MiddleLeft);
            Fill(label.rectTransform, 48f, 0f, 420f, 6f);
            label.text = words;
            // The line under it says that it can be written on.
            Image line = Block(paper.transform, "Line", Teal);
            line.rectTransform.anchorMin = Vector2.zero;
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.offsetMin = new Vector2(200f, 26f);
            line.rectTransform.offsetMax = new Vector2(-48f, 31f);
            Text text = Write(paper.transform, "Text", Hand, 46, Brown, TextAnchor.MiddleLeft);
            Fill(text.rectTransform, 206f, 0f, 48f, 6f);
            text.supportRichText = false;
            InputField field = MakeField(paper, text);
            field.characterLimit = 21;
            return field;
        }

        static InputField MakeField(Image paper, Text text)
        {
            var field = Selectable<InputField>(paper);
            field.textComponent = text;
            // With a gamepad, passing over it must not start to write.
            field.shouldActivateOnSelect = false;
            field.customCaretColor = true;
            field.caretColor = Brown;
            field.caretWidth = 3;
            field.selectionColor = new Color(Highlight.r, Highlight.g, Highlight.b, 0.6f);
            return field;
        }

        /// <summary>A field as low as the other rows. While it is empty it shows other words, which the game writes.</summary>
        internal static InputField SmallField(Transform parent, string name, string key, int row)
        {
            Image paper = NamedRow(parent, name, key, row);
            Image line = Block(paper.transform, "Line", Teal);
            line.rectTransform.anchorMin = Vector2.zero;
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.offsetMin = new Vector2(360f, 20f);
            line.rectTransform.offsetMax = new Vector2(-40f, 24f);
            Text Words(string part, Color color)
            {
                Text words = Write(paper.transform, part, Hand, 38, color, TextAnchor.MiddleCenter);
                Fill(words.rectTransform, 360f, 0f, 40f, 6f);
                words.supportRichText = false;
                return words;
            }

            Text usual = Words("Usual", new Color(Brown.r, Brown.g, Brown.b, 0.55f));
            Text text = Words("Text", Brown);
            InputField field = MakeField(paper, text);
            field.placeholder = usual;
            return field;
        }

        /// <summary>One line of a page with many: lower than the others, and higher on the screen.</summary>
        internal static Image Row(Transform parent, string name, float width, float row)
        {
            // Under the proof meter, which stays there during a match.
            return Strip(parent, name, 262f - row * 90f, new Vector2(width, 84f), TiltOf(Mathf.FloorToInt(row)) * 0.5f);
        }

        internal static Button SmallButton(Transform parent, string name, string key, float row)
        {
            Image paper = Row(parent, name, 520f, row);
            Text label = Write(paper.transform, "Label", Chunky, 38, Brown, TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 0f, 0f, 0f, 6f);
            Say(label, key);
            return Selectable<Button>(paper);
        }

        /// <summary>The one that goes on, when a page has other buttons too: bigger, and in its own color, also while it is chosen.</summary>
        internal static void MakePrimary(Button button)
        {
            var paper = (RectTransform)button.transform;
            paper.sizeDelta = new Vector2(600f, 104f);
            KeepLeft(paper);
            ColorBlock colors = button.colors;
            colors.normalColor = Teal;
            colors.highlightedColor = colors.selectedColor = BrightTeal;
            button.colors = colors;
            button.GetComponentInChildren<Text>().color = CameraInterface.Cream;
        }

        /// <summary>A row with a name on the left. Its value goes on the right side.</summary>
        static Image NamedRow(Transform parent, string name, string key, int row)
        {
            Image paper = Row(parent, name, 760f, row);
            Text label = Write(paper.transform, "Label", Hand, 38, Brown, TextAnchor.MiddleLeft);
            Fill(label.rectTransform, 44f, 0f, 400f, 6f);
            Say(label, key);
            return paper;
        }

        internal static MenuOption MakeOption(Transform parent, string name, string key, int row)
        {
            Image paper = NamedRow(parent, name, key, row);
            Text value = Write(paper.transform, "Value", Chunky, 32, Brown, TextAnchor.MiddleCenter);
            // Not as tall as the paper, or long words would break in two lines before they get smaller.
            Shrinks(value, 32);
            Fill(value.rectTransform, 410f, 18f, 74f, 24f);
            Text left = Arrow(paper.transform, "Left", "<", 360f, 350f);
            Arrow(paper.transform, "Right", ">", 686f, 24f);
            var option = Selectable<MenuOption>(paper);
            Fields.Set(option, "valueLabel", value);
            Fields.Set(option, "leftArrow", left.rectTransform);
            return option;
        }

        static Text Arrow(Transform parent, string name, string sign, float left, float right)
        {
            Text arrow = Write(parent, name, Chunky, 40, Teal, TextAnchor.MiddleCenter);
            Fill(arrow.rectTransform, left, 0f, right, 6f);
            arrow.text = sign;
            return arrow;
        }

        static Slider MakeSlider(Transform parent, string name, string key, int row)
        {
            Image paper = NamedRow(parent, name, key, row);
            GameObject track = Child(paper.transform, "Track");
            Fill((RectTransform)track.transform, 385f, 0f, 50f, 6f);
            Image line = Block(track.transform, "Line", Brown);
            line.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            line.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(0f, 10f);
            Image fill = Block(track.transform, "Fill", Teal);
            fill.rectTransform.sizeDelta = new Vector2(0f, 10f);
            Image handle = Block(track.transform, "Handle", Brown);
            handle.rectTransform.sizeDelta = new Vector2(20f, 44f);

            // The slider sets the anchors from side to side, and these keep the line thin.
            var slider = Selectable<Slider>(paper);
            slider.fillRect = Thin(track.transform, fill);
            slider.handleRect = Thin(track.transform, handle);
            return slider;
        }

        // A slider stretches its parts over the whole height of their parent.
        static RectTransform Thin(Transform track, Image part)
        {
            RectTransform area = (RectTransform)Child(track, part.name + "Area").transform;
            float height = part.rectTransform.sizeDelta.y;
            area.anchorMin = new Vector2(0f, 0.5f);
            area.anchorMax = new Vector2(1f, 0.5f);
            area.sizeDelta = new Vector2(0f, height);
            part.transform.SetParent(area, false);
            part.rectTransform.sizeDelta = new Vector2(part.rectTransform.sizeDelta.x, 0f);
            return part.rectTransform;
        }

        internal static Image Block(Transform parent, string name, Color color)
        {
            Image block = Child(parent, name).AddComponent<Image>();
            block.color = color;
            block.raycastTarget = false;
            return block;
        }
    }
}
