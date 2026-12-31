using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class CameraSkinTests
    {
        static readonly CameraSkin[] All = (CameraSkin[])Enum.GetValues(typeof(CameraSkin));

        [Test]
        public void EverySkinIsSomethingToUnlock()
        {
            Assert.That(All.Select(CameraSkins.ItemOf), Is.EquivalentTo(Unlocks.All.Where(one => one.Kind == UnlockKind.CameraSkin)));
        }

        [Test]
        public void GoldKeepsLightAndDarkApart()
        {
            Color light = CameraSkins.Gild(Color.white);
            Color dark = CameraSkins.Gild(Color.black);
            Assert.That(light.grayscale, Is.GreaterThan(dark.grayscale + 0.3f));
            foreach (Color one in new[] { light, dark })
            {
                Assert.That(one.r > one.g && one.g > one.b, "gold is never gray: " + one);
            }
        }
    }
}
