using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class LevelTests
    {
        static readonly Weather Rain = new(1f, 0f);
        static readonly Weather Fog = new(0f, 1f);
        static readonly Weather Storm = new(1f, 0.85f);

        static LevelSettings[] Levels() => Enumerable.Range(1, GroupProgress.LevelCount)
            .Select(number => AssetDatabase.LoadAssetAtPath<LevelSettings>("Assets/Settings/Level" + number + ".asset")).ToArray();

        [Test]
        public void EveryLevelAsksForMoreThanTheOneBefore()
        {
            LevelSettings[] levels = Levels();
            CollectionAssert.AllItemsAreNotNull(levels, "Use Tools > Big Foot > Rebuild Levels");
            Assert.AreEqual(1f, levels[0].proof);
            for (int i = 1; i < levels.Length; i++)
            {
                Assert.Greater(levels[i].proof, levels[i - 1].proof);
            }
        }

        [Test]
        public void EveryLevelIsTheOneOfTheDesign()
        {
            LevelSettings[] levels = Levels();
            Assert.AreEqual(0f, levels[0].weather.Clouds, "a clear day");
            Assert.IsTrue(levels[1].weather.rain > 0f && levels[1].weather.fog == 0f, "heavy rain");
            Assert.IsTrue(levels[2].weather.rain == 0f && levels[2].weather.fog > 0f, "heavy fog");
            Assert.AreEqual(0f, levels[3].weather.Clouds, "a clear sunset");
            Assert.That(levels[3].startHour, Is.InRange(18f, DayTime.Nightfall));
            Assert.IsTrue(levels[4].weather.rain > 0f && levels[4].weather.fog > 0f, "a storm");
            Assert.AreEqual(1f, DayTime.Darkness(levels[4].startHour), 0.001f, "at night");
        }

        [Test]
        public void EveryLevelEndsAtThreeWhenItsTimeIsUp()
        {
            Assert.AreEqual(DayTime.HoursPerSecond, Levels()[0].HoursPerSecond, 1e-6f, "the first level has the usual day");
            foreach (LevelSettings level in Levels())
            {
                Assert.AreEqual(DayTime.End, DayTime.After(level.startHour, level.minutes * 60f, level.HoursPerSecond), 0.01f, level.name);
                Assert.Less(DayTime.After(level.startHour, level.minutes * 60f - 5f, level.HoursPerSecond), DayTime.End, level.name);
            }
        }

        [Test]
        public void TheMatchHasEveryLevelInOrder()
        {
            var match = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ProofMeter.prefab").GetComponent<MatchLevel>();
            Assert.IsNotNull(match, "the level of the match");
            SerializedProperty levels = new SerializedObject(match).FindProperty("levels");
            CollectionAssert.AreEqual(Levels(), Enumerable.Range(0, levels.arraySize).Select(i => levels.GetArrayElementAtIndex(i).objectReferenceValue).ToArray());
        }

        [TestCase(1, 1f, 6000)]
        [TestCase(1, 1.2f, 7200)]
        [TestCase(2, 1.4f, 12600)]
        [TestCase(4, 2f, 30000)]
        public void TheTargetGrowsWithTheLevel(int players, float level, int target)
        {
            Assert.AreEqual(target, ProofMeter.TargetFor(players, level));
            Assert.AreEqual(target, ProofMeter.TargetWith(players, 100, level));
            Assert.AreEqual(target + 1, ProofMeter.TargetWith(players, target, level), "whoever stays still needs a photo");
        }

        [TestCase(1, "-host")]
        [TestCase(3, "-level", "3")]
        [TestCase(1, "-level", "0")]
        [TestCase(GroupProgress.LevelCount, "-level", "99")]
        [TestCase(1, "-level", "storm")]
        public void ThePlaytestsChooseALevel(int level, params string[] arguments) =>
            Assert.AreEqual(level, LevelChoice.FromOptions(new LaunchOptions(arguments)));

        [Test]
        public void ClearWeatherChangesNothing()
        {
            Weather clear = default;
            Assert.AreEqual(Weather.ClearFogStart, clear.FogStart);
            Assert.AreEqual(Weather.ClearFogEnd, clear.FogEnd);
            Assert.AreEqual(Noises.Walking, Noises.OfSteps(Stance.Standing, 2f, clear));
            Assert.AreEqual(BigFootSenses.SightRange, BigFootSenses.SightAt(10f, clear));
            Assert.IsFalse(clear.HidesSun);
        }

        [Test]
        public void RainHidesFootstepsButNotTheEyes()
        {
            foreach (Stance stance in new[] { Stance.Sprinting, Stance.Standing, Stance.Crouching })
            {
                float steps = Noises.OfSteps(stance, 2f, Rain);
                Assert.Greater(steps, 0f);
                Assert.Less(steps, Noises.OfSteps(stance, 2f, default) * 0.5f, stance.ToString());
            }

            Assert.Greater(Noises.OfSteps(Stance.Sprinting, 5f, Rain), Noises.OfSteps(Stance.Standing, 2f, Rain));
            Assert.AreEqual(0f, Noises.OfSteps(Stance.Standing, 0f, Rain), "nobody hears who stands still");
            Assert.AreEqual(BigFootSenses.SightRange, BigFootSenses.SightAt(10f, Rain));
        }

        [Test]
        public void FogShortensTheSightOfEveryoneAndNotTheEars()
        {
            Assert.Less(BigFootSenses.SightAt(10f, Fog), BigFootSenses.SightRange * 0.7f);
            Assert.Less(BigFootSenses.SightAt(23f, Fog), BigFootSenses.SightRangeAtNight * 0.7f);
            Assert.AreEqual(Noises.Walking, Noises.OfSteps(Stance.Standing, 2f, Fog));
            foreach (Weather weather in new[] { Rain, Fog, Storm })
            {
                Assert.Less(weather.FogStart, weather.FogEnd);
                Assert.Less(weather.FogEnd, Weather.ClearFogEnd);
                Assert.Less(BigFootSenses.SightAt(10f, weather), weather.FogEnd, "nobody is seen by someone behind the fog");
                Assert.IsTrue(weather.HidesSun);
            }
        }

        [Test]
        public void TheSkyIsDarkerInTheRainAndNeverBlack()
        {
            var look = AssetDatabase.LoadAssetAtPath<DayLook>("Assets/Settings/DayLook.asset");
            DayMoment clear = look.At(10f);
            DayMoment rainy = look.At(10f, Rain);
            Assert.Less(rainy.horizon.grayscale, clear.horizon.grayscale * 0.85f);
            Assert.Less(rainy.lightStrength, clear.lightStrength * 0.5f);
            DayMoment storm = look.At(23f, Storm);
            Assert.Less(storm.stars, 0.01f);
            Assert.Greater(storm.shadeAround.grayscale, look.At(23f).shadeAround.grayscale * 0.95f, "enough light to walk");
            DayMoment foggy = look.At(10f, Fog);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(foggy.horizon[i], foggy.skyTop[i], 0.01f, "fog overhead too");
            }
        }

        [Test]
        public void TheSceneHasOneRain()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            RainView[] all = Object.FindObjectsByType<RainView>(FindObjectsInactive.Include);
            Assert.AreEqual(1, all.Length);
            Assert.AreEqual("Dont Mess/Rain", all[0].GetComponentInChildren<ParticleSystemRenderer>().sharedMaterial.shader.name);
        }
    }
}
