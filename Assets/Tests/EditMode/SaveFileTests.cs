using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DontMess.Tests
{
    public sealed class SaveFileTests
    {
        /// <summary>Where the text starts, after the first line with the version and the checksum.</summary>
        const int FirstOfText = 80;

        string root;
        string path;

        string Backup => path + ".backup";

        [SetUp]
        public void Prepare()
        {
            root = Path.Combine(Path.GetTempPath(), "DontMessSaves-" + Guid.NewGuid());
            path = Path.Combine(root, "test.save");
        }

        [TearDown]
        public void Delete()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }

        /// <summary>The save says "new" and its backup "old".</summary>
        void SaveTwice()
        {
            var file = new SaveFile(path);
            Assert.IsTrue(file.Save("old"));
            Assert.IsTrue(file.Save("new"));
        }

        void Expect(SaveState state, string text)
        {
            var file = new SaveFile(path);
            Assert.AreEqual(state, file.State);
            Assert.AreEqual(text, file.Text);
        }

        string[] Damaged() => Directory.GetFiles(root, "*.damaged-*");

        static void Flip(string file, int place)
        {
            byte[] all = File.ReadAllBytes(file);
            all[place] ^= 1;
            File.WriteAllBytes(file, all);
        }

        [Test]
        public void TheFirstTimeThereIsNothing()
        {
            Expect(SaveState.New, null);
            Assert.IsFalse(Directory.Exists(root), "Reading must not write.");
        }

        [Test]
        public void ReadsWhatItSaved()
        {
            const string text = "{ \"name\": \"Iñaki 照片\" }\nline two\r\n";
            Assert.IsTrue(new SaveFile(path).Save(text));
            Expect(SaveState.Loaded, text);
        }

        [Test]
        public void ReadsAnEmptyText()
        {
            Assert.IsTrue(new SaveFile(path).Save(""));
            Expect(SaveState.Loaded, "");
        }

        [Test]
        public void KeepsTheSaveBeforeAsABackupAndNothingElse()
        {
            SaveTwice();
            Expect(SaveState.Loaded, "new");
            CollectionAssert.AreEquivalent(new[] { path, Backup }, Directory.GetFiles(root));
        }

        [Test]
        public void AFileCutAnywhereLoadsTheBackup()
        {
            SaveTwice();
            byte[] whole = File.ReadAllBytes(path);
            for (int length = 0; length < whole.Length; length++)
            {
                byte[] cut = whole.Take(length).ToArray();
                File.WriteAllBytes(path, cut);
                Expect(SaveState.Backup, "old");
                Assert.AreEqual(1, Damaged().Length, "Cut at " + length);
                CollectionAssert.AreEqual(cut, File.ReadAllBytes(Damaged()[0]), "It must be moved, not lost.");
                File.Delete(Damaged()[0]);
            }
        }

        [Test]
        public void AnyFlippedByteLoadsTheBackup()
        {
            SaveTwice();
            byte[] whole = File.ReadAllBytes(path);
            for (int place = 0; place < whole.Length; place++)
            {
                File.WriteAllBytes(path, whole);
                Flip(path, place);
                Expect(SaveState.Backup, "old");
            }
        }

        [Test]
        public void AMissingFileLoadsTheBackup()
        {
            SaveTwice();
            File.Delete(path);
            Expect(SaveState.Backup, "old");
        }

        [Test]
        public void SavingAfterLoadingTheBackupKeepsTheGoodBackup()
        {
            SaveTwice();
            Flip(path, FirstOfText);
            Assert.IsTrue(new SaveFile(path).Save("newer"));
            Expect(SaveState.Loaded, "newer");
            File.Delete(path);
            Expect(SaveState.Backup, "old");
        }

        [Test]
        public void BothDamagedStartsAgainAndKeepsTheFiles()
        {
            SaveTwice();
            Flip(path, FirstOfText);
            Flip(Backup, FirstOfText);
            var file = new SaveFile(path);
            Assert.AreEqual(SaveState.Lost, file.State);
            Assert.IsNull(file.Text);
            Assert.AreEqual(2, Damaged().Length);
            Assert.IsTrue(file.Save("again"));
            Expect(SaveState.Loaded, "again");
            Assert.AreEqual(2, Damaged().Length);
        }

        [Test]
        public void DamagedWithoutABackupIsLostAndNotNew()
        {
            Assert.IsTrue(new SaveFile(path).Save("one"));
            File.WriteAllBytes(path, new byte[0]);
            Expect(SaveState.Lost, null);
            Assert.AreEqual(1, Damaged().Length);
        }

        [Test]
        public void UpgradesAnOlderVersionOneStepAtATime()
        {
            Assert.IsTrue(new SaveFile(path).Save("one"));
            Func<string, string> toTwo = text => text + ", two";
            Func<string, string> toThree = text => text + ", three";

            var second = new SaveFile(path, toTwo);
            Assert.AreEqual("one, two", second.Text);
            Assert.AreEqual("one, two, three", new SaveFile(path, toTwo, toThree).Text);

            Assert.IsTrue(second.Save(second.Text));
            var third = new SaveFile(path, toTwo, toThree);
            Assert.AreEqual(SaveState.Loaded, third.State);
            Assert.AreEqual("one, two, three", third.Text, "The first step must not run again.");
        }

        [Test]
        public void UpgradesAnOlderBackup()
        {
            Assert.IsTrue(new SaveFile(path).Save("one"));
            Func<string, string> toTwo = text => text + ", two";
            Assert.IsTrue(new SaveFile(path, toTwo).Save("second"));
            Flip(path, FirstOfText);
            var file = new SaveFile(path, toTwo);
            Assert.AreEqual(SaveState.Backup, file.State);
            Assert.AreEqual("one, two", file.Text);
        }

        [Test]
        public void NeverWritesOverANewerVersion()
        {
            Assert.IsTrue(new SaveFile(path, text => text).Save("from the future"));
            byte[] before = File.ReadAllBytes(path);
            var file = new SaveFile(path);
            Assert.AreEqual(SaveState.Newer, file.State);
            Assert.IsNull(file.Text);
            Assert.IsFalse(file.CanSave);
            Assert.IsFalse(file.Save("today"));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(root));
        }

        [Test]
        public void NeverWritesOverANewerBackup()
        {
            Assert.IsTrue(new SaveFile(path, text => text).Save("from the future"));
            File.Move(path, Backup);
            var file = new SaveFile(path);
            Assert.AreEqual(SaveState.Newer, file.State);
            Assert.IsFalse(file.Save("today"));
        }

        [Test]
        public void AFileThatCannotBeReadStaysAsItIs()
        {
            SaveTwice();
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var file = new SaveFile(path);
                Assert.AreEqual(SaveState.Unreadable, file.State);
                Assert.IsFalse(file.Save("other"));
            }

            Expect(SaveState.Loaded, "new");
        }

        [Test]
        public void ACrashWhileWritingLosesNothing()
        {
            SaveTwice();
            File.WriteAllText(path + ".new", "DontMessSave 1 half of");
            Expect(SaveState.Loaded, "new");
            Assert.IsTrue(new SaveFile(path).Save("after"));
            Expect(SaveState.Loaded, "after");
        }
    }
}
