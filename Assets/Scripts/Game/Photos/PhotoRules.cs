using System;
using UnityEngine;

namespace DontMess
{
    /// <summary>Every number of the scoring in GDD.md. Edit them in Assets/Settings/PhotoRules.asset.</summary>
    [CreateAssetMenu(menuName = "Don't Mess/Photo Rules")]
    public sealed class PhotoRules : ScriptableObject
    {
        [Serializable]
        public struct ActivityPoints
        {
            public BigFootActivity activity;
            public int points;
        }

        [Tooltip("What a photo is worth before the multipliers.")]
        public ActivityPoints[] activities =
        {
            new() { activity = BigFootActivity.Standing, points = 100 },
            new() { activity = BigFootActivity.Walking, points = 100 },
            new() { activity = BigFootActivity.Running, points = 150 },
            new() { activity = BigFootActivity.Chasing, points = 150 },
            new() { activity = BigFootActivity.Gathering, points = 200 },
            new() { activity = BigFootActivity.Celebrating, points = 150 },
            new() { activity = BigFootActivity.InPit, points = 250 },
            new() { activity = BigFootActivity.Watering, points = 300 },
            new() { activity = BigFootActivity.WatchingTv, points = 350 },
            new() { activity = BigFootActivity.MakingYogurt, points = 400 },
            new() { activity = BigFootActivity.PettingDog, points = 450 },
            new() { activity = BigFootActivity.Sleeping, points = 500 },
            new() { activity = BigFootActivity.Dancing, points = 500 },
            new() { activity = BigFootActivity.WashingFeet, points = 300 },
            new() { activity = BigFootActivity.SkippingStones, points = 300 },
        };

        [Header("How much of his body shows, from 0 to 1")]
        [Range(0f, 1f)] public float bullseyeNeeds = 0.8f;
        [Range(0f, 1f)] public float cutOffBelow = 0.65f;
        [Tooltip("With less than this, nobody could tell that it is him.")]
        [Range(0f, 1f)] public float almostNothingBelow = 0.08f;
        public float cutOff = 0.5f;
        public float onlyAFoot = 0.1f;

        [Header("Where he is in the photo, as a share of its side")]
        public float bullseye = 1.5f;
        [Range(0f, 0.5f)] public float bullseyeReach = 0.09f;
        public float thirds = 1.5f;
        [Range(0f, 0.5f)] public float thirdsReach = 0.065f;

        [Header("How tall he is in the photo, as a share of its side")]
        public float closeUp = 2f;
        [Range(0f, 1f)] public float closeUpStarts = 0.3f;
        [Range(0f, 1f)] public float closeUpComplete = 0.6f;

        [Header("How near him the photographer is, in meters, whatever the zoom")]
        public float danger = 1.5f;
        [Tooltip("He throws yogurt from this far.")]
        public float dangerStarts = 14f;
        [Tooltip("This close he notices someone at his side too.")]
        public float dangerComplete = 5f;

        [Header("How steady the photographer is")]
        public float crouching = 1.25f;
        public float jumping = 0.5f;
        public float sprinting = 0.4f;

        [Header("What is on the lens")]
        public float yogurt = 0.5f;

        [Header("The light")]
        public float sunFlare = 0.6f;
        public float windowGlare = 0.4f;
        [Tooltip("At night, without the flash or too far for it.")]
        public float tooDark = 0.1f;

        [Header("The same activity again")]
        [Tooltip("With one photo of it in the van or in their own hand, with two and so on. The last one stays.")]
        public float[] repeats = { 0.7f, 0.5f };

        [Header("The same photo again, which is worth nothing")]
        [Tooltip("He is less than this many meters away from where he was.")]
        public float samePlace = 3f;
        [Tooltip("From him, the camera is less than this many degrees to one side.")]
        public float sameSide = 25f;
        [Tooltip("He is less than this many times taller or smaller in it.")]
        public float sameHeight = 1.35f;
        [Tooltip("He is this near the same part of the photo, as a share of its side.")]
        [Range(0f, 1f)] public float sameMiddle = 0.25f;
        [Tooltip("It counts anyway if it is worth this many times as much as the first one.")]
        public float sameUnlessTimes = 2f;

        [Header("Stars")]
        [Tooltip("Points for 2, 3, 4 and 5 stars.")]
        public int[] stars = { 100, 250, 500, 900 };

        public int PointsOf(BigFootActivity activity)
        {
            foreach (ActivityPoints one in activities)
            {
                if (one.activity == activity)
                {
                    return one.points;
                }
            }

            throw new ArgumentException("No points for " + activity, nameof(activity));
        }
    }
}
