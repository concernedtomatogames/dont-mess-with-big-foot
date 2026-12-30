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
