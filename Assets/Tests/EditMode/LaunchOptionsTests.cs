using System.Globalization;
using System.Threading;
using NUnit.Framework;

namespace DontMess.Tests
{
    public class LaunchOptionsTests
    {
        static LaunchOptions Parse(params string[] arguments) => new(arguments);

        [Test]
        public void ReadsNamesAndValues()
        {
            LaunchOptions options = Parse("game.exe", "-scenario", "move", "-host", "-port", "7777");

            Assert.AreEqual("move", options.Get("scenario"));
            Assert.AreEqual(7777, options.GetInt("port", 0));
            Assert.IsTrue(options.Has("host"));
            Assert.AreEqual("", options.Get("host"));
            Assert.IsFalse(options.Has("game.exe"));
        }

        [Test]
        public void IgnoresCaseAndKeepsTheLastValue()
        {
            LaunchOptions options = Parse("-Port", "1", "-port", "2");

            Assert.AreEqual(2, options.GetInt("PORT", 0));
        }

        [Test]
        public void UsesTheFallbackWhenMissingOrInvalid()
        {
            LaunchOptions options = Parse("-port", "banana", "-name");

            Assert.AreEqual(7777, options.GetInt("port", 7777));
            Assert.AreEqual(1.5f, options.GetFloat("missing", 1.5f));
            Assert.AreEqual("Ana", options.Get("name", "Ana"));
        }

        [Test]
        public void ReadsNegativeNumbersAsValues()
        {
            Assert.AreEqual(-5, Parse("-height", "-5").GetInt("height", 0));
            Assert.AreEqual(-0.5f, Parse("-height", "-.5").GetFloat("height", 0f));
        }

        [Test]
        public void ReadsDecimalsTheSameWayInSpanish()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("es-AR");
            try
            {
                Assert.AreEqual(1.5f, Parse("-speed", "1.5").GetFloat("speed", 0f));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
