using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    public enum BodyPart : byte
    {
        Head,
        Body,
        Arm,
        Hand,
        Leg,
        Foot,
    }

    /// <summary>
    /// Points spread evenly over Bigfoot's skin that move with his bones. Counting how many of them a camera sees tells how
    /// much of him is in a photo. Assets/Editor/BigFootPoints.cs chooses them.
    /// </summary>
    public sealed class BigFootBody : MonoBehaviour
    {
        [Serializable]
        public struct SkinPoint
        {
            public Transform bone;
            public Vector3 position;
            public BodyPart part;
        }

        // A leaf or the ground may touch his skin without hiding it.
        const float Slack = 0.12f;

        /// <summary>The one in the match, or null.</summary>
        public static BigFootBody Current { get; private set; }

        [SerializeField] SkinPoint[] points = Array.Empty<SkinPoint>();

        /// <summary>What he is doing now. Whoever moves him sets it, on every computer.</summary>
        public BigFootActivity Activity { get; set; }

        public SkinPoint[] Points
        {
            get => points;
            set => points = value;
        }

        /// <summary>The parts of him that showed in the last look, one bit for each <see cref="BodyPart"/>.</summary>
        public int PartsSeen { get; private set; }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>What a photo taken now with this camera would show of him. The stance and the repeats are not filled in.</summary>
        public PhotoFacts Look(Camera camera)
        {
            Vector3 eye = camera.transform.position;
            var low = new Vector2(float.MaxValue, float.MaxValue);
            var high = new Vector2(float.MinValue, float.MinValue);
            int seen = 0;
            int glazed = 0;
            float nearest = float.MaxValue;
            PartsSeen = 0;
            foreach (SkinPoint point in points)
            {
                Vector3 place = point.bone.TransformPoint(point.position);
                Vector3 view = camera.WorldToViewportPoint(place);
                if (view.z <= camera.nearClipPlane || view.z > camera.farClipPlane)
                {
                    continue;
                }

                Vector2 inPhoto = PhotoFrame.FromViewport(view, camera.aspect);
                if (!PhotoFrame.Contains(inPhoto) || IsHidden(eye, place))
                {
                    continue;
                }

                seen++;
                glazed += PhotoLight.IsBehindGlass(eye, place) ? 1 : 0;
                PartsSeen |= 1 << (int)point.part;
                low = Vector2.Min(low, inPhoto);
                high = Vector2.Max(high, inPhoto);
                nearest = Mathf.Min(nearest, Vector3.Distance(eye, place));
            }

            const int handsAndFeet = (1 << (int)BodyPart.Hand) | (1 << (int)BodyPart.Foot);
            Vector2 middle = seen > 0 ? (low + high) / 2f : Vector2.zero;
            float height = seen > 0 ? high.y - low.y : 0f;
            return new PhotoFacts
            {
                Activity = Activity,
                Visible = points.Length > 0 ? (float)seen / points.Length : 0f,
                OnlyHandsOrFeet = seen > 0 && (PartsSeen & ~handsAndFeet) == 0,
                Middle = middle,
                Height = height,
                Distance = nearest,
                ThroughGlass = glazed * 2 > seen,
                View = new PhotoView { Camera = eye, BigFoot = transform.position, Middle = middle, Height = height },
            };
        }

        static bool IsHidden(Vector3 eye, Vector3 place) => IsHidden(eye, place, out _);

        static bool IsHidden(Vector3 eye, Vector3 place, out RaycastHit by)
        {
            Vector3 way = place - eye;
            float distance = way.magnitude;
            // Bushes are triggers, and they hide him too.
            return Physics.Raycast(eye, way / distance, out by, Mathf.Max(distance - Slack, 0f), Layers.BlocksSight, QueryTriggerInteraction.Collide);
        }

        /// <summary>What stands between this camera and him, for the messages of the playtests.</summary>
        public string WhatHidesHim(Camera camera)
        {
            Vector3 eye = camera.transform.position;
            var hides = new SortedDictionary<string, int>();
            foreach (SkinPoint point in points)
            {
                Vector3 place = point.bone.TransformPoint(point.position);
                bool isInside = PhotoFrame.Contains(PhotoFrame.FromViewport(camera.WorldToViewportPoint(place), camera.aspect));
                string what = !isInside ? "outside of the photo"
                    : !IsHidden(eye, place, out RaycastHit by) ? PhotoLight.IsBehindGlass(eye, place) ? "behind glass" : "in sight"
                    : "behind " + by.collider.name + ", " + point.part;
                hides[what] = hides.TryGetValue(what, out int many) ? many + 1 : 1;
            }

            return string.Join("; ", hides);
        }
    }
}
