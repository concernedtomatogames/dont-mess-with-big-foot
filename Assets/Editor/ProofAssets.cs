using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;

namespace DontMess.Editor
{
    /// <summary>Builds the proof meter: the object that the network shares, which also has the clock, its strip of paper and the win screen.</summary>
    public static class ProofAssets
    {
        public const string MeterPath = "Assets/Prefabs/ProofMeter.prefab";

        static readonly Color Teal = ForestPalette.Parse("2F7F79");

        [MenuItem("Tools/Big Foot/Rebuild Proof Meter")]
        public static void Rebuild()
        {
            var root = new GameObject("ProofMeter", typeof(NetworkObject), typeof(ProofMeter), typeof(MatchClock));
            ClockAssets.Build(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, MeterPath);
            Object.DestroyImmediate(root);
        }

        /// <summary>In the top left corner, where the photo of the viewfinder doesn't reach.</summary>
        public static void BuildBar(GameObject holder)
        {
            AddCanvas(holder, 5);
            holder.AddComponent<AudioSource>().playOnAwake = false;

            Image paper = Paper(holder.transform, "Paper", Vector2.zero, new Vector2(440f, 122f));
            paper.rectTransform.anchorMin = paper.rectTransform.anchorMax = new Vector2(0f, 1f);
            paper.rectTransform.anchoredPosition = new Vector2(248f, -84f);
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.2f);
            Text title = Write(paper.transform, "Title", Chunky, 34, Brown, TextAnchor.UpperLeft);
            Fill(title.rectTransform, 44f, 0f, 200f, 20f);
            title.text = GameText.ProofMeter;
            Text amount = Write(paper.transform, "Amount", Chunky, 32, Brown, TextAnchor.UpperRight);
            Fill(amount.rectTransform, 150f, 0f, 44f, 21f);

            // A brown line around cream, and the color inside.
            Image outline = Block(paper.transform, "Outline", Brown);
            outline.rectTransform.anchorMin = Vector2.zero;
            outline.rectTransform.anchorMax = new Vector2(1f, 0f);
            outline.rectTransform.offsetMin = new Vector2(42f, 26f);
            outline.rectTransform.offsetMax = new Vector2(-42f, 56f);
            Image inside = Block(outline.transform, "Inside", Cream);
            Fill(inside.rectTransform, 4f, 4f, 4f, 4f);
            Image fill = Block(inside.transform, "Fill", Teal);
            Fill(fill.rectTransform, 0f, 0f, 0f, 0f);

            Image gain = Paper(holder.transform, "Gain", Vector2.zero, new Vector2(250f, 92f));
            gain.rectTransform.anchorMin = gain.rectTransform.anchorMax = new Vector2(0f, 1f);
            gain.rectTransform.anchoredPosition = new Vector2(290f, -178f);
            gain.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
            Text points = Write(gain.transform, "Points", Chunky, 46, Orange, TextAnchor.MiddleCenter);
            Fill(points.rectTransform, 0f, 0f, 0f, 6f);

            var bar = holder.AddComponent<ProofBar>();
            Fields.Set(bar, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(bar, "paper", paper.rectTransform);
            Fields.Set(bar, "fill", fill);
            Fields.Set(bar, "amount", amount);
            Fields.Set(bar, "gain", gain.rectTransform);
            Fields.Set(bar, "gainLabel", points);
            Fields.Set(bar, "filling", Teal);
            Fields.Set(bar, "full", Orange);
        }

        /// <summary>A card over the forest. It doesn't darken the rest, because a layer over the whole screen costs too much.</summary>
        public static void BuildWin(GameObject holder)
        {
            // Under the button prompt.
            AddCanvas(holder, 8);
            holder.AddComponent<AudioSource>().playOnAwake = false;

            Image card = Paper(holder.transform, "Card", new Vector2(0f, 62f), new Vector2(1000f, 850f));
            card.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 0.8f);
            Text title = Write(card.transform, "Title", Chunky, 112, Brown, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0f, 322f), new Vector2(960f, 130f));
            title.text = GameText.Win;

            RawImage print = Child(card.transform, "Print").AddComponent<RawImage>();
            print.raycastTarget = false;
            Place(print.rectTransform, new Vector2(0f, -30f), new Vector2(PhotoPrint.Width, PhotoPrint.Height) * 0.86f);
            print.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f);
            var shade = print.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shade.effectDistance = new Vector2(5f, -9f);

            Text summary = Write(card.transform, "Summary", Hand, 50, Brown, TextAnchor.MiddleCenter);
            Place(summary.rectTransform, new Vector2(0f, -348f), new Vector2(960f, 70f));

            var win = holder.AddComponent<WinScreen>();
            Fields.Set(win, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(win, "card", card.rectTransform);
            Fields.Set(win, "print", print);
            Fields.Set(win, "summary", summary);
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
