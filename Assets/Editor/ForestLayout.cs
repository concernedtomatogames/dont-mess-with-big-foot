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

        /// <summary>How far the ground and the trees go on past that.</summary>
        public float edgeWidth;
        public float roadY;
        public Vector2 van;
        public Vector2 spawn;
        public Vector2 cabin;
        public Vector2 cabinHalf;
        public Vector2 lake;
        public Vector2 lakeHalf;
        public float waterLevel;
        public Mooring boat;

        /// <summary>From the van to the cabin door.</summary>
        public Vector2[] path;
        public float pitRadius;
        public float rampLength;
        public Pit[] pits;
        public Vector2[] rockGroups;

        [Serializable]
        public struct Pit
        {
            public Vector2 center;

            /// <summary>The direction of the way out.</summary>
            public Vector2 ramp;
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

        public float DistanceToPath(Vector2 at)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 1; i < path.Length; i++)
            {
                Vector2 step = path[i] - path[i - 1];
                float share = Mathf.Clamp01(Vector2.Dot(at - path[i - 1], step) / step.sqrMagnitude);
                nearest = Mathf.Min(nearest, Vector2.Distance(at, path[i - 1] + step * share));
            }

            return nearest;
        }

        /// <summary>True if something this wide fits here without blocking a place or a way.</summary>
        public bool IsFree(Vector2 at, float radius)
        {
            if (DistanceToPath(at) < 2.2f + radius || LakeShare(at) < 1.12f + radius / 15f)
            {
                return false;
            }

            Vector2 toCabin = at - cabin;
            if (Mathf.Abs(toCabin.x) < cabinHalf.x + 4.5f + radius && Mathf.Abs(toCabin.y) < cabinHalf.y + 4.5f + radius)
            {
                return false;
            }

            if (Vector2.Distance(at, van) < 9f + radius || Mathf.Abs(at.y - roadY) < 3f + radius)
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
