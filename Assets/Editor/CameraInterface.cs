using System.Collections.Generic;
using UnityEngine;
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
            film.text = Film.Size.ToString();
            Image flash = Child(holder.transform, "Flash").AddComponent<Image>();
            flash.sprite = Picture("Bolt");
            flash.color = FlashYellow;
            flash.raycastTarget = false;
            Place(flash.rectTransform, new Vector2(52f - HalfPhoto, 110f - HalfPhoto), new Vector2(52f, 52f));

            var viewfinder = holder.AddComponent<Viewfinder>();
            Fields.Set(viewfinder, "filmLabel", film);
            Fields.Set(viewfinder, "flashIcon", flash);
            Fields.Set(viewfinder, "noFilm", Penalty);
            Fields.Set(viewfinder, "cracks", Cracks(holder.transform, new[]
            {
                new Vector3(250f, 210f, 620f), new Vector3(-270f, -120f, 760f), new Vector3(60f, -40f, 1150f),
            }));
            Fields.Set(viewfinder, "view", view);
            Fields.Set(viewfinder, "zoomLabel", zoom);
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
        /// <param name="back">The middle of the back of the camera, looking at whoever holds it.</param>
        /// <param name="size">Of that back, in meters.</param>
        public static CameraDisplay BuildCameraDisplay(Transform polaroid, Renderer body, Pose back, Vector2 size)
        {
            const float pixels = 4000f;
            GameObject holder = Child(polaroid, "Display");
            holder.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var place = (RectTransform)holder.transform;
            place.sizeDelta = size * pixels;
            place.localScale = Vector3.one / pixels;
            place.SetLocalPositionAndRotation(back.position, back.rotation);

            // Like the little window of a real one.
            Image window = Child(place, "Window").AddComponent<Image>();
            window.color = Cream;
            window.raycastTarget = false;
            Vector2 corner = new(place.sizeDelta.x * 0.5f - 62f, 70f - place.sizeDelta.y * 0.5f);
            Place(window.rectTransform, corner, new Vector2(84f, 72f));
            Text counter = Write(window.transform, "Counter", Chunky, 60, Brown, TextAnchor.MiddleCenter);
            Fill(counter.rectTransform, 0f, 0f, 0f, 0f);
            Image lamp = Child(place, "Lamp").AddComponent<Image>();
            lamp.sprite = Picture("Bolt");
            lamp.color = FlashYellow;
            lamp.raycastTarget = false;
            Place(lamp.rectTransform, corner + new Vector2(-88f, 0f), new Vector2(56f, 56f));

            var display = holder.AddComponent<CameraDisplay>();
            Fields.Set(display, "body", body);
            Fields.Set(display, "counter", counter);
            Fields.Set(display, "lamp", lamp);
            float side = Mathf.Min(place.sizeDelta.x, place.sizeDelta.y);
            Fields.Set(display, "cracks", Cracks(place, new[]
            {
                new Vector3(-0.22f * side, 0.18f * side, 0.55f * side), new Vector3(0.2f * side, 0.1f * side, 0.6f * side),
                new Vector3(-0.05f * side, -0.12f * side, 0.8f * side),
            }));
            return display;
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
