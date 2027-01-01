using System;
using System.Collections.Generic;
using System.IO;

namespace DontMess
{
    /// <summary>A photo on the studio's wall, as it is saved. Its image is in a file of its own.</summary>
    [Serializable]
    public sealed class WallPhoto
    {
        public string key;
        public int points;
        public int stars;
        /// <summary>Its name and not its number, so the list of activities can change its order.</summary>
        public string activity;
        /// <summary>The name of who took it. Before they had names it was their place in the group, from 0.</summary>
        public string photographer;
        /// <summary>Of the image, to notice damage.</summary>
        public string checksum;
    }

    /// <summary>What is saved for the group.</summary>
    [Serializable]
    public sealed class GroupData
    {
        /// <summary>How many levels they can play, from the first one.</summary>
        public int levels = 1;
        /// <summary>From the most points to the fewest.</summary>
        public List<WallPhoto> wall = new();
        /// <summary>The photos that this save took off the wall. The backup still shows them, so their images stay one save more.</summary>
        public List<string> dropped = new();
    }

    /// <summary>
    /// The levels and the photo wall of the group. Only the host's computer has them. Nothing goes to the disk until
    /// <see cref="Save"/>.
    /// </summary>
    public sealed class GroupProgress
    {
        /// <summary>How many levels GDD.md has.</summary>
        public const int LevelCount = 5;
        /// <summary>How many photos fit on the wall.</summary>
        public const int WallSize = 12;

        // Nothing to upgrade yet. See SaveFile.
        static readonly Func<string, string>[] Upgrades = { };

        readonly SavedData<GroupData> file;
        readonly string pictures;
        readonly Dictionary<string, byte[]> notSaved = new();
        List<string> unused;

        /// <param name="folder">The game uses <see cref="ProgressFolder.Default"/>.</param>
        public GroupProgress(string folder)
        {
            pictures = Path.Combine(folder, "wall");
            file = new SavedData<GroupData>(folder, "group.save", Upgrades);
            StartNextSave();
        }

        public SaveState State => file.State;

        /// <summary>The levels from 1 to this one can be played.</summary>
        public int Levels => Math.Clamp(file.Data.levels, 1, LevelCount);

        /// <summary>From the most points to the fewest.</summary>
        public IReadOnlyList<WallPhoto> Wall => file.Data.wall;

        /// <param name="level">From 1.</param>
        /// <returns>True if it unlocked the next one.</returns>
        public bool FinishLevel(int level)
        {
            if (level != Levels || level >= LevelCount)
            {
                return false;
            }

            file.Data.levels = level + 1;
            return true;
        }

        /// <summary>Puts a photo on the wall, if it is good enough. If the wall is full, the worst one leaves.</summary>
        /// <returns>True if it is on the wall now and wasn't before.</returns>
        public bool Hang(in BankedPhoto photo, string photographer, byte[] jpg)
        {
            List<WallPhoto> wall = file.Data.wall;
            string key = photo.Key;
            int points = photo.Points;
            if (!photo.ShowsBigFoot || jpg == null || jpg.Length == 0 || wall.Exists(one => one.key == key)
                || (wall.Count >= WallSize && points <= wall[wall.Count - 1].points))
            {
                return false;
            }

            int place = wall.FindIndex(one => one.points < points);
            wall.Insert(place < 0 ? wall.Count : place, new WallPhoto
            {
                key = key,
                points = points,
                stars = photo.Stars,
                activity = photo.Activity.ToString(),
                photographer = photographer,
                checksum = SaveFile.Checksum(jpg),
            });
            notSaved[key] = jpg;
            while (wall.Count > WallSize)
            {
                string worst = wall[wall.Count - 1].key;
                wall.RemoveAt(wall.Count - 1);
                if (!notSaved.Remove(worst))
                {
                    file.Data.dropped.Add(worst);
                }
            }

            return true;
        }

        /// <summary>The JPG file of a photo of the wall, or null if it is missing or damaged.</summary>
        public byte[] PictureOf(WallPhoto photo)
        {
            if (notSaved.TryGetValue(photo.key, out byte[] jpg))
            {
                return jpg;
            }

            try
            {
                string path = PathOf(photo.key);
                jpg = File.Exists(path) ? File.ReadAllBytes(path) : null;
                return jpg != null && SaveFile.Checksum(jpg) == photo.checksum ? jpg : null;
            }
            catch (Exception problem) when (SaveFile.IsFromDisk(problem))
            {
                return null;
            }
        }

        /// <summary>Returns false if it could not save. It can be tried again.</summary>
        public bool Save()
        {
            if (!file.CanSave)
            {
                return false;
            }

            try
            {
                // The images go first, so the save never talks about one that isn't there.
                Directory.CreateDirectory(pictures);
                foreach (KeyValuePair<string, byte[]> one in notSaved)
                {
                    File.WriteAllBytes(PathOf(one.Key), one.Value);
                }

                if (!file.Save())
                {
                    return false;
                }
            }
            catch (Exception problem) when (SaveFile.IsFromDisk(problem))
            {
                return false;
            }

            notSaved.Clear();
            foreach (string key in unused)
            {
                try
                {
                    File.Delete(PathOf(key));
                }
                catch (Exception problem) when (SaveFile.IsFromDisk(problem))
                {
                    // An image too many does no harm.
                }
            }

            StartNextSave();
            return true;
        }

        void StartNextSave()
        {
            unused = new List<string>(file.Data.dropped);
            file.Data.dropped.Clear();
        }

        string PathOf(string key) => Path.Combine(pictures, key + ".jpg");
    }
}
