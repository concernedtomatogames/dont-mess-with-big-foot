using System;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public class BigFootFaceTests
    {
        static readonly string[] Expressions = BigFootFace.Expressions.Select(one => one.ToString())
            .Concat(BigFootFace.LookNames).Append(BigFootFace.BlinkName).ToArray();

        static GameObject Prefab => AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath);

        [Test]
        public void HeHasAFace() => Assert.IsNotNull(Prefab.GetComponent<BigFootFace>());

        [TestCase(BigFootState.Wander, false)]
        [TestCase(BigFootState.Suspicious, false)]
        [TestCase(BigFootState.Notice, false)]
        [TestCase(BigFootState.Chase, true)]
        [TestCase(BigFootState.Throw, true)]
        [TestCase(BigFootState.Celebrate, false)]
        [TestCase(BigFootState.Stomp, true)]
        [TestCase(BigFootState.Admire, false)]
        [TestCase(BigFootState.Argue, true)]
        [TestCase(BigFootState.PetDog, false)]
        [TestCase(BigFootState.Slip, false)]
        [TestCase(BigFootState.Rage, true)]
        public void IsMadOnlyWhenHeIsAngry(BigFootState state, bool isMad) => Assert.AreEqual(isMad, BigFootFace.IsMadWhen(state));

        [TestCase(BigFootState.Wander, BigFootExpression.Usual)]
        [TestCase(BigFootState.Notice, BigFootExpression.Surprised)]
        [TestCase(BigFootState.Slip, BigFootExpression.Surprised)]
        [TestCase(BigFootState.Celebrate, BigFootExpression.Happy)]
        [TestCase(BigFootState.Dancing, BigFootExpression.Happy)]
        [TestCase(BigFootState.PetDog, BigFootExpression.Happy)]
        [TestCase(BigFootState.Sleeping, BigFootExpression.Usual)]
        public void HasAFaceForWhatHappens(BigFootState state, BigFootExpression expected) =>
            Assert.AreEqual(expected, BigFootFace.ExpressionWhen(state));

        [TestCase(BigFootState.Wander, BigFootExpression.Mad)]
        [TestCase(BigFootState.Suspicious, BigFootExpression.Mad)]
        [TestCase(BigFootState.Celebrate, BigFootExpression.Happy)]
        [TestCase(BigFootState.Slip, BigFootExpression.Surprised)]
        public void IsNeverIndifferentWhenHeIsBerserk(BigFootState state, BigFootExpression expected) =>
            Assert.AreEqual(expected, BigFootFace.ExpressionWhen(state, true));

        [Test]
        public void GlancesAroundButMostlyLooksAhead()
        {
            const double step = 0.05;
            const int minutes = 10;
            var sides = new bool[2];
            double away = 0.0;
            for (double time = 0.0; time < minutes * 60.0; time += step)
            {
                Vector2 look = BigFootFace.GlanceAt(time);
                Assert.LessOrEqual(look.magnitude, 1f + 1e-4f);
                away += look == Vector2.zero ? 0.0 : step;
                sides[0] |= look.x < -0.8f;
                sides[1] |= look.x > 0.8f;
            }

            Assert.AreEqual(BigFootFace.GlanceTime / BigFootFace.GlanceEvery, away / (minutes * 60.0), 0.03);
            Assert.IsTrue(sides[0] && sides[1], "to both sides");
        }

        [TestCaseSource(nameof(Expressions))]
        public void EveryLevelHasTheExpressionAndItOnlyMovesHisFace(string expression)
        {
            SkinnedMeshRenderer[] levels = Prefab.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.AreEqual(4, levels.Length);
            foreach (SkinnedMeshRenderer level in levels)
            {
                Mesh mesh = level.sharedMesh;
                int index = mesh.GetBlendShapeIndex(expression);
                Assert.GreaterOrEqual(index, 0, level.name);
                Assert.AreEqual(0f, level.GetBlendShapeWeight(index), level.name + " starts with his usual face");
                var moves = new Vector3[mesh.vertexCount];
                var turns = new Vector3[mesh.vertexCount];
                mesh.GetBlendShapeFrameVertices(index, 0, moves, turns, null);
                int head = Array.FindIndex(level.bones, bone => bone.name.EndsWith("Head"));
                BoneWeight[] weights = mesh.boneWeights;
                int[] moved = Enumerable.Range(0, moves.Length).Where(i => moves[i].magnitude > 1e-4f * Size(mesh)).ToArray();
                Assert.Greater(moved.Length, 20, level.name);
                Assert.IsTrue(moved.All(i => weights[i].boneIndex0 == head && weights[i].weight0 > 0.99f), level.name + " moves more than his face");
                // Otherwise the light on his fur would change with his mood.
                int turned = Enumerable.Range(0, turns.Length).Count(i => turns[i].magnitude > 0.05f && weights[i].boneIndex0 != head);
                Assert.AreEqual(0, turned, level.name + " changes the light on his body");
                if (expression == nameof(BigFootExpression.Mad))
                {
                    Assert.IsTrue(moved.Any(i => turns[i].magnitude > 0.2f), level.name + " has no light on his brow");
                }
            }
        }

        [Test]
        public void BlinksOftenButShortly()
        {
            const double step = 0.01;
            const int minutes = 10;
            int blinks = 0;
            double last = 0.0;
            double longestWait = 0.0;
            double closed = 0.0;
            bool before = false;
            for (double time = 0.0; time < minutes * 60.0; time += step)
            {
                bool now = BigFootFace.BlinksAt(time);
                closed += now ? step : 0.0;
                if (now && !before)
                {
                    blinks++;
                    longestWait = Math.Max(longestWait, time - last);
                    last = time;
                }

                before = now;
            }

            Assert.AreEqual(minutes * 60.0 / BigFootFace.BlinkEvery, blinks, 1.0);
            Assert.AreEqual(BigFootFace.BlinkTime, closed / blinks, 0.02);
            Assert.Less(longestWait, 2.0 * BigFootFace.BlinkEvery);
        }

        static float Size(Mesh mesh) => mesh.bounds.size.magnitude;
    }
}
