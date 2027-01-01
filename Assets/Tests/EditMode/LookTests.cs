using System;
using System.Collections.Generic;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class LookTests
    {
        static readonly CharacterKind[] Characters = All<CharacterKind>();

        static GameObject Prefab => AssetDatabase.LoadAssetAtPath<GameObject>(FigurePrefab.Path);

        static T[] All<T>() where T : Enum => (T[])Enum.GetValues(typeof(T));

        static IEnumerable<Unlock> OfKind(UnlockKind kind) => Unlocks.All.Where(one => one.Kind == kind);

        [Test]
        public void EverythingOfALookIsSomethingToUnlock()
        {
            Assert.That(Characters.Select(Looks.ItemOf), Is.EquivalentTo(OfKind(UnlockKind.Character)));
            Assert.That(All<Hat>().Select(Looks.ItemOf), Is.EquivalentTo(OfKind(UnlockKind.Hat)));
            Assert.That(All<Outfit>().Select(Looks.ItemOf), Is.EquivalentTo(OfKind(UnlockKind.Outfit)));
        }

        [Test]
        public void WhoeverHasNotChosenAColorHasTheOneOfTheirPlace()
        {
            var look = new Look { Color = Look.ColorOfPlace };
            Assert.AreEqual(Session.MaxPlayers, Enumerable.Range(0, Session.MaxPlayers).Select(look.ColorFor).Distinct().Count());
            look.Color = 7;
            Assert.AreEqual(7, look.ColorFor(2));
        }

        [Test]
        public void OnlyWhatExistsIsValid()
        {
            Assert.IsTrue(new Look { Color = Look.ColorOfPlace }.IsValid);
            Assert.IsFalse(new Look { Color = (byte)ClothesColor.All.Count }.IsValid);
            Assert.IsFalse(new Look { Character = (CharacterKind)200 }.IsValid);
            Assert.IsFalse(new Look { Hat = (Hat)200 }.IsValid);
            Assert.IsFalse(new Look { Outfit = (Outfit)200 }.IsValid);
        }

        [Test]
        public void ColorsAreFoundByTheirId()
        {
            Assert.AreEqual(ClothesColor.All.Count, ClothesColor.All.Select(one => one.Id).Distinct().Count());
            for (int i = 0; i < ClothesColor.All.Count; i++)
            {
                Assert.AreEqual(i, ClothesColor.PlaceOf(ClothesColor.All[i].Id));
            }

            Assert.AreEqual(Look.ColorOfPlace, ClothesColor.PlaceOf("a color of a newer game"));
        }

        [Test]
        public void TheFigureHasEveryHatAndOutfitForEveryone()
        {
            SerializedProperty wardrobe = new SerializedObject(Prefab.GetComponent<Figure>()).FindProperty("wardrobe");
            var found = new List<(CharacterKind, Hat, Outfit)>();
            for (int i = 0; i < wardrobe.arraySize; i++)
            {
                SerializedProperty one = wardrobe.GetArrayElementAtIndex(i);
                found.Add(((CharacterKind)one.FindPropertyRelative("character").intValue, (Hat)one.FindPropertyRelative("hat").intValue,
                    (Outfit)one.FindPropertyRelative("outfit").intValue));
            }

            IEnumerable<(CharacterKind, Hat, Outfit)> expected = Characters.SelectMany(who =>
                All<Hat>().Skip(1).Select(hat => (who, hat, Outfit.Plain)).Concat(All<Outfit>().Skip(1).Select(outfit => (who, Hat.None, outfit))));
            Assert.That(found, Is.EquivalentTo(expected), "run Tools > Big Foot > Rebuild Photographer");
        }

        [Test]
        public void EverythingFollowsTheBonesOfTheFigure()
        {
            foreach (SkinnedMeshRenderer skin in Prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Assert.IsTrue(skin.bones.All(bone => bone != null && bone.IsChildOf(Prefab.transform)), skin.name + " follows the body");
                Assert.AreEqual(skin.sharedMesh.bindposes.Length, skin.bones.Length, skin.name);
                Assert.IsTrue(skin.sharedMaterials.All(one => one != null), skin.name + " has its materials");
            }
        }

        [Test]
        public void GlovesHideTheHands([ValueSource(nameof(Characters))] CharacterKind who)
        {
            GameObject instance = UnityEngine.Object.Instantiate(Prefab);
            try
            {
                var figure = instance.GetComponent<Figure>();
                foreach (Outfit outfit in new[] { Outfit.Gardener, Outfit.Plain, Outfit.Gardener, Outfit.Scarf })
                {
                    figure.Wear(new Look { Character = who, Outfit = outfit }, 0);
                    SkinnedMeshRenderer[] levels = instance.GetComponentsInChildren<SkinnedMeshRenderer>().Where(one => one.name.StartsWith(who.ToString())).ToArray();
                    Assert.AreEqual(4, levels.Length);
                    Assert.IsTrue(levels.All(one => one.sharedMesh.subMeshCount == 2), "the hands are the second part");
                    Assert.IsTrue(levels.All(one => one.sharedMaterials.Length == (outfit == Outfit.Gardener ? 1 : 2)), outfit.ToString());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TheWheelchairIsThereForWhoeverUsesIt()
        {
            GameObject instance = UnityEngine.Object.Instantiate(Prefab);
            try
            {
                var figure = instance.GetComponent<Figure>();
                figure.Wear(new Look { InWheelchair = true }, 0);
                Assert.IsTrue(figure.Chair.gameObject.activeSelf);
                figure.Wear(new Look(), 0);
                Assert.IsNull(figure.Chair);
                Assert.IsEmpty(instance.GetComponentsInChildren<Wheelchair>());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void TheFigureShowsOnlyWhatItWears([ValueSource(nameof(Characters))] CharacterKind who)
        {
            GameObject instance = UnityEngine.Object.Instantiate(Prefab);
            try
            {
                instance.GetComponent<Figure>().Wear(new Look { Character = who, Hat = Hat.Beanie, Outfit = Outfit.Scarf }, 0);
                string[] visible = instance.GetComponentsInChildren<SkinnedMeshRenderer>().Select(one => one.name).ToArray();
                // Four levels of detail and the two things.
                Assert.AreEqual(6, visible.Length, string.Join(", ", visible));
                CollectionAssert.IsSubsetOf(new[] { "Beanie_" + who, "Scarf_" + who }, visible);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }
    }
}
