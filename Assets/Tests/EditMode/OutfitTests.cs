using System;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class OutfitTests
    {
        static readonly Outfit[] All = (Outfit[])Enum.GetValues(typeof(Outfit));

        [Test]
        public void EveryOutfitIsSomethingToUnlock()
        {
            Assert.That(All.Select(Outfits.ItemOf), Is.EquivalentTo(Unlocks.All.Where(one => one.Kind == UnlockKind.Outfit)));
        }

        [Test]
        public void ThePhotographerHasThemInTheWardrobe()
        {
            var photographer = AssetDatabase.LoadAssetAtPath<GameObject>(PhotographerPrefab.Path);
            SerializedProperty wardrobe = new SerializedObject(photographer.GetComponent<PhotographerLook>()).FindProperty("wardrobe");
            Assert.AreEqual(All.Length - 1, wardrobe.arraySize, "run Tools > Big Foot > Rebuild Photographer");
            for (int i = 0; i < wardrobe.arraySize; i++)
            {
                SerializedProperty one = wardrobe.GetArrayElementAtIndex(i);
                var skin = ((GameObject)one.FindPropertyRelative("model").objectReferenceValue).GetComponent<SkinnedMeshRenderer>();
                Assert.IsTrue(skin.bones.All(bone => bone != null && bone.IsChildOf(photographer.transform)), skin.name + " follows the body");
                Assert.AreEqual(skin.sharedMesh.bindposes.Length, skin.bones.Length, skin.name);
            }
        }
    }
}
