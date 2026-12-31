using System;

namespace DontMess
{
    /// <summary>What the albums and the wall need to know about a photo that reached the van.</summary>
    public struct BankedPhoto
    {
        /// <summary>A number that is different in every match, because the photos of each match start again from one.</summary>
        public ulong Match;
        /// <summary>The one of <see cref="PhotoInfo"/>.</summary>
        public ulong Id;
        /// <summary>Who took it, whoever delivered it.</summary>
        public ulong Author;
        public BigFootActivity Activity;
        public bool ShowsBigFoot;
        public bool Bullseye;
        /// <summary>It was taken at night.</summary>
        public bool Night;
        public int Points;
        public int Stars;

        /// <summary>Different for every photo ever taken.</summary>
        public string Key => $"{Match:x16}-{Id:x16}";
    }

    /// <summary>A photo in the player's albums, as it is saved.</summary>
    [Serializable]
    public sealed class AlbumPhoto
    {
        public string key;
        /// <summary>Its name and not its number, so the list of activities can change its order.</summary>
        public string activity;
        public bool bullseye;
        public bool night;
        public int points;
        public int stars;

        public static AlbumPhoto Of(in BankedPhoto photo) => new()
        {
            key = photo.Key,
            activity = photo.Activity.ToString(),
            bullseye = photo.Bullseye,
            night = photo.Night,
            points = photo.Points,
            stars = photo.Stars,
        };
    }
}
