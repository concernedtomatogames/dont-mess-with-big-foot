using System;
using System.Collections.Generic;

namespace DontMess
{
    /// <summary>What a photo did for one album.</summary>
    public readonly struct AlbumNews
    {
        public readonly Album Album;
        /// <summary>It was the last one that the album needed.</summary>
        public readonly bool Completed;

        public AlbumNews(Album album, bool completed)
        {
            Album = album;
            Completed = completed;
        }

        /// <summary>What the player has just got, or null.</summary>
        public Unlock Unlocked => Completed ? Album.Reward : null;
    }

    /// <summary>What is saved for the person at this computer.</summary>
    [Serializable]
    public sealed class PlayerData
    {
        /// <summary>From the first to the last. The albums are filled again from them each time.</summary>
        public List<AlbumPhoto> photos = new();
        public List<string> unlocked = new();
        public string camera = "";
        public string outfit = "";
        public string cameraSkin = "";
        public string stunAnimation = "";
        public string character = "";
        public string hat = "";
        /// <summary>Nothing is what their character came with, which for most of them is none.</summary>
        public string glasses = "";
        /// <summary>Of their clothes, by its id. Nothing is the one of their place in the group.</summary>
        public string color = "";
        public bool wheelchair;
        /// <summary>What they have written. Nothing is their name on Steam.</summary>
        public string name = "";
        /// <summary>The names of the distractions in each slot, or nothing before they pack for the first time.</summary>
        public List<string> bag = new();
        /// <summary>The handwritten notes of the first match. They never come back.</summary>
        public bool sawNotes;
    }

    /// <summary>
    /// The albums, cameras and cosmetics of the person at this computer. They keep them with any group. Nothing goes to the disk
    /// until <see cref="Save"/>.
    /// </summary>
    public sealed class PlayerProgress
    {
        // Nothing to upgrade yet. See SaveFile.
        static readonly Func<string, string>[] Upgrades = { };

        readonly SavedData<PlayerData> file;

        /// <param name="folder">The game uses <see cref="ProgressFolder.Default"/>.</param>
        public PlayerProgress(string folder)
        {
            file = new SavedData<PlayerData>(folder, "player.save", Upgrades);
            if (file.Data.outfit == Unlocks.SimpleHat.Id)
            {
                // From when a hat was a whole outfit.
                file.Data.hat = file.Data.outfit;
                file.Data.outfit = "";
            }
        }

        public SaveState State => file.State;

        /// <summary>Returns false if it could not save.</summary>
        public bool Save() => file.Save();

        /// <summary>
        /// Looks at a photo that reached the van. It counts only for who took it, whoever delivered it, and only once.
        /// </summary>
        /// <param name="me">The author's number of the person at this computer.</param>
        /// <returns>The albums where the photo is new. Empty if it changed nothing.</returns>
        public List<AlbumNews> Bank(in BankedPhoto photo, ulong me)
        {
            var news = new List<AlbumNews>();
            string key = photo.Key;
            if (photo.Author != me || !photo.ShowsBigFoot || file.Data.photos.Exists(one => one.key == key))
            {
                return news;
            }

            AlbumPhoto added = AlbumPhoto.Of(photo);
            var photos = new List<AlbumPhoto>(file.Data.photos) { added };
            foreach (Album album in Albums.All)
            {
                AlbumPhoto[] filled = album.Fill(photos);
                if (Array.IndexOf(filled, added) < 0)
                {
                    continue;
                }

                bool completed = Array.IndexOf(filled, null) < 0;
                if (completed && !Has(album.Reward))
                {
                    file.Data.unlocked.Add(album.Reward.Id);
                }

                news.Add(new AlbumNews(album, completed));
            }

            if (news.Count > 0)
            {
                file.Data.photos.Add(added);
            }

            return news;
        }

        /// <summary>One photo for each place of the album, and null where it is missing.</summary>
        public AlbumPhoto[] PhotosOf(Album album) => album.Fill(file.Data.photos);

        public bool IsComplete(Album album) => Array.IndexOf(PhotosOf(album), null) < 0;

        public bool Has(Unlock item) => item.IsFree || file.Data.unlocked.Contains(item.Id) || (item.ComesWith != null && Has(item.ComesWith));

        /// <summary>They have been on the page where the characters are, and know that there is more than one.</summary>
        public bool HasChosenCharacter => file.Data.character.Length > 0;

        /// <summary>Until then they have the ones of their character. Choosing none is choosing too.</summary>
        public bool HasChosenGlasses => file.Data.glasses.Length > 0;

        /// <summary>The id of a <see cref="ClothesColor"/>, or nothing.</summary>
        public string Color
        {
            get => file.Data.color;
            set => file.Data.color = value;
        }

        public bool InWheelchair
        {
            get => file.Data.wheelchair;
            set => file.Data.wheelchair = value;
        }

        /// <summary>They have played with the notes that explain the rules.</summary>
        public bool SawNotes
        {
            get => file.Data.sawNotes;
            set => file.Data.sawNotes = value;
        }

        /// <summary>What they want to be called, or nothing. See <see cref="PlayerName"/>.</summary>
        public string Name
        {
            get => file.Data.name;
            set => file.Data.name = PlayerName.Clean(value);
        }

        /// <summary>Returns false if the player doesn't have it.</summary>
        public bool Choose(Unlock item)
        {
            if (!Has(item))
            {
                return false;
            }

            ChosenId(item.Kind) = item.Id;
            return true;
        }

        /// <summary>What the player uses now. Until they choose, the one that everyone has.</summary>
        public Unlock Chosen(UnlockKind kind)
        {
            string id = ChosenId(kind);
            Unlock free = null;
            foreach (Unlock item in Unlocks.All)
            {
                if (item.Kind != kind)
                {
                    continue;
                }

                if (item.Id == id && Has(item))
                {
                    return item;
                }

                if (item.IsFree)
                {
                    free ??= item;
                }
            }

            return free;
        }

        /// <summary>
        /// The distractions that they take to the forest. Not full if they have never packed, or if the file has something strange.
        /// </summary>
        public DistractionSet Bag
        {
            get
            {
                var bag = new DistractionSet();
                for (int slot = 0; slot < DistractionSet.Slots && slot < file.Data.bag.Count; slot++)
                {
                    bag[slot] = Enum.TryParse(file.Data.bag[slot], out DistractionKind kind) ? kind : DistractionKind.None;
                }

                return bag;
            }
        }

        /// <summary>The same thing can be there more than once.</summary>
        public void Pack(DistractionSet bag)
        {
            file.Data.bag.Clear();
            for (int slot = 0; slot < DistractionSet.Slots; slot++)
            {
                file.Data.bag.Add(bag[slot].ToString());
            }
        }

        ref string ChosenId(UnlockKind kind)
        {
            switch (kind)
            {
                case UnlockKind.Camera:
                    return ref file.Data.camera;
                case UnlockKind.Outfit:
                    return ref file.Data.outfit;
                case UnlockKind.CameraSkin:
                    return ref file.Data.cameraSkin;
                case UnlockKind.StunAnimation:
                    return ref file.Data.stunAnimation;
                case UnlockKind.Character:
                    return ref file.Data.character;
                case UnlockKind.Hat:
                    return ref file.Data.hat;
                case UnlockKind.Glasses:
                    return ref file.Data.glasses;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }
}
