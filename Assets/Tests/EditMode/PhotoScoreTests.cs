using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public class PhotoScoreTests
    {
        PhotoRules rules;

        [SetUp]
        public void Load()
        {
            // The real values, so a change by mistake in the asset fails here.
            rules = AssetDatabase.LoadAssetAtPath<PhotoRules>("Assets/Settings/PhotoRules.asset");
            Assert.IsNotNull(rules);
        }

        /// <summary>A plain photo: all of him, small, from far away, and in no special place. Worth only the points of the activity.</summary>
        static PhotoFacts Plain(BigFootActivity activity = BigFootActivity.Standing) => new()
        {
            Activity = activity,
            Visible = 1f,
            Middle = new Vector2(0.78f, 0.5f),
            Height = 0.2f,
            Distance = 30f,
            Stance = Stance.Standing, Shaking = 1f,
        };

        PhotoScore Score(PhotoFacts photo) => PhotoScore.Of(photo, rules);

        ScoreReason[] Reasons(PhotoFacts photo) => Score(photo).Lines.Select(one => one.Reason).ToArray();

        [Test]
        public void YogurtOnTheLensTakesHalfOfThePoints()
        {
            PhotoFacts photo = Plain(BigFootActivity.Celebrating);
            int clean = Score(photo).Points;
            photo.YogurtOnLens = true;
            Assert.AreEqual(clean / 2, Score(photo).Points);
            CollectionAssert.AreEqual(new[] { ScoreReason.Yogurt }, Reasons(photo));
        }

        [Test]
        public void BadLightTakesPointsAway()
        {
            PhotoFacts sun = Plain(), glass = Plain(), dark = Plain(), night = Plain();
            sun.SunInLens = true;
            glass.ThroughGlass = true;
            dark.TooDark = dark.Night = true;
            night.Night = true;
            Assert.AreEqual(60, Score(sun).Points);
            Assert.AreEqual(40, Score(glass).Points);
            Assert.AreEqual(10, Score(dark).Points);
            Assert.AreEqual(100, Score(night).Points, "with the flash");
            CollectionAssert.AreEqual(new[] { ScoreReason.SunFlare }, Reasons(sun));
            CollectionAssert.AreEqual(new[] { ScoreReason.WindowGlare }, Reasons(glass));
            CollectionAssert.AreEqual(new[] { ScoreReason.TooDark }, Reasons(dark));
            Assert.IsTrue(Score(night).IsNight && !Score(sun).IsNight);
        }

        [Test]
        public void PanicShotOfTheDesignIsWorth30()
        {
            PhotoFacts photo = Plain(BigFootActivity.Chasing);
            photo.Visible = 0.5f;
            photo.Stance = Stance.Sprinting;
            PhotoScore score = Score(photo);
            Assert.AreEqual(30, score.Points);
            Assert.AreEqual(1, score.Stars);
        }

        [Test]
        public void DreamShotOfTheDesignIsWorth2531()
        {
            PhotoFacts photo = Plain(BigFootActivity.PettingDog);
            photo.Middle = new Vector2(1f / 3f, 0.5f);
            photo.Height = 0.9f;
            photo.Distance = 4f;
            photo.Stance = Stance.Crouching;
            PhotoScore score = Score(photo);
            Assert.AreEqual(2531, score.Points);
            Assert.AreEqual(5, score.Stars);
            CollectionAssert.AreEqual(new[] { ScoreReason.RuleOfThirds, ScoreReason.CloseUp, ScoreReason.Danger, ScoreReason.SteadyHands },
                score.Lines.Select(one => one.Reason));
        }

        /// <summary>He only stands there, but getting this close to him is hard. The photo of Screenshots/1.12-score.png.</summary>
        [Test]
        public void CloseShotOfTheDesignIsAlmostWorthFourStars()
        {
            PhotoFacts photo = Plain();
            photo.Middle = new Vector2(2f / 3f, 0.5f);
            photo.Height = 0.4925f;
            photo.Distance = 6f;
            photo.Stance = Stance.Crouching;
            PhotoScore score = Score(photo);
            Assert.AreEqual(449, score.Points);
            Assert.AreEqual(3, score.Stars);

            photo.Height = 0.6f;
            Assert.AreEqual(4, Score(photo).Stars, "with more zoom");
            photo.Distance = 20f;
            Assert.AreEqual(3, Score(photo).Stars, "with the zoom, but from a safe place");
        }

        [TestCase(BigFootActivity.Standing, 100)]
        [TestCase(BigFootActivity.Walking, 100)]
        [TestCase(BigFootActivity.Running, 150)]
        [TestCase(BigFootActivity.Chasing, 150)]
        [TestCase(BigFootActivity.Gathering, 200)]
        [TestCase(BigFootActivity.Celebrating, 250)]
        [TestCase(BigFootActivity.InPit, 250)]
        [TestCase(BigFootActivity.Watering, 300)]
        [TestCase(BigFootActivity.WatchingTv, 350)]
        [TestCase(BigFootActivity.MakingYogurt, 400)]
        [TestCase(BigFootActivity.PettingDog, 450)]
        [TestCase(BigFootActivity.Sleeping, 500)]
        [TestCase(BigFootActivity.Dancing, 500)]
        public void EveryActivityHasThePointsOfTheDesign(BigFootActivity activity, int points)
        {
            Assert.AreEqual(points, Score(Plain(activity)).Points);
        }

        [Test]
        public void EveryActivityAndReasonHasWords()
        {
            foreach (BigFootActivity one in System.Enum.GetValues(typeof(BigFootActivity)))
            {
                Assert.IsNotEmpty(GameText.Of(one));
            }

            foreach (ScoreReason one in System.Enum.GetValues(typeof(ScoreReason)))
            {
                if (one != ScoreReason.Activity)
                {
                    Assert.IsNotEmpty(GameText.Of(one));
                }
            }
        }

        [Test]
        public void BullseyeNeedsTheMiddleAndMostOfHisBody()
        {
            PhotoFacts photo = Plain();
            photo.Middle = new Vector2(0.5f, 0.5f);
            Assert.AreEqual(150, Score(photo).Points);
            photo.Visible = 0.75f;
            Assert.AreEqual(100, Score(photo).Points, "too little of him");
            photo.Visible = 1f;
            photo.Middle = new Vector2(0.5f, 0.9f);
            Assert.AreEqual(100, Score(photo).Points, "too high");
        }

        [Test]
        public void BullseyeAndRuleOfThirdsNeverComeTogether()
        {
            for (float x = 0f; x <= 1f; x += 0.01f)
            {
                PhotoFacts photo = Plain();
                photo.Middle = new Vector2(x, 0.5f);
                ScoreReason[] reasons = Reasons(photo);
                Assert.IsFalse(reasons.Contains(ScoreReason.Bullseye) && reasons.Contains(ScoreReason.RuleOfThirds), "at " + x);
            }
        }

        [Test]
        public void BothLinesOfTheGridCount()
        {
            foreach (float x in new[] { 1f / 3f, 2f / 3f })
            {
                PhotoFacts photo = Plain();
                photo.Middle = new Vector2(x, 0.4f);
                CollectionAssert.AreEqual(new[] { ScoreReason.RuleOfThirds }, Reasons(photo));
            }
        }

        [Test]
        public void ComingCloserNeverCostsPoints()
        {
            int before = 0;
            for (float height = 0f; height <= 1f; height += 0.02f)
            {
                PhotoFacts photo = Plain(BigFootActivity.Dancing);
                photo.Height = height;
                int now = Score(photo).Points;
                Assert.GreaterOrEqual(now, before, "at " + height);
                before = now;
            }

            Assert.AreEqual(1000, before, "a complete close-up is worth twice as much");
        }

        [TestCase(30f, 100)]
        [TestCase(14f, 100)]
        [TestCase(9.5f, 125)]
        [TestCase(5f, 150)]
        [TestCase(2f, 150)]
        public void BeingNearHimIsWorthMore(float distance, int points)
        {
            PhotoFacts photo = Plain();
            photo.Distance = distance;
            Assert.AreEqual(points, Score(photo).Points);
        }

        [Test]
        public void AFootIsNotCutOffToo()
        {
            PhotoFacts photo = Plain();
            photo.Visible = 0.1f;
            photo.OnlyHandsOrFeet = true;
            photo.Distance = 3f;
            photo.Middle = new Vector2(1f / 3f, 0.5f);
            CollectionAssert.AreEqual(new[] { ScoreReason.OnlyAFoot }, Reasons(photo));
            Assert.AreEqual(10, Score(photo).Points);
        }

        [Test]
        public void WithoutHimThereAreNoPoints()
        {
            PhotoFacts photo = Plain();
            photo.Visible = 0f;
            photo.Stance = Stance.Crouching;
            PhotoScore score = Score(photo);
            Assert.AreEqual(0, score.Points);
            Assert.AreEqual(1, score.Stars);
            CollectionAssert.AreEqual(new[] { ScoreReason.Nobody }, score.Lines.Select(one => one.Reason));
        }

        [TestCase(Stance.Airborne, 50)]
        [TestCase(Stance.Sprinting, 40)]
        [TestCase(Stance.Crouching, 125)]
        public void TheStanceCounts(Stance stance, int points)
        {
            PhotoFacts photo = Plain();
            photo.Stance = stance;
            Assert.AreEqual(points, Score(photo).Points);
        }

        [TestCase(0, 100)]
        [TestCase(1, 70)]
        [TestCase(2, 50)]
        [TestCase(5, 50)]
        public void TheSameActivityAgainIsWorthLess(int banked, int points)
        {
            PhotoFacts photo = Plain();
            photo.TimesBanked = banked;
            Assert.AreEqual(points, Score(photo).Points);
        }

        [TestCase(0, 1)]
        [TestCase(99, 1)]
        [TestCase(100, 2)]
        [TestCase(249, 2)]
        [TestCase(250, 3)]
        [TestCase(499, 3)]
        [TestCase(500, 4)]
        [TestCase(899, 4)]
        [TestCase(900, 5)]
        [TestCase(5000, 5)]
        public void StarsFollowTheDesign(int points, int stars)
        {
            Assert.AreEqual(stars, PhotoScore.StarsFor(points, rules));
        }
    }
}
