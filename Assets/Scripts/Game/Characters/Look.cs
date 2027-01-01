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
        Painter,
        Rocker,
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

    /// <summary>What a photographer wears in front of their eyes, with any hat. Every character can wear every one.</summary>
    public enum Glasses : byte
    {
        None,
        Round,
        Aviators,
        Square,
        CatEye,
        Hearts,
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
        public Glasses Glasses;
        public Outfit Outfit;
        /// <summary>They go in a wheelchair instead of on foot, whoever they are.</summary>
        public bool InWheelchair;

        /// <summary>Somebody else's game could send anything.</summary>
        public bool IsValid => Enum.IsDefined(typeof(CharacterKind), Character) && Enum.IsDefined(typeof(Hat), Hat)
            && Enum.IsDefined(typeof(Glasses), Glasses) && Enum.IsDefined(typeof(Outfit), Outfit) && (Color == ColorOfPlace || Color < ClothesColor.All.Count);

        /// <param name="slot">The place in the group of whoever has this look.</param>
        public int ColorFor(int slot) => Color == ColorOfPlace ? Mathf.Max(slot, 0) % ClothesColor.All.Count : Color;

        public Look With(CharacterKind character)
        {
            Look look = this;
            look.Character = character;
            return look;
        }

        public Look With(Hat hat)
        {
            Look look = this;
            look.Hat = hat;
            return look;
        }

        public Look With(Glasses glasses)
        {
            Look look = this;
            look.Glasses = glasses;
            return look;
        }

        public Look With(Outfit outfit)
        {
            Look look = this;
            look.Outfit = outfit;
            return look;
        }

        public bool Equals(Look other) => Character == other.Character && Color == other.Color && Hat == other.Hat && Glasses == other.Glasses
            && Outfit == other.Outfit && InWheelchair == other.InWheelchair;

        public override bool Equals(object other) => other is Look look && Equals(look);

        public override int GetHashCode() => HashCode.Combine(Character, Color, Hat, Glasses, Outfit, InWheelchair);

        public override string ToString() => $"{Character}, {(Color == ColorOfPlace ? "color of their place" : ClothesColor.All[Color].Id)}, {Hat}, {Glasses}, {Outfit}"
            + (InWheelchair ? ", in a wheelchair" : "");
    }

    /// <summary>What the person at this computer has chosen in the studio.</summary>
    public static class Looks
    {
        public static Unlock ItemOf(CharacterKind character) => character switch
        {
            CharacterKind.Birdwatcher => Unlocks.Birdwatcher,
            CharacterKind.DiscoChampion => Unlocks.DiscoChampion,
            CharacterKind.Explorer => Unlocks.Explorer,
            CharacterKind.Painter => Unlocks.Painter,
            CharacterKind.Rocker => Unlocks.Rocker,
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

        public static Unlock ItemOf(Glasses glasses) => glasses switch
        {
            Glasses.Round => Unlocks.RoundGlasses,
            Glasses.Aviators => Unlocks.Aviators,
            Glasses.Square => Unlocks.SquareGlasses,
            Glasses.CatEye => Unlocks.CatEyeGlasses,
            Glasses.Hearts => Unlocks.HeartGlasses,
            _ => Unlocks.NoGlasses,
        };

        public static Unlock ItemOf(Outfit outfit) => outfit switch
        {
            Outfit.Gardener => Unlocks.Gardener,
            Outfit.Scarf => Unlocks.Scarf,
            _ => Unlocks.PlainOutfit,
        };

        /// <summary>The ones that a character came with. Until the player chooses, they still have them on.</summary>
        public static Glasses OwnGlasses(CharacterKind character) => character == CharacterKind.Birdwatcher ? Glasses.Round : Glasses.None;

        /// <summary>What the person at this computer would wear as somebody: what they have chosen, or what that character came with.</summary>
        public static Glasses GlassesAs(CharacterKind character) => LaunchOptions.Current.Has("glasses") || Progress.Player.HasChosenGlasses
            ? Asked<Glasses>("glasses", ItemOf, UnlockKind.Glasses)
            : OwnGlasses(character);

        /// <summary>
        /// For a playtest, "-character Explorer", "-color navy", "-hat Beanie", "-glasses Aviators", "-outfit Scarf" and "-wheelchair"
        /// choose instead.
        /// </summary>
        public static Look Chosen
        {
            get
            {
                var character = Asked<CharacterKind>("character", ItemOf, UnlockKind.Character);
                return new Look
                {
                    Character = character,
                    Hat = Asked<Hat>("hat", ItemOf, UnlockKind.Hat),
                    Glasses = GlassesAs(character),
                    Outfit = Asked<Outfit>("outfit", ItemOf, UnlockKind.Outfit),
                    Color = ClothesColor.PlaceOf(LaunchOptions.Current.Get("color", Progress.Player.Color)),
                    InWheelchair = LaunchOptions.Current.Has("wheelchair") || Progress.Player.InWheelchair,
                };
            }
        }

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
