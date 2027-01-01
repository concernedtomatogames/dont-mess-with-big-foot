using NUnit.Framework;

namespace DontMess.Tests
{
    public sealed class PlayerNameTests
    {
        const string Users = "\"users\"\n{\n\t\"1\"\n\t{\n\t\t\"AccountName\"\t\t\"first\"\n\t\t\"PersonaName\"\t\t\"The First\"\n\t\t\"MostRecent\"\t\t\"0\"\n\t}\n"
            + "\t\"2\"\n\t{\n\t\t\"AccountName\"\t\t\"second\"\n\t\t\"PersonaName\"\t\t\"Big \\\"Foot\\\" {fan}\"\n\t\t\"MostRecent\"\t\t\"1\"\n\t}\n}\n";

        [TestCase("  Ana  ", "Ana")]
        [TestCase("Ana\n  María\t2", "Ana María 2")]
        [TestCase("<color=red>Ana</color>", "color=redAna/col")]
        [TestCase("abcdefghijklmnopqrstuvwxyz", "abcdefghijklmnop")]
        [TestCase("abcdefghijklmno\U0001F43E", "abcdefghijklmno")]
        [TestCase(" \u200B\n ", "")]
        [TestCase(null, "")]
        public void IsSafeToShow(string written, string expected) => Assert.AreEqual(expected, PlayerName.Clean(written));

        [Test]
        public void TheLongestOneFitsInTheNetwork()
        {
            string name = new('漢', PlayerName.Longest);
            Assert.AreEqual(name, PlayerName.ForNetwork(name).ToString());
        }

        [Test]
        public void IsTheLastOneOnSteam() => Assert.AreEqual("Big \"Foot\" {fan}", PlayerName.FromSteam(Users));

        [TestCase("")]
        [TestCase("\"users\" { }")]
        [TestCase("something else")]
        public void NobodyIsOnSteam(string users) => Assert.AreEqual("", PlayerName.FromSteam(users));

        [Test]
        public void WhoeverHasNoNameIsCalledByTheirPlace()
        {
            Assert.AreEqual(GameText.Photographer(2), GameText.NameOf(default, 2));
            Assert.AreEqual("Ana", GameText.NameOf("Ana", 2));
        }
    }
}
