using NUnit.Framework;

namespace DontMess.Tests
{
    public class SpeedsTests
    {
        [Test]
        public void NobodyOutrunsBigFoot()
        {
            Assert.Greater(Speeds.BigFootRun, Speeds.PhotographerSprint * 1.2f);
        }

        [Test]
        public void EachWayOfMovingIsFasterThanTheQuieterOne()
        {
            Assert.Greater(Speeds.PhotographerSprint, Speeds.PhotographerWalk);
            Assert.Greater(Speeds.PhotographerWalk, Speeds.PhotographerCrouch);
        }
    }
}
