using System;

namespace DontMess
{
    /// <summary>What a photographer wears over the clothes of their color. It changes nothing else.</summary>
    public enum Outfit : byte
    {
        Plain,
        Hat,
        Gardener,
    }

    public static class Outfits
    {
        /// <summary>What the player gets for an album.</summary>
        public static Unlock ItemOf(Outfit outfit) => outfit switch
        {
            Outfit.Hat => Unlocks.SimpleHat,
            Outfit.Gardener => Unlocks.Gardener,
            _ => Unlocks.PlainOutfit,
        };

        /// <summary>The one of the person at this computer. "-outfit Gardener" chooses one for a playtest.</summary>
        public static Outfit Chosen
        {
            get
            {
                if (Enum.TryParse(LaunchOptions.Current.Get("outfit"), true, out Outfit asked))
                {
                    return asked;
                }

                Unlock item = Progress.Player.Chosen(UnlockKind.Outfit);
                return Array.Find((Outfit[])Enum.GetValues(typeof(Outfit)), one => ItemOf(one) == item);
            }
        }
    }
}
