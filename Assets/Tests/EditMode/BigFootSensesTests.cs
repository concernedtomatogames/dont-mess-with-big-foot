using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public class BigFootSensesTests
    {
        static readonly Vector3 Eyes = new(0f, BigFootSenses.EyeHeight, 0f);
        const float Standing = PhotographerMovement.StandingEyes;
        const float Crouched = PhotographerMovement.CrouchingEyes;

        [SetUp]
        public void OpenEmptyScene() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        static float Sees(Vector3 feet, float height = Standing) => BigFootSenses.ShareSeen(Eyes, Vector3.forward, feet, height);

        static BoxCollider Wall(Vector3 at, Vector3 size, int layer = Layers.World)
        {
            var wall = new GameObject("Wall") { layer = layer }.AddComponent<BoxCollider>();
            wall.transform.position = at;
            wall.size = size;
            wall.isTrigger = layer == Layers.Bush;
            Physics.SyncTransforms();
            return wall;
        }

        [Test]
        public void SeesAheadButNotBehindOrTooFar()
        {
            Assert.AreEqual(1f, Sees(new Vector3(0f, 0f, 20f)));
            Assert.AreEqual(1f, Sees(new Vector3(15f, 0f, 15f)));
            Assert.AreEqual(0f, Sees(new Vector3(20f, 0f, 2f)), "at his side");
            Assert.AreEqual(0f, Sees(new Vector3(0f, 0f, -3f)), "behind his back");
            Assert.AreEqual(0f, Sees(new Vector3(0f, 0f, BigFootSenses.SightRange + 1f)), "too far");
            Assert.AreEqual(1f, Sees(new Vector3(3f, 0f, 0.2f)), "at his side, but very close");
        }

        [Test]
        public void ATreeHidesSomeone()
        {
            Wall(new Vector3(0f, 2f, 10f), new Vector3(1f, 4f, 1f));
            Assert.AreEqual(0f, Sees(new Vector3(0f, 0f, 12f)));
            Assert.AreEqual(1f, Sees(new Vector3(4f, 0f, 12f)), "next to it");
        }

        [Test]
        public void ABushHidesOnlyWhoCrouches()
        {
            Wall(new Vector3(0f, 0.6f, 11f), new Vector3(3f, 1.2f, 1f), Layers.Bush);
            Assert.AreEqual(0f, Sees(new Vector3(0f, 0f, 12f), Crouched));
            Assert.That(Sees(new Vector3(0f, 0f, 12f)), Is.InRange(0.3f, 0.7f), "the head and maybe the chest");
        }

        [Test]
        public void PeopleDontHideEachOther()
        {
            Wall(new Vector3(0f, 1f, 6f), new Vector3(1f, 4f, 1f), Layers.Photographer);
            Assert.AreEqual(1f, Sees(new Vector3(0f, 0f, 12f)));
        }

        [Test]
        public void IsSureSoonerWhenCloseAndLaterWhenTheyCrouch()
        {
            float close = BigFootSenses.Suspicion(1f, 5f, Stance.Standing);
            float middle = BigFootSenses.Suspicion(1f, 18f, Stance.Standing);
            float far = BigFootSenses.Suspicion(1f, 35f, Stance.Standing);
            Assert.Less(1f / close, 0.35f, "seconds at 5 m");
            Assert.That(1f / middle, Is.InRange(0.7f, 2.5f), "seconds at 18 m");
            Assert.That(1f / far, Is.InRange(3f, 8f), "seconds at 35 m");
            Assert.Less(BigFootSenses.Suspicion(1f, 18f, Stance.Crouching), middle * 0.6f);
            Assert.Greater(BigFootSenses.Suspicion(1f, 18f, Stance.Sprinting), middle);
            Assert.AreEqual(0f, BigFootSenses.Suspicion(0f, 5f, Stance.Sprinting), "nobody in sight");
        }

        [Test]
        public void HearsWhoRunsFromFarAndWhoCrouchesOnlyBesideHim()
        {
            float sprint = Noises.OfSteps(Stance.Sprinting, Speeds.PhotographerSprint);
            float walk = Noises.OfSteps(Stance.Standing, Speeds.PhotographerWalk);
            float crouch = Noises.OfSteps(Stance.Crouching, Speeds.PhotographerCrouch);
            var place = new Vector3(0f, 0f, 15f);
            Assert.IsTrue(BigFootSenses.Hears(Vector3.zero, place, sprint));
            Assert.IsFalse(BigFootSenses.Hears(Vector3.zero, place, walk));
            Assert.IsTrue(BigFootSenses.Hears(Vector3.zero, place, Noises.Shutter));
            Assert.IsFalse(BigFootSenses.Hears(Vector3.zero, new Vector3(0f, 0f, 3f), crouch));
            Assert.AreEqual(0f, Noises.OfSteps(Stance.Sprinting, 0.1f), "someone who stands still");
            Assert.AreEqual(0f, Noises.OfSteps(Stance.Airborne, 5f), "someone in the air");
        }

        [Test]
        public void HearsThroughATree()
        {
            Wall(new Vector3(0f, 2f, 5f), new Vector3(8f, 6f, 1f));
            Assert.IsTrue(BigFootSenses.Hears(Vector3.zero, new Vector3(0f, 0f, 12f), Noises.Sprinting));
        }

        [Test]
        public void GuessesFarNoisesWorse()
        {
            var near = new Vector3(0f, 0f, 4f);
            var far = new Vector3(0f, 0f, 18f);
            Assert.Less(Vector3.Distance(near, BigFootSenses.Guess(Vector3.zero, near, Vector2.right)), 1f);
            Assert.That(Vector3.Distance(far, BigFootSenses.Guess(Vector3.zero, far, Vector2.right)), Is.InRange(1.5f, 3.01f));
        }
    }
}
