using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class MatchFlowTests
    {
        [TestCase(MatchStage.Hunt, false, false, false, false, MatchStage.Hunt, LossReason.None, TestName = "The match goes on")]
        [TestCase(MatchStage.Hunt, true, false, false, false, MatchStage.Finale, LossReason.None, TestName = "A full meter starts the finale")]
        [TestCase(MatchStage.Hunt, false, true, false, false, MatchStage.Lost, LossReason.OutOfTime, TestName = "Bigfoot wins at 3 a.m.")]
        [TestCase(MatchStage.Hunt, false, false, true, false, MatchStage.Lost, LossReason.NoCameras, TestName = "Bigfoot wins without cameras")]
        [TestCase(MatchStage.Hunt, true, true, true, false, MatchStage.Finale, LossReason.None, TestName = "The last photo counts, also at 3 a.m.")]
        [TestCase(MatchStage.Finale, true, true, true, false, MatchStage.Finale, LossReason.None, TestName = "Nobody loses in the finale")]
        [TestCase(MatchStage.Finale, true, true, true, true, MatchStage.Won, LossReason.None, TestName = "The van leaves")]
        [TestCase(MatchStage.Won, true, true, true, true, MatchStage.Won, LossReason.None, TestName = "A win stays a win")]
        [TestCase(MatchStage.Lost, true, true, true, true, MatchStage.Lost, LossReason.None, TestName = "A loss stays a loss")]
        public void Next(MatchStage now, bool full, bool late, bool hopeless, bool leaves, MatchStage stage, LossReason why) =>
            Assert.AreEqual((stage, why), MatchFlow.Next(now, full, late, hopeless, leaves));

        [Test]
        public void EveryonesBestPhotoIsInTheRankingFromBestToWorst()
        {
            var photos = new[] { Photo(0, 1, 300), Photo(4, 1, 900), Photo(0, 2, 450), Photo(9, 1, 100) };
            var ranking = FrontPage.Rank(photos, client => "Player " + client);
            CollectionAssert.AreEqual(new[] { "Player 4", "Player 0", "Player 9" }, ranking.ConvertAll(one => one.Name));
            CollectionAssert.AreEqual(new[] { 900, 450, 100 }, ranking.ConvertAll(one => one.Points));
        }

        [Test]
        public void EveryPlaceInTheGroupHasAName()
        {
            for (int slot = 0; slot < Session.MaxPlayers; slot++)
            {
                Assert.AreNotEqual(GameText.Photographer(-1), GameText.Photographer(slot));
            }
        }

        [Test]
        public void TheMatchHasAllItsParts()
        {
            var match = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ProofMeter.prefab");
            Assert.IsTrue(match.GetComponent<MatchFlow>() && match.GetComponent<FrontPage>() && match.GetComponent<MatchClock>());
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Photographer.prefab").GetComponent<StunPictures>());
        }

        static PhotoInfo Photo(ulong author, uint number, int points) => new() { Id = PhotoInfo.MakeId(author, number), Points = points };
    }
}
