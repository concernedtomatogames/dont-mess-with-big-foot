using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public class YogurtTests
    {
        static readonly Vector3 Hand = new(0.5f, 2.6f, 0.6f);

        [TestCase(4f)]
        [TestCase(9f)]
        [TestCase(BigFootMind.ThrowRange)]
        public void FliesThroughItsTarget(float distance)
        {
            var target = new Vector3(1f, 0.95f, distance);
            Vector3 velocity = YogurtFlight.Velocity(Hand, target);
            float time = YogurtFlight.Duration(Hand, target);
            Assert.Less(Vector3.Distance(target, YogurtFlight.At(Hand, velocity, time)), 0.01f);
            Assert.Less(time, 1.2f, "slow enough to see, fast enough to fear");
        }

        [Test]
        public void PlainYogurtIsFasterFromFarAway()
        {
            Assert.AreEqual(15f, SpeedAt(4f, YogurtKind.Plain), 0.1f);
            Assert.AreEqual(15f, SpeedAt(6f, YogurtKind.Plain), 0.1f);
            Assert.AreEqual(18.5f, SpeedAt(10f, YogurtKind.Plain), 0.1f);
            Assert.AreEqual(22f, SpeedAt(BigFootMind.ThrowRange, YogurtKind.Plain), 0.1f);
            Assert.AreEqual(15f, SpeedAt(BigFootMind.ThrowRange, YogurtKind.Giant), 0.1f, "a whole area needs no help");

            static float SpeedAt(float distance, YogurtKind kind) => distance / YogurtFlight.Duration(Vector3.up, new Vector3(0f, 1f, distance), kind);
        }

        [Test]
        public void ARockStopsItAndABushDoesnt()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var target = new Vector3(0f, 0.95f, 10f);
            var thing = new GameObject("Thing") { layer = Layers.Bush }.AddComponent<BoxCollider>();
            thing.transform.position = new Vector3(0f, 1.5f, 6f);
            thing.size = new Vector3(3f, 3f, 1f);
            thing.isTrigger = true;
            Physics.SyncTransforms();
            Assert.IsTrue(YogurtFlight.IsClear(Hand, target));
            thing.gameObject.layer = Layers.World;
            thing.isTrigger = false;
            Physics.SyncTransforms();
            Assert.IsFalse(YogurtFlight.IsClear(Hand, target));
        }

        [Test]
        public void NeverFliesThroughAVanThatShakes()
        {
            var van = new GameObject("Roof") { layer = Layers.World };
            try
            {
                van.transform.position = new Vector3(0f, 500f, 0f);
                van.AddComponent<BoxCollider>().size = new Vector3(40f, 2f, 40f);
                int through = 0;
                for (int i = 0; i < 2000; i++)
                {
                    // Flatter than he ever throws, in the steps of a slow and of a fast computer.
                    Vector3 step = new Vector3(0f, -0.2f - 0.0001f * i, 1f).normalized * (0.15f + 0.0003f * i);
                    Vector3 before = new(0f, 501.5f + 0.00013f * i, -15f);
                    bool hits = false;
                    for (int n = 0; n < 200 && !hits && before.y > 500.5f; n++)
                    {
                        van.transform.position = new Vector3(0f, 500f + (n % 2 == 0 ? -0.022f : 0.022f), 0f);
                        Physics.SyncTransforms();
                        hits = YogurtFlight.Hits(before, before + step, out _);
                        before += step;
                    }

                    through += hits ? 0 : 1;
                }

                Assert.AreEqual(0, through);
            }
            finally
            {
                Object.DestroyImmediate(van);
            }
        }

        [Test]
        public void HeLetsGoOfItInFrontOfHim()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath);
            Vector3 point = prefab.GetComponent<BigFootAnimation>().ReleasePoint;
            Assert.That(point.y, Is.InRange(1.8f, 3.4f));
            Assert.That(point.z, Is.InRange(0.2f, 1.6f));
        }

        [Test]
        public void EveryoneKnowsTheNetworkPrefabs()
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            string[] names = list.PrefabList.Select(one => one.Prefab.name).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "BigFoot", "Yogurt", "Photographer" }, names);
        }

        [Test]
        public void ItIsPinkLikeThePaletteSays()
        {
            var cup = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Meshes/Interactables/YogurtCup.blend");
            Material yogurt = cup.GetComponentInChildren<Renderer>().sharedMaterials.First(one => one.name == "Yogurt");
            Color wanted = ForestPalette.Parse(ForestPalette.Load().yogurt);
            Color color = yogurt.GetColor("_BaseColor");
            Assert.AreEqual(wanted.r, color.r, 0.02f);
            Assert.AreEqual(wanted.g, color.g, 0.02f);
            Assert.AreEqual(wanted.b, color.b, 0.02f);
        }
    }
}
