using NUnit.Framework;
using UnityEngine;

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

        [Test]
        public void ACollisionOnlySlowsDown()
        {
            var running = new Vector3(3f, -3f, 4f);

            // Nothing in the way, and a rock in the way.
            Assert.AreEqual(running, PhotographerMovement.SlowedDown(running, running));
            Assert.AreEqual(new Vector3(0f, -3f, 1f), PhotographerMovement.SlowedDown(running, new Vector3(0f, 0f, 1f)));
        }

        // The physics moves whoever is inside his body about a meter in one frame.
        [Test]
        public void BigFootDoesntSendAnyoneFlyingByWalkingIntoThem()
        {
            Vector3 after = PhotographerMovement.SlowedDown(new Vector3(0f, -3f, 3f), new Vector3(27f, 0f, 36f));

            Assert.AreEqual(3f, new Vector2(after.x, after.z).magnitude, 0.001f);
            Assert.AreEqual(Vector3.down * 3f, PhotographerMovement.SlowedDown(Vector3.down * 3f, new Vector3(27f, 0f, 36f)));
        }
    }
}
