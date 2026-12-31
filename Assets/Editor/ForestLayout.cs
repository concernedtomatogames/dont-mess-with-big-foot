using System;
using System.IO;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Where everything is in the forest, from ArtSource/Props/layout.json, which also shapes Ground.blend. North is +Z,
    /// east is +X, in meters. A Vector2 here is a place on the map: its y is Unity's z.
    /// </summary>
    [Serializable]
    public sealed class ForestLayout
    {
        const string File = "ArtSource/Props/layout.json";

        /// <summary>Half the size of the area players can walk in.</summary>
        public Vector2 half;

        /// <summary>How far the ground and the trees go on past that. Nobody can see further.</summary>
        public float outer;
        public Vector2 van;
        public Vector2 spawn;
        public Vector2 cabin;
        public Vector2 cabinHalf;
        public Vector2 lake;
        public Vector2 lakeHalf;
        public float waterLevel;
        public Mooring boat;

        /// <summary>Low and open ground between the path and the lake, so that whoever comes from the van sees the water.</summary>
        public Vector2 clearing;
        public float clearingRadius;

        /// <summary>From the van to the cabin door.</summary>
        public Vector2[] path;

        /// <summary>From the van out of the forest, to the south.</summary>
        public Vector2[] road;

        /// <summary>South of here, players turn around by themselves.</summary>
        public float turnBack;

        /// <summary>The limit in the east, from north to south.</summary>
        public Vector2[] river;
        public float riverHalf;

        /// <summary>Where the ground falls in the west, more or less, and where the mountain starts in the north.</summary>
        public float cliff;
        public float mountain;
        public float pitRadius;
        public float rampLength;
        public Pit[] pits;
        public Vector2[] rockGroups;
        public Landmark[] landmarks;

        [Serializable]
        public struct Pit
        {
            public Vector2 center;

            /// <summary>The direction of the way out.</summary>
            public Vector2 ramp;
        }

        /// <summary>Something big that players can name to say where they are. ForestBuilder makes each kind.</summary>
        [Serializable]
        public struct Landmark
        {
            public string kind;
            public Vector2 at;
        }

        [Serializable]
        public struct Mooring
        {
            public Vector2 at;

            /// <summary>Where the bow points, in degrees from north to east.</summary>
            public float turn;
        }

        public static ForestLayout Load() => JsonUtility.FromJson<ForestLayout>(System.IO.File.ReadAllText(File));

        /// <summary>0 in the middle of the lake and 1 on its shore.</summary>
        public float LakeShare(Vector2 at) => ((at - lake) / lakeHalf).magnitude;

        /// <summary>True on land, and not on the wet sand either.</summary>
        public bool IsDry(Vector2 at) => LakeShare(at) > 1.15f;

        /// <summary>To the middle of the path, the road or the river.</summary>
        public static float DistanceTo(Vector2[] line, Vector2 at)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 1; i < line.Length; i++)
            {
                Vector2 step = line[i] - line[i - 1];
                float share = Mathf.Clamp01(Vector2.Dot(at - line[i - 1], step) / step.sqrMagnitude);
                nearest = Mathf.Min(nearest, Vector2.Distance(at, line[i - 1] + step * share));
            }

            return nearest;
        }

        /// <summary>Dry and flat places a few steps from the water, on the three sides that don't look at the van.</summary>
        public Vector2[] Shores => new[]
        {
            lake + new Vector2(2f, lakeHalf.y + 6f), lake - new Vector2(lakeHalf.x + 5f, 0f), lake + new Vector2(lakeHalf.x + 5f, 3f),
        };

        /// <summary>True if something this wide fits here without blocking a place or a way.</summary>
        public bool IsFree(Vector2 at, float radius)
        {
            if (DistanceTo(path, at) < 2.2f + radius || DistanceTo(road, at) < 3.4f + radius
                || DistanceTo(river, at) < riverHalf + 1.5f + radius || LakeShare(at) < 1.12f + radius / 15f)
            {
                return false;
            }

            if (Vector2.Distance(at, clearing) < clearingRadius + radius)
            {
                return false;
            }

            Vector2 toCabin = at - cabin;
            if (Mathf.Abs(toCabin.x) < cabinHalf.x + 4.5f + radius && Mathf.Abs(toCabin.y) < cabinHalf.y + 4.5f + radius)
            {
                return false;
            }

            // When the van arrives it turns around on the west side, and a camera watches it from the east. See VanTrips.
            Vector2 toVan = at - van;
            if (toVan.x > -7.5f - radius && toVan.x < 14f + radius && toVan.y > -14f - radius && toVan.y < 5f + radius)
            {
                return false;
            }

            // Nothing may stop a player who turns around at the end of the forest.
            if (Vector2.Distance(at, van) < 9f + radius || (at.y > turnBack - 4f - radius && at.y < turnBack + 4f + radius))
            {
                return false;
            }

            foreach (Pit pit in pits)
            {
                if (Vector2.Distance(at, pit.center) < pitRadius + 1.5f + radius
                    || Vector2.Distance(at, pit.center + pit.ramp * rampLength) < 4.5f + radius)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
