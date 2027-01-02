using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DontMess.Editor
{
    /// <summary>Builds the viewfinder, the score of each photo and the button prompt. Colors are the ones of palette.md.</summary>
    public static class CameraInterface
    {
        const int Lines = 7;
        const float LineStep = 82f;
        /// <summary>Half of the photo's square in the viewfinder, on a screen 1080 tall.</summary>
        const float HalfPhoto = PhotoFrame.Side * 1080f / 2f;
        const float SideMiddle = (HalfPhoto + 960f) / 2f;

        internal static readonly Color Cream = ForestPalette.Parse("FFF3DC");
        internal static readonly Color Brown = ForestPalette.Parse("3B2A20");
        internal static readonly Color Orange = ForestPalette.Parse("D9691E");
        static readonly Color Penalty = ForestPalette.Parse("D3202A");
        static readonly Color FlashYellow = ForestPalette.Parse("FFD23F");

        internal static Font Chunky => CameraAssets.Load<Font>("Assets/Fonts/LilitaOne-Regular.ttf");

        internal static Font Hand => CameraAssets.Load<Font>("Assets/Fonts/PatrickHand-Regular.ttf");

        static Sprite Picture(string name) => CameraAssets.Load<Sprite>(InterfaceImport.Folder + name + ".png");

        public static void BuildViewfinder(GameObject holder)
        {
            AddCanvas(holder, 0);
            RawImage view = Child(holder.transform, "Lens").AddComponent<RawImage>();
            view.material = CameraAssets.Load<Material>(CameraAssets.ViewfinderMaterial);
            view.raycastTarget = false;
            view.rectTransform.anchorMin = Vector2.zero;
            view.rectTransform.anchorMax = Vector2.one;
            view.rectTransform.offsetMin = view.rectTransform.offsetMax = Vector2.zero;

            Text zoom = Write(holder.transform, "Zoom", Hand, 44, Cream, TextAnchor.LowerRight);
            Place(zoom.rectTransform, new Vector2(HalfPhoto - 108f, 40f - HalfPhoto), new Vector2(160f, 60f));
            zoom.text = "x1.0";

            // On the other side of the zoom, and the bolt over it.
            Text film = Write(holder.transform, "Film", Hand, 44, Cream, TextAnchor.LowerLeft);
            Place(film.rectTransform, new Vector2(108f - HalfPhoto, 40f - HalfPhoto), new Vector2(160f, 60f));
            film.text = CameraModel.Of(CameraKind.Standard).Film.ToString();
            Image flash = Child(holder.transform, "Flash").AddComponent<Image>();
            flash.sprite = Picture("Bolt");
            flash.color = FlashYellow;
            flash.raycastTarget = false;
            Place(flash.rectTransform, new Vector2(52f - HalfPhoto, 110f - HalfPhoto), new Vector2(52f, 52f));

            // Over the cracks, where whoever aims looks.
            Image note = Paper(holder.transform, "Broken", new Vector2(0f, 20f), new Vector2(720f, 190f));
            note.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            Text title = Write(note.transform, "Title", Chunky, 64, Penalty, TextAnchor.MiddleCenter);
            Fill(title.rectTransform, 30f, 74f, 30f, 14f);
            Say(title, nameof(GameText.CameraBroken));
            Text advice = Write(note.transform, "Advice", Hand, 40, Brown, TextAnchor.MiddleCenter);
            MenuInterface.Shrinks(advice, 40);
            Fill(advice.rectTransform, 36f, 18f, 36f, 106f);
            advice.text = GameText.TakeItToTheVan;

            var viewfinder = holder.AddComponent<Viewfinder>();
            Fields.Set(viewfinder, "brokenNote", note.GetComponent<CanvasGroup>());
            Fields.Set(viewfinder, "brokenAdvice", advice);
            Fields.Set(viewfinder, "glass", BuildGlass(holder));
            Fields.Set(viewfinder, "filmLabel", film);
            Fields.Set(viewfinder, "flashIcon", flash);
            Fields.Set(viewfinder, "noFilm", Penalty);
            Fields.Set(viewfinder, "cracks", Cracks(holder.transform, new[]
            {
                new Vector3(250f, 210f, 620f), new Vector3(-270f, -120f, 760f), new Vector3(60f, -40f, 1150f),
                new Vector3(-240f, 250f, 820f),
            }));
            Fields.Set(viewfinder, "view", view);
            Fields.Set(viewfinder, "zoomLabel", zoom);
            note.transform.SetAsLastSibling();
            note.gameObject.SetActive(false);
        }

        /// <summary>One for each hit that a camera takes.</summary>
        /// <param name="places">Its middle in x and y, and its size in z.</param>
        static Object[] Cracks(Transform parent, Vector3[] places)
        {
            var made = new Object[CameraDamage.Most];
            for (int i = 0; i < made.Length; i++)
            {
                RawImage crack = Child(parent, "Crack" + (i + 1)).AddComponent<RawImage>();
                crack.texture = CameraAssets.Load<Texture2D>(InterfaceImport.Folder + "Crack.png");
                crack.raycastTarget = false;
                Place(crack.rectTransform, places[i], new Vector2(places[i].z, places[i].z));
                // So they don't look like the same one.
                crack.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 97f * i);
                made[i] = crack;
            }

            return made;
        }

        /// <summary>
        /// The shots left, the cracks and the light of the flash, on the body of the camera. A canvas and not a model, because
        /// all of it changes during the match.
        /// </summary>
        public static CameraDisplay BuildCameraDisplay(Transform polaroid, Renderer body)
        {
            // Measured on Polaroid.blend, in meters. Its lens looks forward.
            const float top = 0.0503f;
            const float back = -0.0203f;
            const float pixels = 4000f;
            GameObject holder = Child(polaroid, "Display");
            holder.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var place = (RectTransform)holder.transform;
            place.sizeDelta = Vector2.zero;
            place.localScale = Vector3.one / pixels;
            place.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Quaternion lies = Quaternion.Euler(90f, 0f, 0f);

            // Next to the slot on the top, which is what whoever carries it sees. Like the little window of a real one.
            Image frame = Child(place, "Window").AddComponent<Image>();
            frame.color = Brown;
            frame.raycastTarget = false;
            Put(frame.rectTransform, new Vector3(0.052f, top, -0.002f), lies, new Vector2(0.032f, 0.026f));
            Image paper = Child(frame.transform, "Paper").AddComponent<Image>();
            paper.color = Cream;
            paper.raycastTarget = false;
            Fill(paper.rectTransform, 7f, 7f, 7f, 7f);
            Text counter = Write(frame.transform, "Counter", Chunky, 84, Brown, TextAnchor.MiddleCenter);
            Fill(counter.rectTransform, 0f, 0f, 0f, 0f);
            Image lamp = Child(place, "Lamp").AddComponent<Image>();
            lamp.sprite = Picture("Bolt");
            lamp.color = FlashYellow;
            lamp.raycastTarget = false;
            Put(lamp.rectTransform, new Vector3(-0.052f, top, -0.002f), lies, new Vector2(0.026f, 0.026f));

            Object[] cracks = Cracks(place, new Vector3[CameraDamage.Most]);
            Put(((RawImage)cracks[0]).rectTransform, new Vector3(0.004f, top + 0.0018f, -0.003f), lies, new Vector2(0.05f, 0.05f));
            Put(((RawImage)cracks[1]).rectTransform, new Vector3(0.034f, 0.012f, back), Quaternion.Euler(0f, 0f, 70f), new Vector2(0.075f, 0.075f));
            Put(((RawImage)cracks[2]).rectTransform, new Vector3(0.012f, -0.026f, back), Quaternion.Euler(0f, 0f, 200f), new Vector2(0.1f, 0.1f));
            Put(((RawImage)cracks[3]).rectTransform, new Vector3(-0.03f, 0.014f, back), Quaternion.Euler(0f, 0f, 310f), new Vector2(0.08f, 0.08f));

            var stains = new Object[5];
            for (int i = 0; i < stains.Length; i++)
            {
                RawImage stain = Child(place, "Stain" + i).AddComponent<RawImage>();
                stain.texture = CameraAssets.Load<Texture2D>("Assets/Textures/Yogurt/Yogurt_Splat" + i % 3 + ".png");
                stain.raycastTarget = false;
                stain.enabled = false;
                stains[i] = stain;
            }

            // Two for whoever carries it, and the rest for the others, on both sides of the lens.
            var half = new Vector2(0.034f, 0.034f);
            Put(((RawImage)stains[0]).rectTransform, new Vector3(-0.026f, top + 0.0012f, 0.004f), lies, half);
            Put(((RawImage)stains[1]).rectTransform, new Vector3(-0.036f, 0.004f, back - 0.0008f), Quaternion.Euler(0f, 0f, 40f), new Vector2(0.045f, 0.045f));
            for (int i = 2; i < stains.Length; i++)
            {
                Vector2 at = new[] { new Vector2(-0.046f, -0.030f), new Vector2(0.048f, 0.030f), new Vector2(0.044f, -0.034f) }[i - 2];
                Put(((RawImage)stains[i]).rectTransform, new Vector3(at.x, at.y, FrontOf(polaroid, body, at) + 0.0012f),
                    Quaternion.Euler(0f, 180f, i * 75f), half);
            }

            var display = holder.AddComponent<CameraDisplay>();
            Fields.Set(display, "stains", stains);
            Fields.Set(display, "body", body);
            Fields.Set(display, "counter", counter);
            Fields.Set(display, "lamp", lamp);
            Fields.Set(display, "cracks", cracks);
            return display;

            static void Put(RectTransform thing, Vector3 at, Quaternion turn, Vector2 size)
            {
                Place(thing, Vector2.zero, size * pixels);
                thing.localPosition = at * pixels;
                thing.localRotation = turn;
            }
        }

        static Volume BuildGlass(GameObject holder)
        {
            const string path = "Assets/Settings/ViewfinderGlass.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                // An asset of the project and not made while playing, or Unity leaves its shader out of the build.
                var colors = profile.Add<ChromaticAberration>();
                colors.name = nameof(ChromaticAberration);
                colors.intensity.Override(0.35f);
                AssetDatabase.AddObjectToAsset(colors, profile);
                AssetDatabase.SaveAssets();
            }

            var glass = holder.AddComponent<Volume>();
            glass.sharedProfile = profile;
            glass.priority = 10f;
            glass.enabled = false;
            return glass;
        }

        /// <summary>How far forward the camera reaches there, seen from the front.</summary>
        static float FrontOf(Transform polaroid, Renderer body, Vector2 at)
        {
            Mesh mesh = body.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 toCamera = polaroid.worldToLocalMatrix * body.transform.localToWorldMatrix;
            Vector3[] points = System.Array.ConvertAll(mesh.vertices, toCamera.MultiplyPoint3x4);
            int[] corners = mesh.triangles;
            float front = float.NegativeInfinity;
            for (int i = 0; i < corners.Length; i += 3)
            {
                Vector3 a = points[corners[i]], b = points[corners[i + 1]], c = points[corners[i + 2]];
                float whole = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(whole) < 1e-12f)
                {
                    continue;
                }

                float v = ((at.x - a.x) * (c.y - a.y) - (c.x - a.x) * (at.y - a.y)) / whole;
                float w = ((b.x - a.x) * (at.y - a.y) - (at.x - a.x) * (b.y - a.y)) / whole;
                if (v >= 0f && w >= 0f && v + w <= 1f)
                {
                    front = Mathf.Max(front, a.z + v * (b.z - a.z) + w * (c.z - a.z));
                }
            }

            return float.IsInfinity(front) ? throw new System.InvalidOperationException("The camera has nothing at " + at) : front;
        }

        public static void BuildScore(GameObject holder)
        {
            AddCanvas(holder, 20);
            holder.AddComponent<AudioSource>().playOnAwake = false;

            RawImage print = Child(holder.transform, "Print").AddComponent<RawImage>();
            print.raycastTarget = false;
            Place(print.rectTransform, new Vector2(-SideMiddle, 10f), new Vector2(PhotoPrint.Width, PhotoPrint.Height) * 0.76f);
            print.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
            var shade = print.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shade.effectDistance = new Vector2(5f, -9f);

            var strips = new List<Object>();
            float[] tilts = { -1.6f, 1.8f, -2.2f, 1.2f, -1.4f, 2.1f, -1.8f };
            float[] shifts = { -8f, 10f, -4f, 14f, -10f, 8f, 0f };
            for (int i = 0; i < Lines; i++)
            {
                Image strip = Paper(holder.transform, "Line" + (i + 1), new Vector2(SideMiddle + shifts[i], 300f - i * LineStep), new Vector2(468f, 104f));
                strip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilts[i]);
                bool activity = i == 0;
                Text name = Write(strip.transform, "Name", activity ? Hand : Chunky, activity ? 44 : 35, Brown, TextAnchor.MiddleLeft);
                Fill(name.rectTransform, 46f, 0f, 110f, 6f);
                Text value = Write(strip.transform, "Value", Chunky, 42, Orange, TextAnchor.MiddleRight);
                Fill(value.rectTransform, 200f, 0f, 44f, 6f);
                strips.Add(strip.rectTransform);
            }

            Image total = Paper(holder.transform, "Total", new Vector2(SideMiddle, -260f), new Vector2(400f, 190f));
            total.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            Text number = Write(total.transform, "Points", Chunky, 92, Brown, TextAnchor.MiddleCenter);
            Fill(number.rectTransform, 0f, 62f, 0f, 14f);
            var stars = new List<Object>();
            for (int i = 0; i < 5; i++)
            {
                Image star = Child(total.transform, "Star" + (i + 1)).AddComponent<Image>();
                star.raycastTarget = false;
                Place(star.rectTransform, new Vector2((i - 2) * 54f, -46f), new Vector2(58f, 58f));
                stars.Add(star);
            }

            var feedback = holder.AddComponent<ScoreFeedback>();
            Fields.Set(feedback, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(feedback, "strips", strips.ToArray());
            Fields.Set(feedback, "total", total.rectTransform);
            Fields.Set(feedback, "totalLabel", number);
            Fields.Set(feedback, "stars", stars.ToArray());
            Fields.Set(feedback, "fullStar", Picture("Star"));
            Fields.Set(feedback, "emptyStar", Picture("StarEmpty"));
            Fields.Set(feedback, "printImage", print);
            Fields.Set(feedback, "ink", Brown);
            Fields.Set(feedback, "bonus", Orange);
            Fields.Set(feedback, "penalty", Penalty);
        }

        public static void BuildPrompt(GameObject holder)
        {
            AddCanvas(holder, 10);
            Image paper = Paper(holder.transform, "Paper", new Vector2(0f, -452f), new Vector2(340f, 96f));
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            Text label = Write(paper.transform, "Label", Chunky, 38, Brown, TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 0f, 0f, 0f, 6f);
            var prompt = holder.AddComponent<Prompt>();
            Fields.Set(prompt, "paper", paper.rectTransform);
            Fields.Set(prompt, "label", label);
            Fields.Set(prompt, "keyColor", Orange);
        }

        internal static void AddCanvas(GameObject holder, int order)
        {
            var canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Everything keeps its place next to the square of the photo, which depends on the height.
            scaler.matchWidthOrHeight = 1f;
        }

        internal static Image Paper(Transform parent, string name, Vector2 place, Vector2 size)
        {
            Image paper = Child(parent, name).AddComponent<Image>();
            paper.sprite = Picture("Strip");
            paper.type = Image.Type.Sliced;
            paper.pixelsPerUnitMultiplier = 1.25f;
            paper.raycastTarget = false;
            Place(paper.rectTransform, place, size);
            paper.gameObject.AddComponent<CanvasGroup>();
            return paper;
        }

        /// <summary>A page of the scrapbook, for photos and notes on top of it.</summary>
        internal static Image ScrapbookPage(Transform parent, Vector2 place, Vector2 size)
        {
            Image page = Child(parent, "Page").AddComponent<Image>();
            page.sprite = Picture("Page");
            page.type = Image.Type.Sliced;
            page.raycastTarget = false;
            Place(page.rectTransform, place, size);
            return page;
        }

        /// <summary>A piece of tape that holds the top of something.</summary>
        internal static void Tape(Transform on, Vector2 place, float turn, float width = 118f)
        {
            Image tape = Child(on, "Tape").AddComponent<Image>();
            tape.sprite = Picture("Tape");
            tape.raycastTarget = false;
            Place(tape.rectTransform, place, new Vector2(width, width * 0.33f));
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
        }

        /// <summary>A rubber stamp with a word in it.</summary>
        internal static GameObject Stamp(Transform on, string key, Vector2 place, Vector2 size, Color ink, float turn)
        {
            Image frame = Child(on, "Stamp").AddComponent<Image>();
            frame.sprite = Picture("Stamp");
            frame.color = ink;
            frame.raycastTarget = false;
            Place(frame.rectTransform, place, size);
            frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
            Text word = Write(frame.transform, "Word", Chunky, Mathf.RoundToInt(size.y * 0.42f), ink, TextAnchor.MiddleCenter);
            Fill(word.rectTransform, 0f, 0f, 0f, 4f);
            Say(word, key);
            return frame.gameObject;
        }

        internal static Text Write(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor)
        {
            Text text = Child(parent, name).AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>For a label that always says the same. In the game it follows the language of the player.</summary>
        /// <param name="key">The name of one of the texts of <see cref="GameText"/>.</param>
        internal static void Say(Text label, string key)
        {
            Fields.Set(label.gameObject.AddComponent<GameLabel>(), "key", key);
            label.text = GameText.Get(key);
        }

        internal static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child;
        }

        /// <summary>From the middle of its parent.</summary>
        internal static void Place(RectTransform thing, Vector2 place, Vector2 size)
        {
            thing.anchorMin = thing.anchorMax = new Vector2(0.5f, 0.5f);
            thing.sizeDelta = size;
            thing.anchoredPosition = place;
        }

        internal static void Fill(RectTransform thing, float left, float bottom, float right, float top)
        {
            thing.anchorMin = Vector2.zero;
            thing.anchorMax = Vector2.one;
            thing.offsetMin = new Vector2(left, bottom);
            thing.offsetMax = new Vector2(-right, -top);
        }
    }
}
