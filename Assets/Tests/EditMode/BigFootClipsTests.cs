using System.Collections.Generic;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DontMess.Tests
{
    public class BigFootClipsTests
    {
        static readonly string[] Loops = { "Stand", "Idle", "Walk", "Run", "Step", "Search", "Water", "Yogurt", "WatchTv", "Dance", "Sleep", "Berries", "Honey", "Mushrooms", "WashFeet", "SkipStone" };

        Puppet puppet;

        [OneTimeSetUp]
        public void MakePuppet() => puppet = new Puppet();

        [OneTimeTearDown]
        public void Dispose() => puppet.Dispose();

        [TestCaseSource(typeof(BigFootClips), nameof(BigFootClips.Names))]
        public void FeetDontSinkOrFloat(string name)
        {
            SkinnedMeshRenderer body = puppet.Figure.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(one => one.sharedMesh.vertexCount).First();
            string[] bones = body.bones.Select(one => one.name).ToArray();
            // The long fur of his shins hangs over his feet and moves with the shin, so it is not a part of the foot.
            bool[] isFoot = body.sharedMesh.boneWeights.Select(one => bones[one.boneIndex0].Contains("Foot") || bones[one.boneIndex0].Contains("Toe")).ToArray();
            Assert.Greater(isFoot.Count(one => one), 100, "the skin of his feet");
            var mesh = new Mesh();
            var corners = new List<Vector3>();
            float lowest = float.PositiveInfinity;
            float highest = float.NegativeInfinity;
            float fur = float.PositiveInfinity;
            foreach (float time in Moments(name, 24))
            {
                puppet.Sample(BigFootClips.Load(name), time);
                body.BakeMesh(mesh, true);
                mesh.GetVertices(corners);
                Matrix4x4 toWorld = body.transform.localToWorldMatrix;
                float low = float.PositiveInfinity;
                for (int i = 0; i < isFoot.Length; i++)
                {
                    float height = toWorld.MultiplyPoint3x4(corners[i]).y;
                    if (isFoot[i])
                    {
                        low = Mathf.Min(low, height);
                    }

                    fur = Mathf.Min(fur, height);
                }

                lowest = Mathf.Min(lowest, low);
                highest = Mathf.Max(highest, low);
            }

            Object.DestroyImmediate(mesh);
            Assert.Greater(lowest, -0.045f, "into the ground");
            Assert.Greater(fur, -0.13f, "the tips of his fur into the grass");
            // He jumps in some of them, and both feet leave the ground when he runs.
            float most = name is "Celebrate" or "Notice" ? 0.7f : name is "Run" ? 0.3f : 0.045f;
            Assert.Less(highest, most, "over the ground");
        }

        [TestCaseSource(typeof(BigFootClips), nameof(BigFootClips.Names))]
        public void ArmsStayOutOfHisBelly(string name)
        {
            foreach (float time in Moments(name, 40))
            {
                puppet.Sample(BigFootClips.Load(name), time);
                Assert.Less(puppet.InsideBelly(0), 0.03f, "left arm at " + time);
                Assert.Less(puppet.InsideBelly(1), 0.03f, "right arm at " + time);
            }
        }

        [TestCase("Walk", Speeds.BigFootWalk)]
        [TestCase("Run", Speeds.BigFootRun)]
        public void TheFootOnTheGroundMovesLikeTheGround(string name, float speed)
        {
            AnimationClip clip = BigFootClips.Load(name);
            const int samples = 120;
            float step = clip.length / samples;
            var toes = new Vector3[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                puppet.Sample(clip, i * step);
                toes[i] = puppet.Bone(HumanBodyBones.LeftToes).position;
            }

            float floor = toes.Min(one => one.y);
            int count = 0;
            float slid = 0f;
            for (int i = 0; i < samples; i++)
            {
                if (toes[i].y < floor + 0.012f && toes[i + 1].y < floor + 0.012f)
                {
                    count++;
                    slid += Mathf.Abs(toes[i + 1].z - toes[i].z + speed * step);
                }
            }

            Assert.Greater(count, samples / 8, "steps on the ground for a while");
            Assert.Less(slid / count / step, speed * 0.08f, "meters per second that it slides");
        }

        // The game keeps a foot in its place while this says that it is on the ground.
        [TestCase("Walk", Speeds.BigFootWalk)]
        [TestCase("Run", Speeds.BigFootRun)]
        public void TheGameKnowsWhenAFootIsOnTheGround(string name, float speed)
        {
            AnimationClip clip = BigFootClips.Load(name);
            for (int side = 0; side < 2; side++)
            {
                HumanBodyBones bone = side == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes;
                var toes = new List<Vector3>();
                for (float phase = side * 0.5f + 0.01f; BigFootMoves.IsOnTheGround(side, phase, speed); phase += 0.02f)
                {
                    puppet.Sample(clip, Mathf.Repeat(phase, 1f) * clip.length);
                    toes.Add(puppet.Bone(bone).position + new Vector3(0f, 0f, speed * clip.length * phase));
                }

                Assert.Greater(toes.Count, 10, "moments on the ground");
                Assert.Less(toes.Max(one => one.z) - toes.Min(one => one.z), 0.1f, "meters that it moves on the ground");
            }
        }

        [Test]
        public void LoopsEndWhereTheyStart()
        {
            foreach (string name in Loops)
            {
                AnimationClip clip = BigFootClips.Load(name);
                Assert.IsTrue(clip.isLooping, name);
                foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.Head })
                {
                    puppet.Sample(clip, 0f);
                    Vector3 start = puppet.Bone(bone).position;
                    // The end of a loop, not its beginning again.
                    puppet.Sample(clip, clip.length - 0.0005f);
                    Assert.Less(Vector3.Distance(start, puppet.Bone(bone).position), 0.02f, name + " " + bone);
                }
            }
        }

        [Test]
        public void EveryClipLastsWhatTheGameWaits()
        {
            Assert.AreEqual(BigFootMoves.Throw, BigFootClips.Load("Throw").length, 0.02f);
            Assert.AreEqual(BigFootMoves.Celebrate, BigFootClips.Load("Celebrate").length, 0.02f);
            Assert.AreEqual(BigFootMoves.Stomp, BigFootClips.Load("Stomp").length, 0.02f);
            Assert.AreEqual(BigFootMoves.Notice, BigFootClips.Load("Notice").length, 0.02f);
            Assert.AreEqual(BigFootMoves.Search, BigFootClips.Load("Search").length, 0.02f);
            Assert.AreEqual(BigFootMoves.Scratch, BigFootClips.Load("Scratch").length, 0.02f);
            // The stone leaves his hand with it.
            Assert.AreEqual(BigFootMoves.SkipStone, BigFootClips.Load("SkipStone").length, 0.02f);
            // The cup comes and goes with it.
            Assert.AreEqual(BigFootMoves.Yogurt, BigFootClips.Load("Yogurt").length, 0.02f);
        }

        [Test]
        public void TheStepsMatchTheSpeedAlsoBetweenWalkingAndRunning()
        {
            Assert.AreEqual(1f, BigFootMoves.StepRate(Speeds.BigFootWalk), 0.001f);
            Assert.AreEqual(1f, BigFootMoves.StepRate(Speeds.BigFootRun), 0.001f);
            Assert.That(BigFootMoves.StepRate(4f), Is.InRange(1f, 1.35f));
        }

        [Test]
        public void HisAnimatorHasAStateForEachThingHeDoes()
        {
            var animator = AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath).GetComponent<Animator>();
            Assert.IsFalse(animator.applyRootMotion);
            var controller = (AnimatorController)animator.runtimeAnimatorController;
            ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
            CollectionAssert.AreEquivalent(new[] { "Idle", "Scratch", "Step", "Search", "Notice", "Throw", "Celebrate", "Stomp", "Move", "Water", "Yogurt", "WatchTv", "Dance", "Sleep", "Berries", "Honey", "Mushrooms", "WashFeet", "SkipStone" },
                states.Select(one => one.state.name));
            Assert.IsTrue(states.All(one => one.state.motion != null));
        }

        static IEnumerable<float> Moments(string name, int count) =>
            Enumerable.Range(0, count + 1).Select(i => BigFootClips.Load(name).length * 0.999f * i / count);
    }
}
