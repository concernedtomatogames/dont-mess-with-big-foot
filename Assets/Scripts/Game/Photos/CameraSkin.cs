using System;
using UnityEngine;

namespace DontMess
{
    /// <summary>What a camera looks like. It changes nothing else.</summary>
    public enum CameraSkin : byte
    {
        Plain,
        Yogurt,
        Golden,
    }

    public static class CameraSkins
    {
        static readonly Color DarkGold = new(0.42f, 0.24f, 0.04f);
        static readonly Color LightGold = new(1f, 0.80f, 0.27f);

        /// <summary>What the player gets for an album.</summary>
        public static Unlock ItemOf(CameraSkin skin) => skin switch
        {
            CameraSkin.Yogurt => Unlocks.YogurtSkin,
            CameraSkin.Golden => Unlocks.GoldenSkin,
            _ => Unlocks.PlainSkin,
        };

        /// <summary>The one of the person at this computer. "-skin Golden" chooses one for a playtest.</summary>
        public static CameraSkin Chosen
        {
            get
            {
                if (Enum.TryParse(LaunchOptions.Current.Get("skin"), true, out CameraSkin asked))
                {
                    return asked;
                }

                Unlock item = Progress.Player.Chosen(UnlockKind.CameraSkin);
                return Array.Find((CameraSkin[])Enum.GetValues(typeof(CameraSkin)), one => ItemOf(one) == item);
            }
        }

        /// <summary>The dark parts stay darker than the light ones, or the camera would be a lump of gold.</summary>
        public static Color Gild(Color part) => Color.Lerp(DarkGold, LightGold, Mathf.Sqrt(Mathf.Clamp01(part.grayscale)));
    }
}
