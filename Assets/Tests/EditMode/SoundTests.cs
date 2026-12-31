using System.IO;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class SoundTests
    {
        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(SoundAssets.Folder + name + ".wav");

        [TestCase(BigFootState.Wander, false)]
        [TestCase(BigFootState.Suspicious, false)]
        [TestCase(BigFootState.Notice, true)]
        [TestCase(BigFootState.Chase, true)]
        [TestCase(BigFootState.Throw, true)]
        [TestCase(BigFootState.Celebrate, false)]
        [TestCase(BigFootState.Stomp, false)]
        public void OnlyTheOneHeChasesHearsTheChase(BigFootState state, bool frantic)
        {
            Assert.That(Music.IsChase(state, true, false), Is.EqualTo(frantic));
            Assert.That(Music.IsChase(state, false, false), Is.False, "he is after someone else");
            Assert.That(Music.IsChase(state, true, true), Is.False, "the match is over");
        }

        [Test]
        public void TheChaseComesFastAndLeavesSlowly()
        {
            Assert.That(Music.Fade(0f, true, 0.6f), Is.EqualTo(1f));
            Assert.That(Music.Fade(1f, false, 0.6f), Is.InRange(0.7f, 0.95f));
            Assert.That(Music.Fade(1f, false, 5f), Is.EqualTo(0f));
        }

        [Test]
        public void TheMelodyRestsHalfOfTheTime()
        {
            Assert.That(new[] { 0f, 1.9f, 2f, 3.9f, 4f, 9.5f }.Select(Music.HasMelody),
                Is.EqualTo(new[] { true, true, false, false, true, true }));
        }

        [Test]
        public void TheForestSoundsLikeTheHour()
        {
            Assert.That(Ambience.SharesAt(DayTime.Start), Is.EqualTo((1f, 0f)));
            Assert.That(Ambience.SharesAt(DayTime.End), Is.EqualTo((0f, 1f)));
            for (float hour = DayTime.Start; hour <= DayTime.End; hour += 0.1f)
            {
                (float day, float night) = Ambience.SharesAt(hour);
                Assert.That(day * day + night * night, Is.EqualTo(1f).Within(0.001f), "at " + hour);
            }
        }

        [Test]
        public void AFootLandsAtEachWholeNumber()
        {
            var steps = new StepCounter();
            Assert.That(new[] { 3.4f, 3.9f, 4f, 4.2f, 4.9f, 5.1f }.Select(steps.Lands),
                Is.EqualTo(new[] { false, false, true, false, false, true }));
            Assert.That(steps.Landed, Is.EqualTo(2));
        }

        [Test]
        public void StartingToWalkAgainIsNotAStep()
        {
            var steps = new StepCounter();
            steps.Lands(6.5f);
            Assert.That(steps.Lands(0f), Is.False, "the animation went back to its start");
            Assert.That(steps.Lands(1f), Is.True);
            steps.Restart();
            Assert.That(steps.Lands(8f), Is.False, "another animation");
        }

        [Test]
        public void AWalkAndARunHaveTheRightRhythm()
        {
            Assert.That(StepsIn(10f, Speeds.PhotographerWalk), Is.InRange(15, 18));
            Assert.That(StepsIn(10f, Speeds.PhotographerSprint), Is.InRange(27, 30));
            Assert.That(StepsIn(10f, Speeds.PhotographerCrouch), Is.InRange(7, 9));
        }

        static int StepsIn(float seconds, float speed)
        {
            var steps = new StepCounter();
            const float frame = 1f / 30f;
            for (float time = 0f; time < seconds; time += frame)
            {
                steps.Lands(time * speed * PhotographerView.Steps);
            }

            return steps.Landed;
        }

        [Test]
        public void CrouchingIsAlmostSilent()
        {
            (float sprint, float sprintReach) = Footsteps.Of(Stance.Sprinting);
            (float walk, float walkReach) = Footsteps.Of(Stance.Standing);
            (float crouch, float crouchReach) = Footsteps.Of(Stance.Crouching);
            Assert.That(sprint > walk && sprintReach > walkReach);
            Assert.That(crouch < walk / 3f && crouchReach < walkReach / 3f);
            Assert.That(Footsteps.Of(Stance.Airborne).loudness, Is.Zero);
            Assert.That(Footsteps.Of(Stance.Down).loudness, Is.Zero);
        }

        [Test]
        public void HisStepsAreAWarning()
        {
            Assert.That(Footsteps.BigFootReach, Is.GreaterThan(BigFootSenses.SightRange), "heard before he can see them");
            Assert.That(Footsteps.LoudnessAt(0f, Footsteps.BigFootReach), Is.EqualTo(1f));
            Assert.That(Footsteps.LoudnessAt(Footsteps.BigFootReach, Footsteps.BigFootReach), Is.Zero);
            Assert.That(Footsteps.LoudnessAt(10f, Footsteps.BigFootReach), Is.GreaterThan(Footsteps.LoudnessAt(25f, Footsteps.BigFootReach)));
            Assert.That(Footsteps.Weight(Speeds.BigFootRun), Is.EqualTo(1f));
            Assert.That(Footsteps.Weight(0f), Is.LessThan(Footsteps.Weight(Speeds.BigFootWalk)));
        }

        [Test]
        public void TheShakeIsSmallShortAndOnlyClose()
        {
            Assert.That(StepShake.StrengthAt(StepShake.Reach), Is.Zero);
            Assert.That(StepShake.StrengthAt(100f), Is.Zero);
            Assert.That(StepShake.StrengthAt(StepShake.Close), Is.EqualTo(1f));
            Assert.That(StepShake.StrengthAt(8f), Is.GreaterThan(StepShake.StrengthAt(14f)));
            Assert.That(StepShake.Length, Is.LessThan(BigFootMoves.RunCycle / 2f), "it ends before his next step");

            float most = 0f;
            for (float since = 0f; since < StepShake.Length; since += 0.005f)
            {
                Vector3 turn = StepShake.TurnAt(since, 1f, 1);
                most = Mathf.Max(most, turn.magnitude);
                Assert.That(StepShake.TurnAt(since, 1f, -1).z, Is.EqualTo(-turn.z), "the other foot");
            }

            Assert.That(most, Is.InRange(0.3f, 1f), "degrees");
            Assert.That(StepShake.TurnAt(0f, 1f, 1), Is.EqualTo(Vector3.zero));
            Assert.That(StepShake.TurnAt(StepShake.Length, 1f, 1), Is.EqualTo(Vector3.zero));
        }

        /// <summary>Footsteps finds them by name.</summary>
        [Test]
        public void BigFootHasTheTwoAnimationsWithSteps()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/Controllers/BigFoot.controller");
            Assert.That(new[] { "Move", "Step" }, Is.SubsetOf(controller.layers[0].stateMachine.states.Select(one => one.state.name)));
        }

        [Test]
        public void TheMelodyFitsItsMusic()
        {
            Assert.That(Clip("music-calm-melody").samples, Is.EqualTo(Clip("music-calm").samples));
        }

        /// <summary>A sound that doesn't go through Effects would ignore the volume that the player chose.</summary>
        [Test]
        public void EverySoundFollowsTheSetting()
        {
            string[] others = Directory.GetFiles("Assets/Scripts/Game", "*.cs", SearchOption.AllDirectories)
                .Where(one => Path.GetFileName(one) != "Effects.cs")
                .Where(one => File.ReadAllText(one) is var code && (code.Contains(".PlayOneShot(") || code.Contains(".PlayClipAtPoint(")))
                .ToArray();
            Assert.That(others, Is.Empty, "Use Effects.Play or Effects.PlayAt");
        }

        /// <summary>If it fails: Tools > Big Foot > Rebuild Sound In Scene.</summary>
        [Test]
        public void TheSceneHasItsSounds()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            Assert.That(Object.FindObjectsByType<Music>(FindObjectsInactive.Include), Has.Length.EqualTo(1));
            Assert.That(Object.FindObjectsByType<Ambience>(FindObjectsInactive.Include), Has.Length.EqualTo(1));
            Assert.That(Object.FindObjectsByType<Footsteps>(FindObjectsInactive.Include), Has.Length.EqualTo(1));
        }
    }
}
