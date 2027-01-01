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
            Assert.That(All<Glasses>().Select(Looks.ItemOf), Is.EquivalentTo(OfKind(UnlockKind.Glasses)));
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
            Assert.IsFalse(new Look { Glasses = (Glasses)200 }.IsValid);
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
        public void TheFigureHasEverythingForEveryone()
        {
            SerializedProperty wardrobe = new SerializedObject(Prefab.GetComponent<Figure>()).FindProperty("wardrobe");
            var found = new List<(CharacterKind, Hat, Glasses, Outfit)>();
            for (int i = 0; i < wardrobe.arraySize; i++)
            {
                SerializedProperty one = wardrobe.GetArrayElementAtIndex(i);
                found.Add(((CharacterKind)one.FindPropertyRelative("character").intValue, (Hat)one.FindPropertyRelative("hat").intValue,
                    (Glasses)one.FindPropertyRelative("glasses").intValue, (Outfit)one.FindPropertyRelative("outfit").intValue));
            }

            IEnumerable<(CharacterKind, Hat, Glasses, Outfit)> expected = Characters.SelectMany(who =>
                All<Hat>().Skip(1).Select(hat => (who, hat, Glasses.None, Outfit.Plain))
                    .Concat(All<Glasses>().Skip(1).Select(glasses => (who, Hat.None, glasses, Outfit.Plain)))
                    .Concat(All<Outfit>().Skip(1).Select(outfit => (who, Hat.None, Glasses.None, outfit))));
            Assert.That(found, Is.EquivalentTo(expected), "run Tools > Big Foot > Rebuild Photographer");
        }

        [Test]
        public void OnlyTheBirdwatcherCameWithGlasses()
        {
            foreach (CharacterKind who in Characters)
            {
                Assert.AreEqual(who == CharacterKind.Birdwatcher ? Glasses.Round : Glasses.None, Looks.OwnGlasses(who), who.ToString());
            }
        }

        [Test]
        public void GlassesStayInFrontOfTheEyes([ValueSource(nameof(Characters))] CharacterKind who)
        {
            GameObject instance = UnityEngine.Object.Instantiate(Prefab);
            try
            {
                var figure = instance.GetComponent<Figure>();
                Transform[] eyes = { Bone(instance, HumanBodyBones.LeftEye), Bone(instance, HumanBodyBones.RightEye) };
                foreach (Glasses glasses in All<Glasses>().Skip(1))
                {
                    figure.Wear(new Look { Character = who, Hat = Hat.Felt, Glasses = glasses }, 0);
                    SkinnedMeshRenderer worn = instance.GetComponentsInChildren<SkinnedMeshRenderer>().Single(one => IsPair(one.name));
                    Assert.Less(worn.sharedMesh.triangles.Length / 3, 1200, worn.name);
                    Assert.IsTrue(worn.sharedMesh.boneWeights.All(one => worn.bones[one.boneIndex0].name == "Head" && one.weight0 > 0.99f), worn.name + " follows the head");
                    var baked = new Mesh();
                    worn.BakeMesh(baked, true);
                    Vector3[] points = Array.ConvertAll(baked.vertices, worn.transform.TransformPoint);
                    UnityEngine.Object.DestroyImmediate(baked);
                    foreach (Transform eye in eyes)
                    {
                        // Around it on all sides, and nearer to whoever looks at them.
                        Vector3[] near = points.Where(one => Mathf.Abs(one.x - eye.position.x) < 0.09f && one.z > eye.position.z + 0.02f).ToArray();
                        Assert.Greater(near.Max(one => one.y), eye.position.y + 0.03f, worn.name);
                        Assert.Less(near.Min(one => one.y), eye.position.y - 0.03f, worn.name);
                        Assert.Greater(near.Max(one => one.x), eye.position.x + 0.045f, worn.name);
                        Assert.Less(near.Min(one => one.x), eye.position.x - 0.045f, worn.name);
                    }
                }

                figure.Wear(new Look { Character = who, Hat = Hat.Felt }, 0);
                Assert.IsFalse(instance.GetComponentsInChildren<SkinnedMeshRenderer>().Any(one => IsPair(one.name)), "they can be taken off");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        static bool IsPair(string name) => name.Contains("Glasses_") || name.StartsWith("Aviators_");

        static Transform Bone(GameObject person, HumanBodyBones bone) => person.GetComponent<Animator>().GetBoneTransform(bone);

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
        public void APompadourGetsFlatUnderAHatAndComesBack()
        {
            GameObject made = UnityEngine.Object.Instantiate(Prefab);
            try
            {
                var figure = made.GetComponent<Figure>();
                foreach (Hat hat in new[] { Hat.None, Hat.Beanie, Hat.Felt, Hat.None })
                {
                    figure.Wear(new Look { Character = CharacterKind.Rocker, Hat = hat }, 0);
                    SkinnedMeshRenderer[] hair = made.GetComponentsInChildren<SkinnedMeshRenderer>()
                        .Where(one => one.sharedMesh.GetBlendShapeIndex(FigureFace.UnderHatName) >= 0).ToArray();
                    Assert.AreEqual(4, hair.Length, "levels of detail");
                    foreach (SkinnedMeshRenderer one in hair)
                    {
                        Assert.AreEqual(hat == Hat.None ? 0f : 100f, one.GetBlendShapeWeight(one.sharedMesh.GetBlendShapeIndex(FigureFace.UnderHatName)), hat + ", " + one.name);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(made);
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
                instance.GetComponent<Figure>().Wear(new Look { Character = who, Hat = Hat.Beanie, Glasses = Glasses.Aviators, Outfit = Outfit.Scarf }, 0);
                string[] visible = instance.GetComponentsInChildren<SkinnedMeshRenderer>().Select(one => one.name).ToArray();
                // Four levels of detail and the three things.
                Assert.AreEqual(7, visible.Length, string.Join(", ", visible));
                CollectionAssert.IsSubsetOf(new[] { "Beanie_" + who, "Aviators_" + who, "Scarf_" + who }, visible);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }
    }
}
