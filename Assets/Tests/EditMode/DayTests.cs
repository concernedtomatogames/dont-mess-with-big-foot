using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class DayTests
    {
        static DayLook Look => AssetDatabase.LoadAssetAtPath<DayLook>("Assets/Settings/DayLook.asset");

        [TestCase(6f, DayPhase.Morning)]
        [TestCase(11.99f, DayPhase.Morning)]
        [TestCase(12f, DayPhase.Afternoon)]
        [TestCase(18.99f, DayPhase.Afternoon)]
        [TestCase(19f, DayPhase.Night)]
        [TestCase(27f, DayPhase.Night)]
        public void EveryHourHasItsPhase(float hour, DayPhase phase)
        {
            Assert.AreEqual(phase, DayTime.PhaseAt(hour));
        }

        [Test]
        public void TheDayTakesTwelveMinutes()
        {
            Assert.AreEqual(6f, DayTime.After(6f, 0, DayTime.HoursPerSecond));
            // The GDD: the morning lasts about 3.5 minutes, the afternoon 4 and the night 4.5.
            Assert.AreEqual(12f, DayTime.After(6f, 3.43 * 60, DayTime.HoursPerSecond), 0.02f);
            Assert.AreEqual(19f, DayTime.After(6f, 7.43 * 60, DayTime.HoursPerSecond), 0.02f);
            Assert.AreEqual(27f, DayTime.After(6f, 720, DayTime.HoursPerSecond), 0.001f);
        }

        [Test]
        public void TheClockStopsAtThreeAndNeverGoesBack()
        {
            Assert.AreEqual(27f, DayTime.After(6f, 5000, DayTime.HoursPerSecond));
            Assert.AreEqual(9f, DayTime.After(9f, -3, DayTime.HoursPerSecond), "a client whose clock is a little behind");
        }

        [Test]
        public void BigFootSeesLessAtNight()
        {
            Assert.AreEqual(BigFootSenses.SightRange, BigFootSenses.SightAt(6f));
            Assert.AreEqual(BigFootSenses.SightRange, BigFootSenses.SightAt(17f));
            Assert.AreEqual(BigFootSenses.SightRangeAtNight, BigFootSenses.SightAt(23f), 0.001f);
            Vector3 eyes = Vector3.up * BigFootSenses.EyeHeight;
            Vector3 someone = Vector3.forward * 32f;
            Assert.IsTrue(BigFootSenses.InCone(eyes, Vector3.forward, someone, BigFootSenses.SightAt(12f)), "by day");
            Assert.IsFalse(BigFootSenses.InCone(eyes, Vector3.forward, someone, BigFootSenses.SightAt(23f)), "at night");
            Assert.Greater(BigFootSenses.Suspicion(1f, 18f, Stance.Standing),
                BigFootSenses.Suspicion(1f, 18f, Stance.Standing, BigFootSenses.SightRangeAtNight), "he needs longer at night");
        }

        [Test]
        public void TheLightCoversTheWholeDayInOrder()
        {
            DayMoment[] moments = Look.moments;
            Assert.LessOrEqual(moments[0].hour, DayTime.Start);
            for (int i = 1; i < moments.Length; i++)
            {
                Assert.Greater(moments[i].hour, moments[i - 1].hour);
            }
        }

        [Test]
        public void TheSkyNeverJumps()
        {
            const float step = 0.02f;
            for (float hour = DayTime.Start; hour < DayTime.End; hour += step)
            {
                DayMoment now = Look.At(hour);
                DayMoment next = Look.At(hour + step);
                float change = Mathf.Abs(now.horizon.grayscale - next.horizon.grayscale) + Mathf.Abs(now.lightStrength - next.lightStrength);
                Assert.Less(change, 0.1f, "at " + hour);
                // The shadows may only jump when there are none.
                if (Quaternion.Angle(DayLook.Direction(hour), DayLook.Direction(hour + step)) > 1f)
                {
                    Assert.Less(Mathf.Min(now.lightStrength, next.lightStrength), 0.05f, "a jump of the light at " + hour);
                }
            }
        }

        [Test]
        public void TheSunIsWarmAndTheMoonIsWeak()
        {
            Assert.Greater(Look.At(15f).lightStrength, Look.At(23f).lightStrength * 2f);
            Assert.AreEqual(0f, Look.At(DayLook.SunToMoon).lightStrength, 0.001f);
            Assert.Greater(Look.At(18.5f).light.r, Look.At(18.5f).light.b);
            Assert.Less(Look.At(23f).light.r, Look.At(23f).light.b);
            for (float hour = DayTime.Start; hour <= DayTime.End; hour += 0.25f)
            {
                Assert.Less((DayLook.Direction(hour) * Vector3.forward).y, -0.1f, "light from above at " + hour);
            }
        }

        [TestCase(6f, "6:00 AM")]
        [TestCase(6.17f, "6:10 AM")]
        [TestCase(11.99f, "11:50 AM")]
        [TestCase(12f, "12:00 PM")]
        [TestCase(19.5f, "7:30 PM")]
        [TestCase(24f, "12:00 AM")]
        [TestCase(26.99f, "2:50 AM")]
        [TestCase(27f, "3:00 AM")]
        public void TheClockGoesInStepsOfTenMinutes(float hour, string label)
        {
            Assert.AreEqual(label, DayTime.Label(hour));
        }

        [Test]
        public void TheSceneHasOneDay()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            DayLight[] days = Object.FindObjectsByType<DayLight>(FindObjectsInactive.Include);
            Assert.AreEqual(1, days.Length);
            Assert.AreEqual(RenderSettings.sun, days[0].GetComponent<Light>());
            var meter = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ProofMeter.prefab");
            Assert.IsNotNull(meter.GetComponent<MatchClock>(), "the clock of the match");
            Assert.AreEqual(1, meter.GetComponentsInChildren<ClockPaper>(true).Length, "the clock on the screen");
        }
    }
}
