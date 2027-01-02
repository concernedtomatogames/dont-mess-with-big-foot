using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>Everything about a photo that its score depends on.</summary>
    public struct PhotoFacts
    {
        public BigFootActivity Activity;
        /// <summary>How much of his body is in the photo with nothing in front, from 0 to 1.</summary>
        public float Visible;
        /// <summary>True if only hands or feet show.</summary>
        public bool OnlyHandsOrFeet;
        /// <summary>The middle of what shows of him. (0, 0) is the bottom left corner of the photo and (1, 1) the top right.</summary>
        public Vector2 Middle;
        /// <summary>How tall he is, as a share of the photo's height.</summary>
        public float Height;
        /// <summary>Meters from the camera to the nearest part of him in the photo. The zoom doesn't change it.</summary>
        public float Distance;
        public Stance Stance;
        /// <summary>How much running and jumping matter with this camera. 1 is all.</summary>
        public float Shaking;
        public bool YogurtOnLens;
        /// <summary>The sun is in the photo, with nothing in front.</summary>
        public bool SunInLens;
        /// <summary>He is on the other side of a window.</summary>
        public bool ThroughGlass;
        /// <summary>It is night. That alone costs nothing.</summary>
        public bool Night;
        /// <summary>It is night, and the flash is off or doesn't reach him.</summary>
        public bool TooDark;
        /// <summary>How many photos of the same activity there are already, see <see cref="PhotoRepeats"/>.</summary>
        public int TimesSeen;
        public PhotoView View;
        /// <summary>The points of the best photo that looks the same as this one. 0 if there is none.</summary>
        public int PointsOfTheSame;
    }

    public enum ScoreReason : byte
    {
        Activity,
        Nobody,
        Bullseye,
        RuleOfThirds,
        CloseUp,
        Danger,
        SteadyHands,
        CutOff,
        OnlyAFoot,
        Shaky,
        Blurry,
        SeenIt,
        Yogurt,
        SunFlare,
        WindowGlare,
        TooDark,
        SamePhoto,
    }

    /// <summary>One line of the list that appears after the click.</summary>
    public readonly struct ScoreLine
    {
        public readonly ScoreReason Reason;
        public readonly float Multiplier;

        public ScoreLine(ScoreReason reason, float multiplier)
        {
            Reason = reason;
            Multiplier = multiplier;
        }

        public bool IsPenalty => Multiplier < 1f;
    }

    /// <summary>What a photo is worth, and why. The table is in GDD.md and its numbers in <see cref="PhotoRules"/>.</summary>
    public sealed class PhotoScore
    {
        readonly List<ScoreLine> lines = new();

        public BigFootActivity Activity { get; private set; }

        /// <summary>The points of the activity, before the lines. Zero if he isn't in the photo.</summary>
        public int Base { get; private set; }

        public int Points { get; private set; }

        /// <summary>From 1 to 5.</summary>
        public int Stars { get; private set; }

        public bool IsNight { get; private set; }

        /// <summary>First the bonuses and then the penalties, in the order they appear.</summary>
        public IReadOnlyList<ScoreLine> Lines => lines;

        public bool Has(ScoreReason reason) => lines.Exists(one => one.Reason == reason);

        public static PhotoScore Of(in PhotoFacts photo, PhotoRules rules)
        {
            var score = new PhotoScore { Activity = photo.Activity, IsNight = photo.Night };
            if (photo.Visible <= 0f)
            {
                score.lines.Add(new ScoreLine(ScoreReason.Nobody, 0f));
                score.Stars = 1;
                return score;
            }

            score.Base = rules.PointsOf(photo.Activity);
            bool almostNothing = photo.OnlyHandsOrFeet || photo.Visible < rules.almostNothingBelow;
            bool cutOff = photo.Visible < rules.cutOffBelow;

            // Neither is for a photo that misses half of him.
            if (!cutOff && !almostNothing)
            {
                Vector2 off = photo.Middle - new Vector2(0.5f, 0.5f);
                if (photo.Visible >= rules.bullseyeNeeds && Mathf.Abs(off.x) <= rules.bullseyeReach
                    && Mathf.Abs(off.y) <= rules.bullseyeReach * 1.5f)
                {
                    score.Add(ScoreReason.Bullseye, rules.bullseye);
                }
                else if (Mathf.Abs(Mathf.Abs(off.x) - 1f / 6f) <= rules.thirdsReach)
                {
                    score.Add(ScoreReason.RuleOfThirds, rules.thirds);
                }
            }

            if (!almostNothing)
            {
                float close = Mathf.InverseLerp(rules.closeUpStarts, rules.closeUpComplete, photo.Height);
                score.Add(ScoreReason.CloseUp, UpTo(rules.closeUp, close));
                float near = Mathf.InverseLerp(rules.dangerStarts, rules.dangerComplete, photo.Distance);
                score.Add(ScoreReason.Danger, UpTo(rules.danger, near));
            }

            if (photo.Stance == Stance.Crouching)
            {
                score.Add(ScoreReason.SteadyHands, rules.crouching);
            }

            if (almostNothing)
            {
                score.Add(ScoreReason.OnlyAFoot, rules.onlyAFoot);
            }
            else if (cutOff)
            {
                score.Add(ScoreReason.CutOff, rules.cutOff);
            }

            if (photo.Stance == Stance.Airborne)
            {
                score.Add(ScoreReason.Shaky, Eased(rules.jumping, photo.Shaking));
            }
            else if (photo.Stance == Stance.Sprinting)
            {
                score.Add(ScoreReason.Blurry, Eased(rules.sprinting, photo.Shaking));
            }

            if (photo.YogurtOnLens)
            {
                score.Add(ScoreReason.Yogurt, rules.yogurt);
            }

            if (photo.SunInLens)
            {
                score.Add(ScoreReason.SunFlare, rules.sunFlare);
            }

            if (photo.ThroughGlass)
            {
                score.Add(ScoreReason.WindowGlare, rules.windowGlare);
            }

            if (photo.TooDark)
            {
                score.Add(ScoreReason.TooDark, rules.tooDark);
            }

            // Whoever does it much better the second time keeps it, or a bad photo would be a punishment for the next one.
            if (photo.PointsOfTheSame > 0 && score.Multiplied() < photo.PointsOfTheSame * rules.sameUnlessTimes)
            {
                // Nothing else matters now, and with a long list there would be no strip left to say it.
                score.lines.Clear();
                score.Add(ScoreReason.SamePhoto, 0f);
            }
            else if (photo.TimesSeen > 0)
            {
                score.Add(ScoreReason.SeenIt, rules.repeats[Mathf.Min(photo.TimesSeen, rules.repeats.Length) - 1]);
            }

            score.Points = score.Multiplied();
            score.Stars = StarsFor(score.Points, rules);
            return score;
        }

        int Multiplied()
        {
            // In decimals, because 100 x 1.5 x 1.65 x 1.45 x 1.25 must not depend on how a float rounds.
            decimal points = Base;
            foreach (ScoreLine line in lines)
            {
                points *= (decimal)line.Multiplier;
            }

            return (int)decimal.Round(points, System.MidpointRounding.AwayFromZero);
        }

        public static int StarsFor(int points, PhotoRules rules)
        {
            int stars = 1;
            foreach (int needed in rules.stars)
            {
                if (points >= needed)
                {
                    stars++;
                }
            }

            return stars;
        }

        // A steadier camera loses less.
        static float Eased(float penalty, float shaking) => Mathf.Round(Mathf.Lerp(1f, penalty, shaking) * 100f) / 100f;

        // In steps of 0.05, so the number on the strip is the one that counts.
        static float UpTo(float most, float share) => Mathf.Round(Mathf.Lerp(1f, most, share) * 20f) / 20f;

        // A multiplier of 1 changes nothing, so it isn't worth a line.
        void Add(ScoreReason reason, float multiplier)
        {
            if (!Mathf.Approximately(multiplier, 1f))
            {
                lines.Add(new ScoreLine(reason, multiplier));
            }
        }
    }
}
