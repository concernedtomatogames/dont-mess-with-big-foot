using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>What a face shows, each from 0 to 1. The model itself has its mouth open and its eyes wide.</summary>
    public struct Expression
    {
        public float Fear;
        /// <summary>A little is the usual face. A lot is somebody who has had enough.</summary>
        public float Calm;
        public float MouthClosed;
        public float LeftEyeClosed;
        public float RightEyeClosed;
    }

    /// <summary>Moves the shape keys that every human character has, in all their levels of detail.</summary>
    public sealed class FigureFace
    {
        public const string FearName = "Fear";
        public const string CalmName = "Calm";
        public const string MouthClosedName = "MouthClosed";
        public static readonly IReadOnlyList<string> BlinkNames = new[] { "Blink_L", "Blink_R" };

        /// <summary>How calm they look when nothing happens. Whole, the eyelids are so heavy that they look asleep.</summary>
        public const float UsualCalm = 0.25f;

        readonly List<(SkinnedMeshRenderer Body, int[] Keys)> levels = new();
        Expression shown;
        bool isShown;

        public FigureFace(IEnumerable<SkinnedMeshRenderer> bodies)
        {
            foreach (SkinnedMeshRenderer body in bodies)
            {
                Mesh mesh = body.sharedMesh;
                levels.Add((body, new[]
                {
                    mesh.GetBlendShapeIndex(FearName), mesh.GetBlendShapeIndex(CalmName), mesh.GetBlendShapeIndex(MouthClosedName),
                    mesh.GetBlendShapeIndex(BlinkNames[0]), mesh.GetBlendShapeIndex(BlinkNames[1]),
                }));
            }
        }

        public void Show(Expression wanted)
        {
            if (isShown && wanted.Equals(shown))
            {
                return;
            }

            isShown = true;
            shown = wanted;
            // The eyelids of both would add up.
            float calm = wanted.Calm * (1f - Mathf.Max(wanted.LeftEyeClosed, wanted.RightEyeClosed));
            foreach ((SkinnedMeshRenderer body, int[] keys) in levels)
            {
                body.SetBlendShapeWeight(keys[0], 100f * wanted.Fear);
                body.SetBlendShapeWeight(keys[1], 100f * calm);
                body.SetBlendShapeWeight(keys[2], 100f * wanted.MouthClosed);
                body.SetBlendShapeWeight(keys[3], 100f * wanted.LeftEyeClosed);
                body.SetBlendShapeWeight(keys[4], 100f * wanted.RightEyeClosed);
            }
        }
    }
}
