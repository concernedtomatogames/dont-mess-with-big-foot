using System;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>The people of GDD.md. All of them play the same.</summary>
    public enum CharacterKind : byte
    {
        Adventurer,
        Birdwatcher,
        DiscoChampion,
        Explorer,
    }

    /// <summary>What a photographer wears on their head. Every character can wear every one.</summary>
    public enum Hat : byte
    {
        None,
        Felt,
        Straw,
        Beanie,
        Bucket,
    }

    /// <summary>What a photographer wears over their own clothes. Every character can wear every one.</summary>
    public enum Outfit : byte
    {
        Plain,
        Gardener,
        Scarf,
    }

    /// <summary>Who somebody is in the game and what they wear. It changes nothing else.</summary>
    public struct Look : INetworkSerializeByMemcpy, IEquatable<Look>
    {
        /// <summary>They haven't chosen a color, so they get the one of their place in the group.</summary>
        public const byte ColorOfPlace = 255;

        public CharacterKind Character;
        /// <summary>A place in <see cref="ClothesColor.All"/>, or <see cref="ColorOfPlace"/>.</summary>
        public byte Color;
        public Hat Hat;
        public Outfit Outfit;

        /// <summary>Somebody else's game could send anything.</summary>
        public bool IsValid => Enum.IsDefined(typeof(CharacterKind), Character) && Enum.IsDefined(typeof(Hat), Hat)
            && Enum.IsDefined(typeof(Outfit), Outfit) && (Color == ColorOfPlace || Color < ClothesColor.All.Count);

        /// <param name="slot">The place in the group of whoever has this look.</param>
        public int ColorFor(int slot) => Color == ColorOfPlace ? Mathf.Max(slot, 0) % ClothesColor.All.Count : Color;

        public Look With(CharacterKind character) => new() { Character = character, Color = Color, Hat = Hat, Outfit = Outfit };

        public Look With(Hat hat) => new() { Character = Character, Color = Color, Hat = hat, Outfit = Outfit };

        public Look With(Outfit outfit) => new() { Character = Character, Color = Color, Hat = Hat, Outfit = outfit };

        public bool Equals(Look other) => Character == other.Character && Color == other.Color && Hat == other.Hat && Outfit == other.Outfit;

        public override bool Equals(object other) => other is Look look && Equals(look);

        public override int GetHashCode() => HashCode.Combine(Character, Color, Hat, Outfit);

        public override string ToString() => $"{Character}, {(Color == ColorOfPlace ? "color of their place" : ClothesColor.All[Color].Id)}, {Hat}, {Outfit}";
    }

    /// <summary>What the person at this computer has chosen in the studio.</summary>
    public static class Looks
    {
        public static Unlock ItemOf(CharacterKind character) => character switch
        {
            CharacterKind.Birdwatcher => Unlocks.Birdwatcher,
            CharacterKind.DiscoChampion => Unlocks.DiscoChampion,
            CharacterKind.Explorer => Unlocks.Explorer,
            _ => Unlocks.Adventurer,
        };

        public static Unlock ItemOf(Hat hat) => hat switch
        {
            Hat.Felt => Unlocks.SimpleHat,
            Hat.Straw => Unlocks.StrawHat,
            Hat.Beanie => Unlocks.Beanie,
            Hat.Bucket => Unlocks.BucketHat,
            _ => Unlocks.NoHat,
        };

        public static Unlock ItemOf(Outfit outfit) => outfit switch
        {
            Outfit.Gardener => Unlocks.Gardener,
            Outfit.Scarf => Unlocks.Scarf,
            _ => Unlocks.PlainOutfit,
        };

        /// <summary>
        /// For a playtest, "-character Explorer", "-color navy", "-hat Beanie" and "-outfit Scarf" choose instead.
        /// </summary>
        public static Look Chosen => new()
        {
            Character = Asked<CharacterKind>("character", ItemOf, UnlockKind.Character),
            Hat = Asked<Hat>("hat", ItemOf, UnlockKind.Hat),
            Outfit = Asked<Outfit>("outfit", ItemOf, UnlockKind.Outfit),
            Color = ClothesColor.PlaceOf(LaunchOptions.Current.Get("color", Progress.Player.Color)),
        };

        static T Asked<T>(string option, Func<T, Unlock> itemOf, UnlockKind kind) where T : struct, Enum
        {
            if (Enum.TryParse(LaunchOptions.Current.Get(option), true, out T asked))
            {
                return asked;
            }

            Unlock item = Progress.Player.Chosen(kind);
            return Array.Find((T[])Enum.GetValues(typeof(T)), one => itemOf(one) == item);
        }
    }
}
