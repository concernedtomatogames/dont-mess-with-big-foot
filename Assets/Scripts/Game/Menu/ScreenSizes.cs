using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DontMess
{
    /// <summary>Which sizes the image can have, in fullscreen and in a window.</summary>
    public static class ScreenSizes
    {
        // The interface is hard to read with less.
        const int MinHeight = 720;

        /// <summary>The one of the screen.</summary>
        public static Vector2Int Native => new(Display.main.systemWidth, Display.main.systemHeight);

        /// <summary>What the player can choose, from small to big.</summary>
        /// <param name="known">The ones that the screen says it has. It repeats them for each refresh rate.</param>
        /// <param name="now">It is always there, also if it is a strange one.</param>
        public static List<Vector2Int> Options(IEnumerable<Vector2Int> known, Vector2Int native, Vector2Int now, bool fullscreen) =>
            known.Append(native)
                .Where(one => one.y >= MinHeight && Fit(one, native, fullscreen) == one)
                .Append(now)
                .Distinct()
                .OrderBy(one => one.x)
                .ThenBy(one => one.y)
                .ToList();

        /// <summary>The size that the player wants, if the screen has room for it.</summary>
        /// <param name="wanted">Zero for the one of the screen.</param>
        public static Vector2Int Fit(Vector2Int wanted, Vector2Int native, bool fullscreen)
        {
            if (wanted == Vector2Int.zero || wanted.x > native.x || wanted.y > native.y)
            {
                wanted = native;
            }

            // The borders of a window need some room too.
            bool fits = fullscreen || (wanted.x < native.x && wanted.y < native.y);
            return fits ? wanted : native * 3 / 4;
        }
    }
}
