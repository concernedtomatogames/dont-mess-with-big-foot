using System;
using System.IO;
using NUnit.Framework;

namespace DontMess.Tests
{
    public sealed class BugReportTests
    {
        static readonly DateTime When = new(2026, 12, 30, 23, 5, 9);

        string root;

        [SetUp]
        public void Prepare() => root = Path.Combine(Path.GetTempPath(), "DontMessBugs-" + Guid.NewGuid());

        [TearDown]
        public void Delete()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }

        string Save(string words, byte[] picture = null) =>
            BugReport.Save(root, When, words, new[] { "YOU: (1.00, 2.00, 3.00)" }, new string[0], new[] { "a message" }, picture);

        [Test]
        public void SavesWordsPositionsMessagesAndPicture()
        {
            string folder = Save("  He floats.\nLine two: ñ ", new byte[] { 1, 2, 3 });
            Assert.That(Path.GetFileName(folder), Is.EqualTo("2026-12-30_23-05-09"));
            string text = File.ReadAllText(Path.Combine(folder, "report.md"));
            Assert.That(text, Does.Contain("\n\nHe floats.\nLine two: ñ\n"));
            Assert.That(text, Does.Contain("- YOU: (1.00, 2.00, 3.00)"));
            Assert.That(text, Does.Contain("a message"));
            Assert.That(File.ReadAllBytes(Path.Combine(folder, "picture.png")), Is.EqualTo(new byte[] { 1, 2, 3 }));
        }

        [Test]
        public void NeverWritesOverAnotherReport()
        {
            string first = Save("one");
            string second = Save("two");
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(File.ReadAllText(Path.Combine(first, "report.md")), Does.Contain("one"));
        }

        [Test]
        public void SaysWhenNothingWasWritten() =>
            Assert.That(File.ReadAllText(Path.Combine(Save(" "), "report.md")), Does.Contain("(The player wrote nothing.)"));
    }
}
