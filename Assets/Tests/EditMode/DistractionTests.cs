using System;
using System.Collections.Generic;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public class DistractionTests
    {
        static readonly DistractionKind[] Kinds =
            Enum.GetValues(typeof(DistractionKind)).Cast<DistractionKind>().Where(one => one != DistractionKind.None).ToArray();

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, "No " + path + ". Run Tools > Big Foot > Rebuild Distractions");
            return asset;
        }

        static IEnumerable<DistractionKind> KindsOf(DistractionSet set) => Enumerable.Range(0, DistractionSet.Slots).Select(slot => set[slot]);

        [Test]
        public void EveryoneStartsWithThreeDifferentThings([ValueSource(nameof(Kinds))] DistractionKind missing)
        {
            Assert.That(KindsOf(DistractionSet.Without(missing)), Is.EquivalentTo(Kinds.Where(one => one != missing)));
        }

        [Test]
        public void TwoPlayersHaveEverythingBetweenThem([ValueSource(nameof(Kinds))] DistractionKind missing)
        {
            DistractionKind next = DistractionSet.After(missing);
            Assert.That(Kinds, Has.Member(next));
            Assert.That(KindsOf(DistractionSet.Without(missing)).Union(KindsOf(DistractionSet.Without(next))), Is.EquivalentTo(Kinds));
        }

        [Test]
        public void FourPlayersGoWithoutFourDifferentThings()
        {
            var missing = new List<DistractionKind> { DistractionKind.Cutout };
            for (int i = 1; i < 4; i++)
            {
                missing.Add(DistractionSet.After(missing[^1]));
            }

            Assert.That(missing, Is.EquivalentTo(Kinds));
        }

        [Test]
        public void WhoeverHasNeverPackedGetsABagThatHelpsTheGroup()
        {
            DistractionSet[] bags = Enumerable.Range(0, Session.MaxPlayers).Select(DistractionSet.ForPlace).ToArray();
            Assert.That(bags.Select(one => one.IsFull), Is.All.True);
            for (int i = 1; i < bags.Length; i++)
            {
                Assert.That(KindsOf(bags[i - 1]).Union(KindsOf(bags[i])), Is.EquivalentTo(Kinds), "players " + (i - 1) + " and " + i);
            }
        }

        [Test]
        public void ABagCanHaveTheSameThingMoreThanOnceButNoHoles()
        {
            var bag = new DistractionSet { First = DistractionKind.Banana, Second = DistractionKind.Banana };
            Assert.IsFalse(bag.IsFull, "a hole");
            bag.Third = DistractionKind.Toy;
            Assert.IsTrue(bag.IsFull);
            Assert.AreEqual(2, bag.CountOf(DistractionKind.Banana));
            Assert.AreEqual(0, bag.CountOf(DistractionKind.Treat));
            bag.Third = DistractionKind.Treat + 1;
            Assert.IsFalse(bag.IsFull, "something that doesn't exist");
        }

        [Test]
        public void GoesFromOneToTheNextAndThroughTheEmptyHand()
        {
            DistractionSet set = DistractionSet.Without(DistractionKind.Treat);
            Assert.That(Walk(set, 1), Is.EqualTo(new[] { 0, 1, 2, -1, 0 }));
            Assert.That(Walk(set, -1), Is.EqualTo(new[] { 2, 1, 0, -1, 2 }));
            set[1] = DistractionKind.None;
            Assert.That(Walk(set, 1), Is.EqualTo(new[] { 0, 2, -1, 0, 2 }));
            Assert.That(Walk(new DistractionSet(), 1), Is.EqualTo(new[] { -1, -1, -1, -1, -1 }));
            Assert.AreEqual(DistractionKind.None, set[-1], "the empty hand");
        }

        static int[] Walk(DistractionSet set, int step)
        {
            int chosen = -1;
            return Enumerable.Range(0, 5).Select(_ => chosen = set.Next(chosen, step)).ToArray();
        }

        [Test]
        public void FliesInAnArcAndNotTooFar([ValueSource(nameof(Kinds))] DistractionKind kind)
        {
            Vector3 velocity = Distraction.VelocityOf(kind, Vector3.forward);
            var hand = new Vector3(0f, 1.6f, 0f);
            float highest = 0f;
            float far = 0f;
            for (float time = 0f; time < 3f; time += 0.02f)
            {
                Vector3 place = YogurtFlight.At(hand, velocity, time);
                highest = Mathf.Max(highest, place.y);
                if (place.y < 0f)
                {
                    break;
                }

                far = place.z;
            }

            Assert.Greater(highest, 1.8f);
            Assert.That(far, Is.InRange(4f, 12f));
        }

        [Test]
        public void TheDogNoticesWhoeverSneaksLast()
        {
            Assert.Less(Dog.ReachFor(Stance.Crouching), Dog.ReachFor(Stance.Standing));
            Assert.Less(Dog.ReachFor(Stance.Standing), Dog.ReachFor(Stance.Sprinting));
        }

        [Test]
        public void EveryDistractionHasALookAndTheSoundsExist()
        {
            var art = Load<DistractionArt>(DistractionAssets.ArtPath);
            foreach (DistractionKind kind in Kinds)
            {
                DistractionArt.Look look = art.Of(kind);
                Assert.IsNotNull(look.model, kind.ToString());
                Assert.That(look.inHand, Is.InRange(0.01f, 1f), kind.ToString());
                Assert.IsNotNull(look.picture, kind + " needs a photo for the page where they pack");
                Assert.IsNotEmpty(look.model.GetComponentsInChildren<Renderer>(), kind.ToString());
                Assert.IsEmpty(look.model.GetComponentsInChildren<Collider>(), kind + " stops nobody");
            }

            foreach (AudioClip clip in new[] { art.squeak, art.slip, art.bark, art.munch, art.land, art.toss })
            {
                Assert.IsNotNull(clip);
            }
        }

        [Test]
        public void EveryoneKnowsTheirPrefabs()
        {
            Assert.IsNotNull(Load<GameObject>(DistractionAssets.PrefabPath).GetComponent<Distraction>());
            Assert.IsNotNull(Load<GameObject>(DistractionAssets.DogPath).GetComponent<Dog>());
            var list = Load<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            CollectionAssert.IsSubsetOf(new[] { "Dog", "Distraction" }, list.PrefabList.Select(one => one.Prefab.name).ToArray());
        }

        [Test]
        public void ThePhotographerAndBigFootHaveTheirParts()
        {
            var photographer = Load<GameObject>(PhotographerPrefab.Path);
            Assert.IsNotNull(photographer.GetComponent<DistractionHand>(), "run Tools > Big Foot > Rebuild Photographer");
            Assert.IsNotNull(photographer.GetComponent<HeldDistraction>(), "run Tools > Big Foot > Rebuild Photographer");
            Assert.IsNotNull(Load<GameObject>(BigFootCharacter.PrefabPath).GetComponent<BigFootTricks>());
        }
    }
}
