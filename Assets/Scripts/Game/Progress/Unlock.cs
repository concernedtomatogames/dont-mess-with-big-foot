using System.Collections.Generic;

namespace DontMess
{
    public enum UnlockKind : byte
    {
        Camera,
        Outfit,
        CameraSkin,
        StunAnimation,
        Character,
        Hat,
        Glasses,
    }

    /// <summary>Something that a player can choose in the studio, once they have it.</summary>
    public sealed class Unlock
    {
        /// <summary>It goes in the save files, so it must never change.</summary>
        public readonly string Id;
        public readonly UnlockKind Kind;
        /// <summary>Everyone has it from the start. The first one of each kind is what they use until they choose.</summary>
        public readonly bool IsFree;
        /// <summary>Whoever gets this one has it too. Null if it comes alone.</summary>
        public readonly Unlock ComesWith;

        public Unlock(string id, UnlockKind kind, bool isFree = false, Unlock comesWith = null)
        {
            Id = id;
            Kind = kind;
            IsFree = isFree;
            ComesWith = comesWith;
        }

        public override string ToString() => Id;
    }

    /// <summary>Every camera and cosmetic of GDD.md.</summary>
    public static class Unlocks
    {
        public static readonly Unlock StandardCamera = new("camera-standard", UnlockKind.Camera, true);
        public static readonly Unlock SteadyCamera = new("camera-steady", UnlockKind.Camera);
        public static readonly Unlock ZoomCamera = new("camera-zoom", UnlockKind.Camera);
        public static readonly Unlock NightCamera = new("camera-night", UnlockKind.Camera);

        public static readonly Unlock PlainOutfit = new("outfit-plain", UnlockKind.Outfit, true);
        public static readonly Unlock Gardener = new("outfit-gardener", UnlockKind.Outfit);
        public static readonly Unlock Scarf = new("outfit-scarf", UnlockKind.Outfit, true);

        public static readonly Unlock NoHat = new("hat-none", UnlockKind.Hat, true);
        // It was an outfit when the first saves were made.
        public static readonly Unlock SimpleHat = new("outfit-simple-hat", UnlockKind.Hat);
        public static readonly Unlock StrawHat = new("hat-straw", UnlockKind.Hat, comesWith: Gardener);
        public static readonly Unlock Beanie = new("hat-beanie", UnlockKind.Hat, true);
        public static readonly Unlock BucketHat = new("hat-bucket", UnlockKind.Hat, true);

        public static readonly Unlock NoGlasses = new("glasses-none", UnlockKind.Glasses, true);
        public static readonly Unlock RoundGlasses = new("glasses-round", UnlockKind.Glasses, true);
        public static readonly Unlock Aviators = new("glasses-aviators", UnlockKind.Glasses, true);
        public static readonly Unlock SquareGlasses = new("glasses-square", UnlockKind.Glasses, true);
        public static readonly Unlock CatEyeGlasses = new("glasses-cat-eye", UnlockKind.Glasses, true);
        public static readonly Unlock HeartGlasses = new("glasses-hearts", UnlockKind.Glasses, true);

        // All of them are free for now. Later an album or an achievement will give the others: see 4.12 in TO-DO.md.
        public static readonly Unlock Adventurer = new("character-adventurer", UnlockKind.Character, true);
        public static readonly Unlock Birdwatcher = new("character-birdwatcher", UnlockKind.Character, true);
        public static readonly Unlock DiscoChampion = new("character-disco-champion", UnlockKind.Character, true);
        public static readonly Unlock Explorer = new("character-explorer", UnlockKind.Character, true);
        public static readonly Unlock Painter = new("character-painter", UnlockKind.Character, true);
        public static readonly Unlock Rocker = new("character-rocker", UnlockKind.Character, true);

        public static readonly Unlock PlainSkin = new("skin-plain", UnlockKind.CameraSkin, true);
        public static readonly Unlock YogurtSkin = new("skin-yogurt", UnlockKind.CameraSkin);
        public static readonly Unlock GoldenSkin = new("skin-golden", UnlockKind.CameraSkin);

        public static readonly Unlock PlainStun = new("stun-plain", UnlockKind.StunAnimation, true);

        // After the others, because C# fills these fields in order.
        public static readonly IReadOnlyList<Unlock> All = new[]
        {
            StandardCamera, SteadyCamera, ZoomCamera, NightCamera,
            PlainOutfit, Gardener, Scarf,
            NoHat, SimpleHat, StrawHat, Beanie, BucketHat,
            NoGlasses, RoundGlasses, Aviators, SquareGlasses, CatEyeGlasses, HeartGlasses,
            Adventurer, Birdwatcher, DiscoChampion, Explorer, Painter, Rocker,
            PlainSkin, YogurtSkin, GoldenSkin,
            PlainStun,
        };
    }
}
