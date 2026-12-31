using System;
using System.Collections.Generic;

namespace DontMess
{
    /// <summary>One place of an album, and what a photo needs to go there.</summary>
    public readonly struct AlbumPlace
    {
        /// <summary>Null if he can be doing anything.</summary>
        public readonly BigFootActivity? Activity;
        public readonly bool Bullseye;
        public readonly bool Night;

        public AlbumPlace(BigFootActivity? activity, bool bullseye = false, bool night = false)
        {
            Activity = activity;
            Bullseye = bullseye;
            Night = night;
        }

        public bool Takes(BigFootActivity activity, bool bullseye, bool night) =>
            (Activity == null || Album.Kind(Activity.Value) == Album.Kind(activity)) && (bullseye || !Bullseye) && (night || !Night);
    }

    /// <summary>A set of photos to collect, and what the player gets for all of them. The seven are in <see cref="Albums"/>.</summary>
    public sealed class Album
    {
        public readonly string Id;
        public readonly Unlock Reward;
        /// <summary>He must be doing something else in each photo.</summary>
        public readonly bool AllDifferent;

        readonly AlbumPlace[] places;

        /// <param name="places">
        /// The most difficult ones first: each photo takes the first free place where it fits, so a bullseye must not waste its
        /// chance in a place for any photo.
        /// </param>
        public Album(string id, Unlock reward, bool allDifferent, params AlbumPlace[] places)
        {
            Id = id;
            Reward = reward;
            AllDifferent = allDifferent;
            this.places = places;
        }

        public IReadOnlyList<AlbumPlace> Places => places;

        /// <summary>
        /// Puts the photos in their places, from the first taken to the last. Returns one for each place, and null where the
        /// photo is missing.
        /// </summary>
        public AlbumPhoto[] Fill(IReadOnlyList<AlbumPhoto> photos)
        {
            var filled = new AlbumPhoto[places.Length];
            var seen = new HashSet<BigFootActivity>();
            foreach (AlbumPhoto photo in photos)
            {
                if (!Enum.TryParse(photo.activity, out BigFootActivity activity) || (AllDifferent && seen.Contains(Kind(activity))))
                {
                    continue;
                }

                for (int i = 0; i < places.Length; i++)
                {
                    if (filled[i] == null && places[i].Takes(activity, photo.bullseye, photo.night))
                    {
                        filled[i] = photo;
                        seen.Add(Kind(activity));
                        break;
                    }
                }
            }

            return filled;
        }

        /// <summary>
        /// Walking or standing, and running or chasing, are one line each in the activity points of GDD.md, and look the same in
        /// a photo. For the albums each pair is the same activity.
        /// </summary>
        public static BigFootActivity Kind(BigFootActivity activity) => activity switch
        {
            BigFootActivity.Standing => BigFootActivity.Walking,
            BigFootActivity.Chasing => BigFootActivity.Running,
            _ => activity,
        };
    }

    /// <summary>The seven albums of GDD.md, from easy to difficult.</summary>
    public static class Albums
    {
        public static readonly Album MorningJog = new("morning-jog", Unlocks.SimpleHat, false,
            new AlbumPlace(BigFootActivity.Running), new AlbumPlace(BigFootActivity.Running), new AlbumPlace(BigFootActivity.Running));

        public static readonly Album GreenThumb = new("green-thumb", Unlocks.Gardener, false,
            new AlbumPlace(BigFootActivity.Watering), new AlbumPlace(BigFootActivity.Watering), new AlbumPlace(BigFootActivity.Watering));

        public static readonly Album SplashZone = new("splash-zone", Unlocks.YogurtSkin, false,
            new AlbumPlace(BigFootActivity.Celebrating), new AlbumPlace(BigFootActivity.Celebrating), new AlbumPlace(BigFootActivity.Celebrating));

        public static readonly Album BestFriends = new("best-friends", Unlocks.SteadyCamera, false,
            new AlbumPlace(BigFootActivity.PettingDog, bullseye: true),
            new AlbumPlace(BigFootActivity.PettingDog), new AlbumPlace(BigFootActivity.PettingDog));

        public static readonly Album CouchPotato = new("couch-potato", Unlocks.ZoomCamera, false,
            new AlbumPlace(BigFootActivity.WatchingTv, night: true),
            new AlbumPlace(BigFootActivity.WatchingTv), new AlbumPlace(BigFootActivity.WatchingTv), new AlbumPlace(BigFootActivity.WatchingTv));

        public static readonly Album NightShift = new("night-shift", Unlocks.NightCamera, true,
            new AlbumPlace(null, night: true), new AlbumPlace(null, night: true),
            new AlbumPlace(null, night: true), new AlbumPlace(null, night: true));

        public static readonly Album SecretLife = new("secret-life", Unlocks.GoldenSkin, false,
            new AlbumPlace(BigFootActivity.Dancing), new AlbumPlace(BigFootActivity.Sleeping), new AlbumPlace(BigFootActivity.MakingYogurt),
            new AlbumPlace(BigFootActivity.PettingDog), new AlbumPlace(BigFootActivity.InPit));

        // After the others, because C# fills these fields in order.
        public static readonly IReadOnlyList<Album> All = new[]
        {
            MorningJog, GreenThumb, SplashZone, BestFriends, CouchPotato, NightShift, SecretLife,
        };
    }
}
