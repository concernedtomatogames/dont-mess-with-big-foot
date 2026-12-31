using System;
using System.Collections.Generic;

namespace DontMess
{
    public enum CameraKind : byte
    {
        Standard,
        Zoom,
        Steady,
        Night,
    }

    /// <summary>What each camera does better and worse than the standard one. The table is in GDD.md.</summary>
    public sealed class CameraModel
    {
        public readonly CameraKind Kind;
        /// <summary>What the player needs to have to choose it.</summary>
        public readonly Unlock Item;

        public float MaxZoom { get; private set; } = 3f;

        /// <summary>The shots of a full camera.</summary>
        public int Film { get; private set; } = 15;

        /// <summary>How far the flash lights well enough for a photo, in meters.</summary>
        public float FlashRange { get; private set; } = 11f;

        /// <summary>From how far Bigfoot notices the flash at night, in meters.</summary>
        public float FlashSeen { get; private set; } = Noises.FlashAtNight;

        /// <summary>How much of the shaking of the hands reaches the photo, and of what it costs. From 0 to 1.</summary>
        public float Shaking { get; private set; } = 1f;

        CameraModel(CameraKind kind, Unlock item)
        {
            Kind = kind;
            Item = item;
        }

        // In the order of CameraKind.
        public static readonly IReadOnlyList<CameraModel> All = new[]
        {
            new CameraModel(CameraKind.Standard, Unlocks.StandardCamera),
            new CameraModel(CameraKind.Zoom, Unlocks.ZoomCamera) { MaxZoom = 4.8f, Film = 10 },
            new CameraModel(CameraKind.Steady, Unlocks.SteadyCamera) { MaxZoom = 2f, Shaking = 0.4f },
            new CameraModel(CameraKind.Night, Unlocks.NightCamera) { Film = 12, FlashRange = 18f, FlashSeen = 80f },
        };

        public static CameraModel Of(CameraKind kind) => All[(int)kind];

        /// <summary>The one that the person at this computer takes to the forest. "-camera Zoom" chooses one for a playtest.</summary>
        public static CameraKind Chosen
        {
            get
            {
                if (Enum.TryParse(LaunchOptions.Current.Get("camera"), true, out CameraKind asked))
                {
                    return asked;
                }

                Unlock item = Progress.Player.Chosen(UnlockKind.Camera);
                foreach (CameraModel one in All)
                {
                    if (one.Item == item)
                    {
                        return one.Kind;
                    }
                }

                return CameraKind.Standard;
            }
        }
    }
}
