using NUnit.Framework;

namespace DontMess.Tests
{
    public sealed class MatchAddressTests
    {
        [TestCase("127.0.0.1", "127.0.0.1", Session.DefaultPort)]
        [TestCase("  192.168.0.12 ", "192.168.0.12", Session.DefaultPort)]
        [TestCase("10.0.0.255:40000", "10.0.0.255", (ushort)40000)]
        public void ReadsWhatPeopleWrite(string text, string address, ushort port)
        {
            Assert.That(MatchAddress.TryParse(text, out string found, out ushort foundPort), Is.True);
            Assert.That(found, Is.EqualTo(address));
            Assert.That(foundPort, Is.EqualTo(port));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("7")]
        [TestCase("friend")]
        [TestCase("192.168.0")]
        [TestCase("192.168.0.256")]
        [TestCase("192.168.0.-1")]
        [TestCase("192.168. 0.1")]
        [TestCase("192.168.0.1:")]
        [TestCase("192.168.0.1:0")]
        [TestCase("192.168.0.1:70000")]
        [TestCase("192.168.0.1:1:2")]
        public void RejectsTheRest(string text)
        {
            Assert.That(MatchAddress.TryParse(text, out _, out _), Is.False);
        }

        [TestCase("AB12CD", true)]
        [TestCase(" ab12cd ", true)]
        [TestCase("AB12C", false)]
        [TestCase("AB12CDE", false)]
        [TestCase("AB-2CD", false)]
        [TestCase("10.0.0.1", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void KnowsACode(string text, bool expected)
        {
            Assert.That(OnlineMatch.IsCode(text), Is.EqualTo(expected));
        }

        [TestCase(Session.DefaultPort, "10.0.0.1")]
        [TestCase((ushort)40000, "10.0.0.1:40000")]
        public void WritesThePortOnlyIfItIsAnother(ushort port, string expected)
        {
            Assert.That(MatchAddress.Write("10.0.0.1", port), Is.EqualTo(expected));
        }
    }
}
