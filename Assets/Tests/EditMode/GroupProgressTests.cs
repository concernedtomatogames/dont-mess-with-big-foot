using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DontMess.Tests
{
    public sealed class GroupProgressTests
    {
        string root;

        [SetUp]
        public void Prepare() => root = Path.Combine(Path.GetTempPath(), "DontMessGroup-" + Guid.NewGuid());

        [TearDown]
        public void Delete()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }

        /// <summary>A photo with as many points as its number.</summary>
        static BankedPhoto Photo(int number) => new()
        {
            Match = 5,
            Id = (ulong)number,
            Activity = BigFootActivity.Dancing,
            ShowsBigFoot = true,
            Points = number,
            Stars = 3,
        };

        static byte[] Jpg(int number) => new byte[] { 0xFF, 0xD8, (byte)number };

        static bool Hang(GroupProgress group, int number) => group.Hang(Photo(number), "Iñaki", Jpg(number));

        string[] Pictures() => Directory.GetFiles(Path.Combine(root, "wall"));

        [Test]
        public void SavesLevelsAndPhotos()
        {
            var group = new GroupProgress(root);
            Assert.AreEqual(1, group.Levels);
            Assert.IsTrue(group.FinishLevel(1));
            Assert.IsTrue(Hang(group, 10));
            Assert.IsTrue(Hang(group, 30));
            Assert.IsTrue(Hang(group, 20));
            CollectionAssert.AreEqual(Jpg(30), group.PictureOf(group.Wall[0]), "Also before saving.");
            Assert.IsTrue(group.Save());

            group = new GroupProgress(root);
            Assert.AreEqual(SaveState.Loaded, group.State);
            Assert.AreEqual(2, group.Levels);
            CollectionAssert.AreEqual(new[] { 30, 20, 10 }, group.Wall.Select(one => one.points));
            WallPhoto best = group.Wall[0];
            Assert.AreEqual("Iñaki", best.photographer);
            Assert.AreEqual("Dancing", best.activity);
            Assert.AreEqual(3, best.stars);
            CollectionAssert.AreEqual(Jpg(30), group.PictureOf(best));
        }

        [Test]
        public void LevelsUnlockOneByOne()
        {
            var group = new GroupProgress(root);
            Assert.IsFalse(group.FinishLevel(2), "It is locked.");
            for (int level = 1; level < GroupProgress.LevelCount; level++)
            {
                Assert.IsTrue(group.FinishLevel(level));
                Assert.IsFalse(group.FinishLevel(level), "The second time it unlocks nothing.");
            }

            Assert.IsFalse(group.FinishLevel(GroupProgress.LevelCount));
            Assert.AreEqual(GroupProgress.LevelCount, group.Levels);
        }

        [Test]
        public void TheWallKeepsTheBest()
        {
            var group = new GroupProgress(root);
            for (int i = 1; i <= GroupProgress.WallSize; i++)
            {
                Assert.IsTrue(Hang(group, i + 10));
            }

            Assert.IsFalse(Hang(group, 5), "Worse than all of them.");
            Assert.IsFalse(Hang(group, 12), "It is already there.");
            Assert.IsTrue(Hang(group, 100));
            Assert.AreEqual(GroupProgress.WallSize, group.Wall.Count);
            Assert.AreEqual(100, group.Wall[0].points);
            Assert.AreEqual(12, group.Wall[group.Wall.Count - 1].points);
            Assert.IsTrue(group.Save());
            Assert.AreEqual(GroupProgress.WallSize, Pictures().Length, "The one that left before saving has no file.");
        }

        [Test]
        public void ThePhotoWithoutBigFootOrImageStaysOut()
        {
            var group = new GroupProgress(root);
            BankedPhoto nobody = Photo(10);
            nobody.ShowsBigFoot = false;
            Assert.IsFalse(group.Hang(nobody, "Ana", Jpg(10)));
            Assert.IsFalse(group.Hang(Photo(10), "Ana", null));
        }

        [Test]
        public void TheBackupStillHasItsImages()
        {
            var group = new GroupProgress(root);
            for (int i = 1; i <= GroupProgress.WallSize; i++)
            {
                Hang(group, i);
            }

            Assert.IsTrue(group.Save());
            Hang(group, 100);
            Assert.IsTrue(group.Save());
            Assert.AreEqual(GroupProgress.WallSize + 1, Pictures().Length);

            byte[] whole = File.ReadAllBytes(Path.Combine(root, "group.save"));
            File.WriteAllBytes(Path.Combine(root, "group.save"), new byte[0]);
            var before = new GroupProgress(root);
            Assert.AreEqual(SaveState.Backup, before.State);
            Assert.That(before.Wall.Select(before.PictureOf), Is.All.Not.Null);

            // With the good file back and one save more, nothing needs the image that left.
            File.WriteAllBytes(Path.Combine(root, "group.save"), whole);
            group = new GroupProgress(root);
            Assert.IsTrue(group.Save());
            Assert.AreEqual(GroupProgress.WallSize, Pictures().Length);
            Assert.That(group.Wall.Select(group.PictureOf), Is.All.Not.Null);
        }

        [Test]
        public void NoticesADamagedOrMissingImage()
        {
            var group = new GroupProgress(root);
            Hang(group, 10);
            Assert.IsTrue(group.Save());
            File.WriteAllBytes(Pictures()[0], new byte[] { 0xFF });
            Assert.IsNull(group.PictureOf(group.Wall[0]));
            File.Delete(Pictures()[0]);
            Assert.IsNull(group.PictureOf(group.Wall[0]));
        }

        [Test]
        public void ANewerSaveStaysAsItIs()
        {
            string path = Path.Combine(root, "group.save");
            Assert.IsTrue(new SaveFile(path, text => text).Save("{}"));
            byte[] before = File.ReadAllBytes(path);
            var group = new GroupProgress(root);
            Assert.AreEqual(SaveState.Newer, group.State);
            Hang(group, 10);
            Assert.IsFalse(group.Save());
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
            Assert.IsFalse(Directory.Exists(Path.Combine(root, "wall")));
        }
    }
}
