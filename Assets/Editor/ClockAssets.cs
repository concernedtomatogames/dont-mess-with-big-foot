using UnityEngine;
using UnityEngine.UI;
using static DontMess.Editor.CameraInterface;

namespace DontMess.Editor
{
    /// <summary>Builds the clock on the screen. It is part of the proof meter's prefab, which has the clock of the match.</summary>
    public static class ClockAssets
    {
        static readonly Color Red = ForestPalette.Parse("D3202A");

        /// <summary>In the top right corner, across from the proof meter.</summary>
        public static void Build(Transform meter)
        {
            GameObject holder = Child(meter, "Clock");
            AddCanvas(holder, 5);
            Image paper = Paper(holder.transform, "Paper", Vector2.zero, new Vector2(330f, 122f));
            paper.rectTransform.anchorMin = paper.rectTransform.anchorMax = Vector2.one;
            paper.rectTransform.anchoredPosition = new Vector2(-192f, -84f);
            paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.4f);

            Image face = Drawing(paper.transform, "Clock");
            Place(face.rectTransform, new Vector2(-94f, 3f), new Vector2(92f, 92f));
            Image hour = Drawing(face.transform, "ClockHour");
            Fill(hour.rectTransform, 0f, 0f, 0f, 0f);
            Image minute = Drawing(face.transform, "ClockMinute");
            Fill(minute.rectTransform, 0f, 0f, 0f, 0f);
            Text label = Write(paper.transform, "Hour", Chunky, 38, Brown, TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 124f, 0f, 30f, 6f);
            label.text = DayTime.Label(DayTime.Start);

            var clock = holder.AddComponent<ClockPaper>();
            Fields.Set(clock, "paper", paper.rectTransform);
            Fields.Set(clock, "hourHand", hour.rectTransform);
            Fields.Set(clock, "minuteHand", minute.rectTransform);
            Fields.Set(clock, "label", label);
            Fields.Set(clock, "ink", Brown);
            Fields.Set(clock, "hurry", Red);
        }

        static Image Drawing(Transform parent, string name)
        {
            Image drawing = Child(parent, name).AddComponent<Image>();
            drawing.sprite = CameraAssets.Load<Sprite>(InterfaceImport.Folder + name + ".png");
            drawing.raycastTarget = false;
            return drawing;
        }
    }
}
