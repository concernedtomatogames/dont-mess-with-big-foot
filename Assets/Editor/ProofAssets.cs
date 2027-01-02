using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;

namespace DontMess.Editor
{
    /// <summary>Builds the proof meter: the object that the network shares, which also has the level, the clock, the end of the match, its strip of paper and the newspaper.</summary>
    public static class ProofAssets
    {
        public const string MeterPath = "Assets/Prefabs/ProofMeter.prefab";

        static readonly Color Teal = ForestPalette.Parse("2F7F79");

        [MenuItem("Tools/Big Foot/Rebuild Proof Meter")]
        public static void Rebuild()
        {
            var root = new GameObject("ProofMeter", typeof(NetworkObject), typeof(ProofMeter), typeof(MatchLevel), typeof(MatchClock), typeof(MatchFlow), typeof(FrontPage), typeof(MatchProgress));
            Fields.Set(root.GetComponent<MatchLevel>(), "levels", LevelAssets.All());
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

        /// <summary>The van banks the photos, and drives home by the road at the end.</summary>
        public static void BuildVan(GameObject van)
        {
            Ensure<Van>(van);
            Ensure<VanWheels>(van);
            new ForestMaterials().Dress(van);
            // It moves in the end, so Unity can't count on finding it always in the same place.
            GameObjectUtility.SetStaticEditorFlags(van, 0);
            var engine = Ensure<AudioSource>(van);
            engine.clip = CameraAssets.Load<AudioClip>("Assets/Sounds/engine.wav");
            engine.loop = true;
            engine.playOnAwake = false;
            engine.spatialBlend = 1f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.minDistance = 5f;
            engine.maxDistance = 90f;
            var ground = GameObject.Find("/World/Ground").GetComponent<Collider>();
            // The road goes on further than the ground. From its last point the van just drives straight.
            Bounds land = ground.bounds;
            Vector3[] road = ForestLayout.Load().road.Skip(1)
                .TakeWhile(at => land.Contains(new Vector3(at.x, land.center.y, at.y)))
                .Select(at => ForestBuilder.OnGround(ground, at)).ToArray();
            Fields.Set(Ensure<VanTrips>(van), "road", road);
        }

        static T Ensure<T>(GameObject holder) where T : Component =>
            holder.TryGetComponent(out T there) ? there : holder.AddComponent<T>();

        /// <summary>
        /// The front page. It doesn't darken the forest around it, because a layer over the whole screen costs too much.
        /// </summary>
        public static void BuildNewspaper(GameObject holder)
        {
            // Under the button prompt.
            AddCanvas(holder, 8);
            holder.AddComponent<AudioSource>().playOnAwake = false;

            Image page = Paper(holder.transform, "Page", new Vector2(0f, 40f), new Vector2(1180f, 930f));
            page.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.6f);
            Transform on = page.transform;
            Text name = Write(on, "Name", Hand, 40, Brown, TextAnchor.MiddleCenter);
            Place(name.rectTransform, new Vector2(0f, 405f), new Vector2(1080f, 50f));
            Say(name, nameof(GameText.NewspaperName));
            Rule(on, 374f);
            Text headline = Write(on, "Headline", Chunky, 104, Brown, TextAnchor.MiddleCenter);
            Place(headline.rectTransform, new Vector2(0f, 302f), new Vector2(1080f, 124f));
            // One line, however long it is in each language.
            MenuInterface.Shrinks(headline, 104);
            Rule(on, 232f);

            Image frame = Block(on, "Frame", Brown);
            Place(frame.rectTransform, new Vector2(-262f, -68f), new Vector2(548f, 548f));
            RawImage picture = Child(frame.transform, "Picture").AddComponent<RawImage>();
            picture.raycastTarget = false;
            Fill(picture.rectTransform, 6f, 6f, 6f, 6f);
            Text caption = Write(on, "Caption", Hand, 34, Brown, TextAnchor.MiddleCenter);
            Place(caption.rectTransform, new Vector2(-262f, -372f), new Vector2(560f, 48f));
            MenuInterface.Shrinks(caption, 34);

            Text story = Write(on, "Story", Hand, 38, Brown, TextAnchor.UpperLeft);
            Place(story.rectTransform, new Vector2(286f, 78f), new Vector2(470f, 250f));
            story.horizontalOverflow = HorizontalWrapMode.Wrap;
            Text title = Write(on, "RankingTitle", Chunky, 40, Orange, TextAnchor.MiddleLeft);
            Place(title.rectTransform, new Vector2(286f, -86f), new Vector2(470f, 54f));
            Say(title, nameof(GameText.Ranking));
            Text ranking = Write(on, "Ranking", Hand, 36, Brown, TextAnchor.UpperLeft);
            Place(ranking.rectTransform, new Vector2(286f, -252f), new Vector2(470f, 268f));

            var paper = holder.AddComponent<Newspaper>();
            Fields.Set(paper, "art", CameraAssets.Load<CameraArt>(CameraAssets.ArtPath));
            Fields.Set(paper, "page", page.rectTransform);
            Fields.Set(paper, "headline", headline);
            Fields.Set(paper, "picture", picture);
            Fields.Set(paper, "caption", caption);
            Fields.Set(paper, "story", story);
            Fields.Set(paper, "ranking", ranking);
        }

        static void Rule(Transform page, float height)
        {
            Image line = Block(page, "Rule", Brown);
            Place(line.rectTransform, new Vector2(0f, height), new Vector2(1080f, 5f));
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
