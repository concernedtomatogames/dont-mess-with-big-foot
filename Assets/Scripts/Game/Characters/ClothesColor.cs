using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// A color for the clothes of a character: the sweater, the vest, the jacket or the anorak. None is the brown or the orange of
    /// Bigfoot, nor the pink that always means yogurt. They are in palette.md.
    /// </summary>
    public sealed class ClothesColor
    {
        /// <summary>It goes in the save files, so it must never change.</summary>
        public readonly string Id;
        public readonly Color Value;

        ClothesColor(string id, int hex)
        {
            Id = id;
            Value = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        }

        /// <summary>The first six are for whoever hasn't chosen, one for each place in the group, so that nobody looks like somebody else.</summary>
        public static readonly IReadOnlyList<ClothesColor> All = new ClothesColor[]
        {
            new("teal", 0x2E8078), new("yellow", 0xEDC23B), new("blue", 0x456BBF), new("red", 0xBF4538), new("purple", 0x8C5CA8), new("cream", 0xEDE8D6),
            new("green", 0x5B9A3C), new("sky", 0x62B6DC), new("navy", 0x2B3A67), new("burgundy", 0x7A2438), new("olive", 0x8A8B3A), new("charcoal", 0x43484F),
        };

        /// <summary>Of the color with this id, or <see cref="Look.ColorOfPlace"/> if there is none.</summary>
        public static byte PlaceOf(string id)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return (byte)i;
                }
            }

            return Look.ColorOfPlace;
        }
    }
}
