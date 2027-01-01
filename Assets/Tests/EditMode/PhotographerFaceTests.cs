using System.Collections.Generic;
using System.Linq;
using DontMess.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public class PhotographerFaceTests
    {
        static IEnumerable<string> Expressions => FigureFace.BlinkNames
            .Concat(new[] { FigureFace.FearName, FigureFace.CalmName, FigureFace.MouthClosedName });

        static GameObject Prefab => AssetDatabase.LoadAssetAtPath<GameObject>(PhotographerPrefab.Path);

        [TestCase(BigFootState.Chase, true, false, true)]
        [TestCase(BigFootState.Throw, true, false, true)]
        [TestCase(BigFootState.Chase, false, false, false)]
        [TestCase(BigFootState.Wander, true, false, false)]
        [TestCase(BigFootState.Celebrate, false, true, true)]
        public void IsScaredOfWhatHappensToThem(BigFootState his, bool isAfterThem, bool isStunned, bool expected) =>
            Assert.AreEqual(expected, PhotographerFace.IsScaredWhen(his, isAfterThem, isStunned));

        [Test]
        public void EveryLevelHasAFaceThatMoves()
        {
            Assert.IsNotNull(Prefab.GetComponent<PhotographerFace>());
            LOD[] levels = Prefab.GetComponentInChildren<LODGroup>().GetLODs();
            int characters = System.Enum.GetValues(typeof(CharacterKind)).Length;
            // The bodies come first, and then the clothes.
            foreach (SkinnedMeshRenderer body in levels.SelectMany(level => level.renderers.Take(characters)).Cast<SkinnedMeshRenderer>())
            {
                Mesh mesh = body.sharedMesh;
                foreach (string name in Expressions)
                {
                    int index = mesh.GetBlendShapeIndex(name);
                    Assert.GreaterOrEqual(index, 0, body.name + " " + name);
                    var moves = new Vector3[mesh.vertexCount];
                    mesh.GetBlendShapeFrameVertices(index, 0, moves, null, null);
                    Assert.IsTrue(moves.Any(one => one.magnitude > 0.0005f * mesh.bounds.size.magnitude), body.name + " " + name + " does something");
                }
            }
        }
    }
}
