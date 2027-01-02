using NUnit.Framework;

namespace DontMess.Tests
{
    public class CameraCareTests
    {
        // Of the standard camera.
        const float Range = 11f;

        [TestCase(0, 1, 1)]
        [TestCase(1, 1, 2)]
        [TestCase(0, 2, 2)]
        [TestCase(3, 1, 3)]
        public void EachHitIsACrackUntilItBreaks(int cracks, int hits, int expected) =>
            Assert.AreEqual(expected, CameraDamage.After(cracks, hits, 3));

        [TestCase(1, 4)]
        [TestCase(2, 4)]
        [TestCase(3, 3)]
        [TestCase(6, 3)]
        public void ACameraLastsLongerInASmallGroup(int people, int limit)
        {
            Assert.AreEqual(limit, CameraDamage.LimitFor(people));
            Assert.LessOrEqual(limit, CameraDamage.Most, "there is a picture for each crack");
        }

        [TestCase(9f, false, 40f, false, TestName = "By day nothing is too dark")]
        [TestCase(18.5f, false, 40f, false, TestName = "At sunset there is still light")]
        [TestCase(23f, false, 3f, true, TestName = "At night it needs the flash")]
        [TestCase(23f, true, 3f, false, TestName = "The flash is enough from close")]
        [TestCase(23f, true, Range + 0.1f, true, TestName = "The flash doesn't get that far")]
        [TestCase(27f, false, 3f, true, TestName = "Until the end of the night")]
        public void TooDark(float hour, bool flash, float distance, bool expected) =>
            Assert.AreEqual(expected, PhotoLight.IsTooDark(hour, flash, distance, Range));

        [Test]
        public void TheFlashCallsHimFromFurtherThanTheShutter() => Assert.Greater(Noises.FlashAtNight, Noises.Shutter);
    }
}
