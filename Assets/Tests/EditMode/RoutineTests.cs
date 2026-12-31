using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess.Tests
{
    public class RoutineTests
    {
        const int Rolls = 400;

        Routine routine;

        [SetUp]
        public void WakeUp() => routine = new Routine();

        static float Near(BigFootState what) => 20f;

        Dictionary<BigFootState, float> Shares(float hour, Func<BigFootState, float> distance = null) =>
            Enumerable.Range(0, Rolls).Select(i => routine.Next(hour, distance ?? Near, (i + 0.5f) / Rolls))
                .GroupBy(one => one).ToDictionary(group => group.Key, group => (float)group.Count() / Rolls);

        [TestCase(7f, new[] { BigFootState.Wander, BigFootState.Watering, BigFootState.Sleeping, BigFootState.Gathering })]
        [TestCase(14f, new[] { BigFootState.Wander, BigFootState.WatchingTv, BigFootState.Sleeping, BigFootState.Gathering })]
        [TestCase(18f, new[] { BigFootState.Wander, BigFootState.WatchingTv, BigFootState.Dancing, BigFootState.Sleeping, BigFootState.Gathering })]
        [TestCase(23f, new[] { BigFootState.Wander, BigFootState.WatchingTv, BigFootState.Sleeping, BigFootState.Gathering })]
        public void EachThingHasItsHour(float hour, BigFootState[] expected) => CollectionAssert.AreEquivalent(expected, Shares(hour).Keys);

        [Test]
        public void MakesYogurtWithOneOfEachIngredient()
        {
            foreach (Ingredient what in Routine.Recipe)
            {
                Assert.IsFalse(routine.Has(what));
                CollectionAssert.DoesNotContain(Shares(10f).Keys, BigFootState.MakingYogurt);
                CollectionAssert.Contains(Shares(10f).Keys, BigFootState.Gathering);
                routine.Gathered(what);
                routine.Gathered(what);
            }

            CollectionAssert.Contains(Shares(10f).Keys, BigFootState.MakingYogurt);
            CollectionAssert.DoesNotContain(Shares(10f).Keys, BigFootState.Gathering, "he has everything");
            routine.Did(BigFootState.MakingYogurt);
            routine.Did(BigFootState.Watering);
            CollectionAssert.Contains(Shares(10f).Keys, BigFootState.MakingYogurt, "someone interrupted him, so he still has everything");
            routine.UsedEverything();
            CollectionAssert.DoesNotContain(Shares(10f).Keys, BigFootState.MakingYogurt);
            CollectionAssert.Contains(Shares(10f).Keys, BigFootState.Gathering);
        }

        [Test]
        public void NeverDoesTheSameTwiceInARow()
        {
            routine.Did(BigFootState.WatchingTv);
            CollectionAssert.DoesNotContain(Shares(22f).Keys, BigFootState.WatchingTv);
            routine.Did(BigFootState.Wander);
            CollectionAssert.Contains(Shares(22f).Keys, BigFootState.WatchingTv);
        }

        [Test]
        public void DancesAndSleepsAtMostOnceADay()
        {
            Dictionary<BigFootState, float> sunset = Shares(18f);
            Assert.That(sunset[BigFootState.Sleeping], Is.InRange(0.005f, 0.1f), "rare");
            Assert.That(sunset[BigFootState.Dancing], Is.InRange(0.05f, 0.3f));
            foreach (BigFootState rare in new[] { BigFootState.Dancing, BigFootState.Sleeping })
            {
                routine.Did(rare);
                routine.Did(BigFootState.Wander);
                CollectionAssert.DoesNotContain(Shares(18f).Keys, rare);
            }
        }

        [Test]
        public void PrefersWhatIsClose()
        {
            float close = Shares(8f)[BigFootState.Watering];
            float far = Shares(8f, _ => 140f)[BigFootState.Watering];
            Assert.Less(far, close * 0.8f);
            CollectionAssert.AreEquivalent(new[] { BigFootState.Wander }, Shares(8f, _ => float.PositiveInfinity).Keys, "no places in the scene");
        }

        [Test]
        public void AWholeDayHasALittleOfEverything()
        {
            var random = new System.Random(1974);
            var seen = new Dictionary<BigFootState, int>();
            const int days = 200;
            for (int day = 0; day < days; day++)
            {
                routine = new Routine();
                for (float hour = DayTime.Start; hour < DayTime.End;)
                {
                    BigFootState what = routine.Next(hour, _ => 40f, (float)random.NextDouble());
                    routine.Did(what);
                    seen[what] = seen.GetValueOrDefault(what) + 1;
                    if (what == BigFootState.Gathering)
                    {
                        routine.Gathered(Routine.Recipe.First(one => !routine.Has(one)));
                    }
                    else if (what == BigFootState.MakingYogurt)
                    {
                        routine.UsedEverything();
                    }

                    // With the walk there.
                    hour += (Routine.Seconds(what, (float)random.NextDouble()) + 25f) * DayTime.HoursPerSecond;
                }
            }

            foreach (BigFootState what in Routine.Everything)
            {
                Assert.Greater(seen.GetValueOrDefault(what), days / 20, what + " in " + days + " days");
            }

            Assert.That((float)seen[BigFootState.MakingYogurt] / days, Is.InRange(1f, 4f), "batches in a day without people");
            Assert.Less(seen[BigFootState.Dancing], days, "still rare");
            Assert.Less(seen[BigFootState.Sleeping], days, "still rare");
            Assert.Greater(seen[BigFootState.WatchingTv], days);
        }

        [Test]
        public void EachThingLastsLongEnoughForAPhoto()
        {
            foreach (BigFootState what in Routine.Everything.Where(one => one != BigFootState.Wander))
            {
                Assert.That(Routine.Seconds(what, 0f), Is.InRange(15f, 60f), what.ToString());
                Assert.That(Routine.Seconds(what, 1f), Is.InRange(15f, 60f), what.ToString());
                Assert.IsTrue(what.IsRoutine());
                Assert.IsNotNull(BigFootStates.ActivityOf(what), "what a photo of it counts as");
            }

            Assert.IsFalse(BigFootState.Wander.IsRoutine());
            Assert.IsFalse(BigFootState.Chase.IsRoutine());
            Assert.IsFalse(BigFootState.PetDog.IsRoutine(), "it has no place of its own");
        }

        [Test]
        public void TheCupIsInHisHandWhileHeFillsAndTastesIt()
        {
            Assert.IsFalse(BigFootMoves.HasCup(1f), "he stirs with that hand");
            Assert.IsTrue(BigFootMoves.HasCup(BigFootMoves.YogurtFull));
            Assert.IsFalse(BigFootMoves.HasCup(BigFootMoves.Yogurt - 0.2f));
            Assert.IsTrue(BigFootMoves.HasCup(2f * BigFootMoves.Yogurt + BigFootMoves.YogurtFull), "also the third one");
        }

        [Test]
        public void HeSeesAndHearsLessWhenHeIsBusy()
        {
            Assert.AreEqual(0f, BigFootLife.EyesWhile(BigFootState.Sleeping));
            Assert.Greater(Noises.Shutter * BigFootLife.EarsWhile(BigFootState.Sleeping), 6f, "a photo from close by wakes him up");
            Assert.Less(Noises.Crouching * BigFootLife.EarsWhile(BigFootState.Sleeping), 1f);
            Assert.AreEqual(1f, BigFootLife.EyesWhile(BigFootState.Wander));
            Assert.AreEqual(1f, BigFootLife.EarsWhile(BigFootState.Watering));
        }

        [Test]
        public void ChangesHisPlansOnlyWhenHeIsCalm()
        {
            Vector3 place = Vector3.forward * 30f;
            var mind = new BigFootMind(() => place, () => 5f);
            place = Vector3.right * 30f;
            Assert.IsTrue(mind.ChangePlans(false));
            Assert.AreEqual(place, mind.Goal);

            mind.Hear(Vector3.back);
            Assert.AreEqual(BigFootState.Suspicious, mind.State);
            Assert.IsTrue(mind.ChangePlans(false), "it is better than a noise");
            Assert.AreEqual(BigFootState.Wander, mind.State);

            var someone = new List<Sighting> { new() { Id = 1, Position = Vector3.forward * 10f, ShareSeen = 1f, Suspicion = 5f } };
            for (int i = 0; i < 90 && mind.State != BigFootState.Chase; i++)
            {
                mind.Think(1f / 30f, Vector3.zero, false, someone);
            }

            Assert.AreEqual(BigFootState.Chase, mind.State);
            Assert.IsFalse(mind.ChangePlans(false));
            Assert.AreEqual(BigFootState.Chase, mind.State);
            Assert.IsTrue(mind.ChangePlans(true));
            Assert.AreEqual(BigFootState.Wander, mind.State);
            Assert.AreEqual(place, mind.Goal);
        }

        [Test]
        public void HeCanGetToEveryPlaceOfHisRoutine()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            var spots = UnityEngine.Object.FindObjectsByType<RoutineSpot>();
            foreach (BigFootState what in Routine.Everything.Where(one => one != BigFootState.Wander))
            {
                Assert.IsTrue(spots.Any(one => one.Activity == what), "a place for " + what);
            }

            Vector3 home = GameObject.Find("/World/BigFootHome").transform.position;
            Assert.IsTrue(NavMesh.SamplePosition(home, out NavMeshHit start, 2f, NavMesh.AllAreas));
            foreach (RoutineSpot spot in spots)
            {
                Vector3 at = spot.transform.position;
                Assert.IsTrue(NavMesh.SamplePosition(at, out NavMeshHit end, 1f, NavMesh.AllAreas), spot.Activity + " at " + at);
                Vector3 off = end.position - at;
                off.y = 0f;
                Assert.Less(off.magnitude, 0.35f, "from " + spot.Activity + " to where he can stand");
                var path = new NavMeshPath();
                NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
                Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, "way to " + spot.Activity + " at " + at);
                if (spot.Seat != null)
                {
                    Assert.That(Vector3.Distance(spot.Seat.position, at), Is.InRange(0.8f, 2.2f), "a step back to the seat");
                    Assert.Greater(Vector3.Dot(spot.Seat.forward, at - spot.Seat.position), 0f, "he sits down backwards");
                }
            }
        }

        [Test]
        public void TheIngredientsAreAllOverTheForest()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            RoutineSpot[] spots = UnityEngine.Object.FindObjectsByType<RoutineSpot>().Where(one => one.Activity == BigFootState.Gathering).ToArray();
            Transform[] things = GameObject.Find("/World/Ingredients").transform.Cast<Transform>().ToArray();
            Vector3 cabin = GameObject.Find("/World/Cabin").transform.position;
            Assert.AreEqual(things.Length, spots.Length);
            foreach (Ingredient what in Routine.Recipe)
            {
                Vector3[] places = spots.Where(one => one.Ingredient == what).Select(one => one.transform.position).ToArray();
                Assert.GreaterOrEqual(places.Length, 4, what.ToString());
                Assert.Greater(places.Min(one => Vector3.Distance(one, cabin)), 20f, what + " outside his garden");
                Assert.Less(places.Min(one => Vector3.Distance(one, cabin)), 75f, what + " not too far");
                Assert.IsTrue(places.Any(one => one.x < cabin.x) && places.Any(one => one.x > cabin.x), what + " on both sides of the forest");
            }

            foreach (RoutineSpot spot in spots)
            {
                Transform thing = things.OrderBy(one => Vector3.Distance(one.position, spot.transform.position)).First();
                Vector3 way = spot.transform.InverseTransformPoint(thing.position);
                Assert.That(way.z, Is.InRange(1.1f, 1.9f), spot.Ingredient + " in reach of his hands");
                Assert.Less(Mathf.Abs(way.x), 0.1f, spot.Ingredient + " in front of him");
                Assert.Less(Mathf.Abs(way.y), 0.4f, spot.Ingredient + " at his height");
                Assert.IsTrue(thing.name.StartsWith(spot.Ingredient switch { Ingredient.Berries => "BerryBush", Ingredient.Honey => "Beehive", _ => "Mushrooms" }), thing.name);
                // Everyone finds out in this way what he takes.
                Assert.IsTrue(spots.All(one => one == spot || Vector3.Distance(one.transform.position, spot.transform.position) > 6f), "far from the others");
            }
        }

        [Test]
        public void HisTvCanBeTurnedOn()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            var tv = GameObject.Find("/World/Cabin/TV").GetComponent<TvSet>();
            Assert.IsNotNull(tv);
            var glow = tv.GetComponentInChildren<Light>(true);
            Assert.AreEqual(LightShadows.None, glow.shadows);
            Vector3 couch = GameObject.Find("/World/Cabin/Couch").transform.position;
            Assert.Less(Vector3.Angle(glow.transform.forward, couch - glow.transform.position), 30f, "the screen looks at the couch");
        }
    }
}
