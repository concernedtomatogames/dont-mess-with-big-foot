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

        static readonly Color Highlight = ForestPalette.Parse("E8843C");
        static readonly Color Teal = ForestPalette.Parse("2F7F79");

        public static void Build(GameObject holder, Session session, Transform view)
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
            Title(title.transform, "Start", GameText.TitleStart, 84, 420f);
            Title(title.transform, "End", GameText.TitleEnd, 168, 290f);

            var menu = holder.AddComponent<Menu>();
            Fields.Set(menu, "session", session);
            Fields.Set(menu, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(menu, "view", view);
            Fields.Set(menu, "events", events);
            Fields.Set(menu, "title", title);

            Transform main = Page(menu, "Main", "mainPage");
            Fields.Set(menu, "hostButton", MakeButton(main, "Host", GameText.Host, 0));
            Fields.Set(menu, "joinButton", MakeButton(main, "Join", GameText.Join, 1));
            Fields.Set(menu, "settingsButton", MakeButton(main, "Settings", GameText.Settings, 2));
            Fields.Set(menu, "quitButton", MakeButton(main, "Quit", GameText.Quit, 3));

            Transform join = Page(menu, "Join", "joinPage");
            Fields.Set(menu, "addressField", MakeField(join, "Address", GameText.Address, 0));
            Fields.Set(menu, "connectButton", MakeButton(join, "Connect", GameText.Connect, 1));
            Fields.Set(menu, "joinBackButton", MakeButton(join, "Back", GameText.Back, 2));

            Transform connecting = Page(menu, "Connecting", "connectingPage");
            Note(connecting, "Words", GameText.Connecting, 0);
            Fields.Set(menu, "cancelButton", MakeButton(connecting, "Cancel", GameText.Cancel, 1));

            Transform pause = Page(menu, "Pause", "pausePage");
            Fields.Set(menu, "resumeButton", MakeButton(pause, "Resume", GameText.KeepPlaying, 0));
            Fields.Set(menu, "pauseSettingsButton", MakeButton(pause, "Settings", GameText.Settings, 1));
            Fields.Set(menu, "leaveButton", MakeButton(pause, "Leave", GameText.Leave, 2));
            Text address = Note(pause, "HostAddress", "", 3);
            Fields.Set(menu, "hostAddress", address.transform.parent.gameObject);
            Fields.Set(menu, "hostAddressLabel", address);

            Transform settings = Page(menu, "Settings", "settingsPage");
            Fields.Set(menu, "sensitivitySlider", MakeSlider(settings, "Sensitivity", GameText.Sensitivity, 0));
            Fields.Set(menu, "volumeSlider", MakeSlider(settings, "Volume", GameText.Volume, 1));
            Fields.Set(menu, "settingsBackButton", MakeButton(settings, "Back", GameText.Back, 2));

            Image message = Strip(holder.transform, "Message", -460f, new Vector2(700f, 92f), 0.8f);
            Text words = Write(message.transform, "Words", Hand, 34, Brown, TextAnchor.MiddleCenter);
            Fill(words.rectTransform, 40f, 0f, 40f, 6f);
            Fields.Set(menu, "message", message.gameObject);
            Fields.Set(menu, "messageLabel", words);
        }

        /// <summary>The ones of the project, so 2.19 can change them all in one place.</summary>
        static void UseActions(InputSystemUIInputModule input)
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

        static Transform Page(Menu menu, string name, string field)
        {
            GameObject page = Child(menu.transform, name);
            FillParent(page);
            Fields.Set(menu, field, page);
            return page.transform;
        }

        static void FillParent(GameObject thing) => Fill((RectTransform)thing.transform, 0f, 0f, 0f, 0f);

        static void Title(Transform parent, string name, string words, int size, float height)
        {
            Text text = Write(parent, name, Chunky, size, Cream, TextAnchor.MiddleCenter);
            text.text = words;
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

        static Button MakeButton(Transform parent, string name, string words, int row)
        {
            Image paper = Strip(parent, name, HeightOf(row), new Vector2(520f, 108f), TiltOf(row));
            Text label = Write(paper.transform, "Label", Chunky, 46, Brown, TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 0f, 0f, 0f, 6f);
            label.text = words;
            return Selectable<Button>(paper);
        }

        static T Selectable<T>(Image paper) where T : Selectable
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
            var field = Selectable<InputField>(paper);
            field.textComponent = text;
            field.characterLimit = 21;
            // With a gamepad, passing over it must not start to write.
            field.shouldActivateOnSelect = false;
            field.customCaretColor = true;
            field.caretColor = Brown;
            field.caretWidth = 3;
            field.selectionColor = new Color(Highlight.r, Highlight.g, Highlight.b, 0.6f);
            return field;
        }

        static Slider MakeSlider(Transform parent, string name, string words, int row)
        {
            Image paper = Strip(parent, name, HeightOf(row), new Vector2(620f, 112f), TiltOf(row));
            Text label = Write(paper.transform, "Label", Hand, 42, Brown, TextAnchor.MiddleLeft);
            Fill(label.rectTransform, 48f, 0f, 380f, 6f);
            label.text = words;

            GameObject track = Child(paper.transform, "Track");
            Fill((RectTransform)track.transform, 280f, 0f, 66f, 6f);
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

        static Image Block(Transform parent, string name, Color color)
        {
            Image block = Child(parent, name).AddComponent<Image>();
            block.color = color;
            block.raycastTarget = false;
            return block;
        }
    }
}
