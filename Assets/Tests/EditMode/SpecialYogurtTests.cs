using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class SpecialYogurtTests
    {
        [Test]
        public void InTheMorningThereIsOnlyPlainYogurt()
        {
            var supply = new YogurtSupply();
            supply.Reach(DayPhase.Morning);
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(YogurtKind.Plain, supply.Take(0f));
            }
        }

        [Test]
        public void EachBatchIsOfTheBestKindOfThatHour()
        {
            var supply = new YogurtSupply();
            supply.Reach(DayPhase.Morning);
            supply.Make();
            Assert.AreEqual((0, 0, 3), (supply.Sticky, supply.Explosive, supply.Waiting));
            Assert.AreEqual(YogurtKind.Plain, supply.Take(0f), "not ready before noon");
            supply.Reach(DayPhase.Afternoon);
            supply.Reach(DayPhase.Afternoon);
            Assert.AreEqual((3, 0, 0), (supply.Sticky, supply.Explosive, supply.Waiting));
            supply.Make();
            Assert.AreEqual((6, 0, 0), (supply.Sticky, supply.Explosive, supply.Waiting));
            supply.Reach(DayPhase.Night);
            Assert.AreEqual(0, supply.Explosive, "he has to make them");
            supply.Make();
            Assert.AreEqual((6, 3, 0), (supply.Sticky, supply.Explosive, supply.Waiting));
        }

        [Test]
        public void WithoutIngredientsThereAreNoSpecialYogurts()
        {
            var supply = new YogurtSupply();
            foreach (DayPhase phase in new[] { DayPhase.Morning, DayPhase.Afternoon, DayPhase.Night })
            {
                supply.Reach(phase);
                Assert.AreEqual(YogurtKind.Plain, supply.Take(0f), phase.ToString());
            }
        }

        [Test]
        public void InALevelThatStartsLaterHeHasAlreadyMadeSome()
        {
            var supply = new YogurtSupply();
            supply.Reach(DayPhase.Afternoon);
            supply.Reach(DayPhase.Afternoon);
            Assert.AreEqual((3, 0), (supply.Sticky, supply.Explosive));
        }

        [Test]
        public void WhenTheSpecialOnesRunOutHeStillHasPlainOnes()
        {
            var supply = new YogurtSupply();
            supply.Reach(DayPhase.Night);
            Assert.AreEqual(YogurtKind.Plain, supply.Take(0.99f), "he keeps some for later");
            for (int i = 0; i < 6; i++)
            {
                Assert.AreEqual(i < 3 ? YogurtKind.Explosive : YogurtKind.Sticky, supply.Take(0f));
            }

            Assert.AreEqual(YogurtKind.Plain, supply.Take(0f));
        }

        [Test]
        public void AnExplosionSendsPeopleAwayFromIt()
        {
            Vector3 way = Vector3.forward;
            Vector3 push = YogurtRecipe.PushFrom(YogurtKind.Explosive, Vector3.zero, new Vector3(-3f, 0.5f, -1f), way);
            Assert.Less(Vector3.Angle(push, new Vector3(-3f, 0f, -1f)), 1f);
            Assert.AreEqual(1f, push.magnitude, 0.001f);
            Assert.AreEqual(0f, push.y, 0.001f);
            // On their chest, and exactly behind them.
            Assert.Less(Vector3.Angle(way, YogurtRecipe.PushFrom(YogurtKind.Explosive, Vector3.zero, new Vector3(0f, -1f, 0.1f), way)), 1f);
            Assert.AreEqual(1f, YogurtRecipe.PushFrom(YogurtKind.Explosive, Vector3.zero, Vector3.back * 2f, way).magnitude, 0.001f);
            Assert.AreEqual(way, YogurtRecipe.PushFrom(YogurtKind.Sticky, Vector3.zero, Vector3.left, way));
            Assert.AreEqual(YogurtRecipe.PushFrom(YogurtKind.Explosive, Vector3.zero, Vector3.left * 2f, way),
                YogurtRecipe.PushFrom(YogurtKind.Giant, Vector3.zero, Vector3.left * 2f, way));
        }

        [Test]
        public void AGiantOneIsWorseThanAnyOther()
        {
            foreach (YogurtKind other in new[] { YogurtKind.Plain, YogurtKind.Sticky, YogurtKind.Explosive })
            {
                Assert.Greater(YogurtRecipe.Reach(YogurtKind.Giant), YogurtRecipe.Reach(other));
                Assert.Greater(YogurtRecipe.Lift(YogurtKind.Giant), YogurtRecipe.Lift(other));
                Assert.Greater(YogurtRecipe.Size(YogurtKind.Giant), YogurtRecipe.Size(other));
                Assert.GreaterOrEqual(YogurtRecipe.Stun(YogurtKind.Giant), YogurtRecipe.Stun(other));
            }

            Assert.IsTrue(YogurtRecipe.HitsEveryone(YogurtKind.Giant));
        }

        [Test]
        public void ThePuddleOnlySlowsWhoStandsInIt()
        {
            var puddle = new Vector3(5f, 1f, 5f);
            Assert.IsTrue(Yogurt.IsIn(puddle, puddle + new Vector3(1.2f, 0.2f, 1.2f)));
            Assert.IsFalse(Yogurt.IsIn(puddle, puddle + new Vector3(1.6f, 0f, 1.6f)));
            Assert.IsFalse(Yogurt.IsIn(puddle, puddle + Vector3.up * 1.5f), "on a rock above it");
        }

        [Test]
        public void EachKindHasItsColorFromThePalette()
        {
            var yogurt = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(YogurtAssets.PrefabPath).GetComponent<Yogurt>());
            ForestPalette palette = ForestPalette.Load();
            foreach ((string field, string color) in new[] { ("plain", palette.yogurt), ("sticky", palette.yogurtSticky), ("explosive", palette.yogurtExplosive) })
            {
                Assert.AreEqual("#" + color, "#" + ColorUtility.ToHtmlStringRGB(yogurt.FindProperty(field).colorValue));
            }
        }
    }
}
