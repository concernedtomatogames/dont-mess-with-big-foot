using System.Collections.Generic;

namespace DontMess
{
    public enum UnlockKind : byte
    {
        Camera,
        Outfit,
        CameraSkin,
        StunAnimation,
    }

    /// <summary>Something that a player can choose in the studio, once they have it.</summary>
    public sealed class Unlock
    {
        /// <summary>It goes in the save files, so it must never change.</summary>
        public readonly string Id;
        public readonly UnlockKind Kind;
        /// <summary>Everyone has it from the start. There is one of each kind.</summary>
        public readonly bool IsFree;

        public Unlock(string id, UnlockKind kind, bool isFree = false)
        {
            Id = id;
            Kind = kind;
            IsFree = isFree;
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
        public static readonly Unlock SimpleHat = new("outfit-simple-hat", UnlockKind.Outfit);
        public static readonly Unlock Gardener = new("outfit-gardener", UnlockKind.Outfit);

        public static readonly Unlock PlainSkin = new("skin-plain", UnlockKind.CameraSkin, true);
        public static readonly Unlock YogurtSkin = new("skin-yogurt", UnlockKind.CameraSkin);
        public static readonly Unlock GoldenSkin = new("skin-golden", UnlockKind.CameraSkin);

        public static readonly Unlock PlainStun = new("stun-plain", UnlockKind.StunAnimation, true);

        // After the others, because C# fills these fields in order.
        public static readonly IReadOnlyList<Unlock> All = new[]
        {
            StandardCamera, SteadyCamera, ZoomCamera, NightCamera,
            PlainOutfit, SimpleHat, Gardener,
            PlainSkin, YogurtSkin, GoldenSkin,
            PlainStun,
        };
    }
}
