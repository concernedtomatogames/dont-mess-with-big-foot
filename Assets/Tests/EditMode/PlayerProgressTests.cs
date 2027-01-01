using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DontMess.Tests
{
    public sealed class PlayerProgressTests
    {
        const ulong Me = 3;
        const ulong Teammate = 4;

        string root;
        ulong nextId;

        [SetUp]
        public void Prepare()
        {
            root = Path.Combine(Path.GetTempPath(), "DontMessPlayer-" + Guid.NewGuid());
            nextId = 1;
        }

        [TearDown]
        public void Delete()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }

        BankedPhoto Photo(BigFootActivity activity, bool bullseye = false, bool night = false) => new()
        {
            Match = 77,
            Id = Me << 32 | nextId++,
            Author = Me,
            Activity = activity,
            ShowsBigFoot = true,
            Bullseye = bullseye,
            Night = night,
            Points = 100,
            Stars = 2,
        };

        BankedPhoto[] Some(int count, BigFootActivity activity) => Enumerable.Range(0, count).Select(_ => Photo(activity)).ToArray();

        /// <summary>
        /// Exactly what an album needs. Taking away any of them must leave it unfinished, and all of them must finish it, in
        /// any order.
        /// </summary>
        void NeedsAllOf(Album album, Unlock reward, params BankedPhoto[] photos)
        {
            for (int missing = 0; missing < photos.Length; missing++)
            {
                var almost = new PlayerProgress(root);
                foreach (BankedPhoto photo in photos.Where((_, i) => i != missing))
                {
                    Assert.IsTrue(almost.Bank(photo, Me).Exists(one => one.Album == album && !one.Completed), "Without " + missing);
                }

                Assert.IsFalse(almost.IsComplete(album));
                Assert.IsFalse(almost.Has(reward));

                AlbumNews last = almost.Bank(photos[missing], Me).Single(one => one.Album == album);
                Assert.IsTrue(last.Completed);
                Assert.AreSame(reward, last.Unlocked);
                Assert.IsTrue(almost.IsComplete(album));
                Assert.IsTrue(almost.Has(reward));
            }
        }

        [Test]
        public void EveryAlbumAndEveryRewardHasAName()
        {
            foreach (Album album in Albums.All)
            {
                Assert.IsNotEmpty(GameText.Of(album));
            }

            foreach (Unlock item in Unlocks.All)
            {
                Assert.IsNotEmpty(GameText.Of(item));
            }
        }

        [Test]
        public void MorningJog() => NeedsAllOf(Albums.MorningJog, Unlocks.SimpleHat,
            Photo(BigFootActivity.Running), Photo(BigFootActivity.Chasing), Photo(BigFootActivity.Running));

        [Test]
        public void GreenThumb() => NeedsAllOf(Albums.GreenThumb, Unlocks.Gardener, Some(3, BigFootActivity.Watering));

        [Test]
        public void SplashZone() => NeedsAllOf(Albums.SplashZone, Unlocks.YogurtSkin, Some(3, BigFootActivity.Celebrating));

        [Test]
        public void BestFriends() => NeedsAllOf(Albums.BestFriends, Unlocks.SteadyCamera,
            Photo(BigFootActivity.PettingDog), Photo(BigFootActivity.PettingDog, bullseye: true), Photo(BigFootActivity.PettingDog));

        [Test]
        public void CouchPotato() => NeedsAllOf(Albums.CouchPotato, Unlocks.ZoomCamera,
            Photo(BigFootActivity.WatchingTv), Photo(BigFootActivity.WatchingTv), Photo(BigFootActivity.WatchingTv, night: true),
            Photo(BigFootActivity.WatchingTv));

        [Test]
        public void NightShift() => NeedsAllOf(Albums.NightShift, Unlocks.NightCamera,
            Photo(BigFootActivity.Walking, night: true), Photo(BigFootActivity.Chasing, night: true),
            Photo(BigFootActivity.Gathering, night: true), Photo(BigFootActivity.Sleeping, night: true));

        [Test]
        public void SecretLife() => NeedsAllOf(Albums.SecretLife, Unlocks.GoldenSkin,
            Photo(BigFootActivity.Dancing), Photo(BigFootActivity.Sleeping), Photo(BigFootActivity.MakingYogurt),
            Photo(BigFootActivity.PettingDog), Photo(BigFootActivity.InPit));

        [Test]
        public void ThereAreSevenAlbumsWithTheirOwnRewards()
        {
            Assert.AreEqual(7, Albums.All.Count);
            Assert.AreEqual(7, Albums.All.Select(one => one.Id).Distinct().Count());
            Assert.AreEqual(7, Albums.All.Select(one => one.Reward).Distinct().Count());
            Assert.That(Albums.All.Select(one => one.Places.Count), Is.All.InRange(3, 5));
        }

        [Test]
        public void PlainPhotosNeverTakeThePlaceOfTheBullseye()
        {
            var progress = new PlayerProgress(root);
            foreach (BankedPhoto photo in Some(5, BigFootActivity.PettingDog))
            {
                progress.Bank(photo, Me);
            }

            Assert.AreEqual(2, progress.PhotosOf(Albums.BestFriends).Count(one => one != null));
            Assert.IsFalse(progress.IsComplete(Albums.BestFriends));
        }

        [Test]
        public void TheNightNeedsDifferentActivities()
        {
            var progress = new PlayerProgress(root);
            Assert.AreEqual(1, progress.Bank(Photo(BigFootActivity.Walking, night: true), Me).Count);
            Assert.IsEmpty(progress.Bank(Photo(BigFootActivity.Walking, night: true), Me));
            Assert.IsEmpty(progress.Bank(Photo(BigFootActivity.Standing, night: true), Me), "Standing looks like walking.");
            Assert.IsEmpty(progress.Bank(Photo(BigFootActivity.Gathering), Me), "By day.");
        }

        [Test]
        public void OnePhotoCanCountForSeveralAlbums()
        {
            List<AlbumNews> news = new PlayerProgress(root).Bank(Photo(BigFootActivity.PettingDog, night: true), Me);
            CollectionAssert.AreEqual(new[] { Albums.BestFriends, Albums.NightShift, Albums.SecretLife }, news.Select(one => one.Album));
        }

        [Test]
        public void TheSamePhotoCountsOnce()
        {
            var progress = new PlayerProgress(root);
            BankedPhoto photo = Photo(BigFootActivity.Watering);
            Assert.AreEqual(1, progress.Bank(photo, Me).Count);
            Assert.IsEmpty(progress.Bank(photo, Me));
            Assert.IsTrue(progress.Save());
            progress = new PlayerProgress(root);
            Assert.IsEmpty(progress.Bank(photo, Me), "Also after opening the game again.");
            Assert.AreEqual(1, progress.PhotosOf(Albums.GreenThumb).Count(one => one != null));
        }

        [Test]
        public void TheSameNumberInAnotherMatchIsAnotherPhoto()
        {
            var progress = new PlayerProgress(root);
            BankedPhoto photo = Photo(BigFootActivity.Watering);
            progress.Bank(photo, Me);
            photo.Match++;
            Assert.AreEqual(1, progress.Bank(photo, Me).Count);
        }

        [Test]
        public void APhotoDeliveredByATeammateCountsForWhoTookIt()
        {
            // Every computer sees the same photo in the van. Nothing in it says who delivered it.
            BankedPhoto photo = Photo(BigFootActivity.Watering);
            var mine = new PlayerProgress(Path.Combine(root, "me"));
            var theirs = new PlayerProgress(Path.Combine(root, "teammate"));
            Assert.AreEqual(1, mine.Bank(photo, Me).Count);
            Assert.IsEmpty(theirs.Bank(photo, Teammate));
            Assert.That(theirs.PhotosOf(Albums.GreenThumb), Is.All.Null);
        }

        [Test]
        public void APhotoWithoutBigFootDoesNotCount()
        {
            BankedPhoto photo = Photo(BigFootActivity.Walking, night: true);
            photo.ShowsBigFoot = false;
            Assert.IsEmpty(new PlayerProgress(root).Bank(photo, Me));
        }

        [Test]
        public void ACompleteAlbumTakesNoMorePhotos()
        {
            var progress = new PlayerProgress(root);
            foreach (BankedPhoto photo in Some(3, BigFootActivity.Watering))
            {
                progress.Bank(photo, Me);
            }

            Assert.IsEmpty(progress.Bank(Photo(BigFootActivity.Watering), Me));
        }

        [Test]
        public void SavesEverything()
        {
            var progress = new PlayerProgress(root);
            Assert.AreEqual(SaveState.New, progress.State);
            foreach (BankedPhoto photo in Some(3, BigFootActivity.Watering))
            {
                progress.Bank(photo, Me);
            }

            BankedPhoto best = Photo(BigFootActivity.PettingDog, bullseye: true, night: true);
            best.Points = 2531;
            best.Stars = 5;
            progress.Bank(best, Me);
            Assert.IsTrue(progress.Choose(Unlocks.Gardener));
            Assert.IsTrue(progress.Save());

            progress = new PlayerProgress(root);
            Assert.AreEqual(SaveState.Loaded, progress.State);
            Assert.IsTrue(progress.IsComplete(Albums.GreenThumb));
            Assert.IsTrue(progress.Has(Unlocks.Gardener));
            Assert.IsTrue(progress.Has(Unlocks.StrawHat), "the hat of the gardener too");
            Assert.IsFalse(progress.Has(Unlocks.SimpleHat));
            Assert.AreSame(Unlocks.Gardener, progress.Chosen(UnlockKind.Outfit));
            AlbumPhoto saved = progress.PhotosOf(Albums.BestFriends)[0];
            Assert.AreEqual(best.Key, saved.key);
            Assert.AreEqual("PettingDog", saved.activity);
            Assert.IsTrue(saved.bullseye);
            Assert.IsTrue(saved.night);
            Assert.AreEqual(2531, saved.points);
            Assert.AreEqual(5, saved.stars);
        }

        [Test]
        public void OnlyWhatThePlayerHasCanBeChosen()
        {
            var progress = new PlayerProgress(root);
            foreach (UnlockKind kind in Enum.GetValues(typeof(UnlockKind)))
            {
                Assert.AreSame(Unlocks.All.First(one => one.Kind == kind && one.IsFree), progress.Chosen(kind), kind.ToString());
            }

            Assert.IsFalse(progress.Choose(Unlocks.ZoomCamera));
            Assert.AreSame(Unlocks.StandardCamera, progress.Chosen(UnlockKind.Camera));
        }

        [Test]
        public void WhoTheyAreIsStillTheSameAfterARestart()
        {
            var progress = new PlayerProgress(root);
            Assert.IsFalse(progress.HasChosenCharacter);
            Assert.IsTrue(progress.Choose(Unlocks.Explorer) && progress.Choose(Unlocks.Beanie) && progress.Choose(Unlocks.Scarf));
            Assert.IsFalse(progress.HasChosenGlasses);
            Assert.IsTrue(progress.Choose(Unlocks.Aviators));
            progress.Color = "navy";
            progress.InWheelchair = true;
            progress.Name = " Iñaki\n";
            progress.Save();

            progress = new PlayerProgress(root);
            Assert.IsTrue(progress.HasChosenCharacter);
            Assert.AreSame(Unlocks.Explorer, progress.Chosen(UnlockKind.Character));
            Assert.AreSame(Unlocks.Beanie, progress.Chosen(UnlockKind.Hat));
            Assert.AreSame(Unlocks.Scarf, progress.Chosen(UnlockKind.Outfit));
            Assert.AreSame(Unlocks.Aviators, progress.Chosen(UnlockKind.Glasses));
            Assert.IsTrue(progress.Choose(Unlocks.NoGlasses) && progress.HasChosenGlasses, "none is a choice too");
            Assert.AreEqual("navy", progress.Color);
            Assert.IsTrue(progress.InWheelchair);
            Assert.AreEqual("Iñaki", progress.Name);
        }

        [Test]
        public void TheHatThatWasAnOutfitIsStillOn()
        {
            var old = new SavedData<PlayerData>(root, "player.save");
            old.Data.unlocked.Add("outfit-simple-hat");
            old.Data.outfit = "outfit-simple-hat";
            old.Save();

            var progress = new PlayerProgress(root);
            Assert.AreSame(Unlocks.SimpleHat, progress.Chosen(UnlockKind.Hat));
            Assert.AreSame(Unlocks.PlainOutfit, progress.Chosen(UnlockKind.Outfit));
        }

        [Test]
        public void TheBagIsStillPackedAfterARestart()
        {
            var progress = new PlayerProgress(root);
            Assert.IsFalse(progress.Bag.IsFull, "nobody has packed yet");
            var bag = new DistractionSet { First = DistractionKind.Treat, Second = DistractionKind.Banana, Third = DistractionKind.Banana };
            progress.Pack(new DistractionSet { First = DistractionKind.Toy, Second = DistractionKind.Toy, Third = DistractionKind.Toy });
            progress.Pack(bag);
            Assert.IsTrue(progress.Save());
            Assert.AreEqual(bag, new PlayerProgress(root).Bag);
        }

        [Test]
        public void ASaveFromBeforeTheBagsStillLoads()
        {
            new SaveFile(Path.Combine(root, "player.save")).Save("{\"photos\":[],\"unlocked\":[\"camera-zoom\"],\"camera\":\"camera-zoom\"}");
            var progress = new PlayerProgress(root);
            Assert.AreEqual(SaveState.Loaded, progress.State);
            Assert.AreSame(Unlocks.ZoomCamera, progress.Chosen(UnlockKind.Camera));
            Assert.IsFalse(progress.Bag.IsFull);
        }

        [Test]
        public void ADamagedSaveLoadsTheOneBefore()
        {
            var progress = new PlayerProgress(root);
            progress.Bank(Photo(BigFootActivity.Watering), Me);
            Assert.IsTrue(progress.Save());
            progress.Bank(Photo(BigFootActivity.Watering), Me);
            Assert.IsTrue(progress.Save());

            string path = Path.Combine(root, "player.save");
            File.WriteAllBytes(path, File.ReadAllBytes(path).Take(120).ToArray());
            progress = new PlayerProgress(root);
            Assert.AreEqual(SaveState.Backup, progress.State);
            Assert.AreEqual(1, progress.PhotosOf(Albums.GreenThumb).Count(one => one != null));
        }
    }
}
