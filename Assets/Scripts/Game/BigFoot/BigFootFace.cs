using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Bigfoot's face on every computer: mad while he chases, throws and stomps on photos, and his usual one the rest of the time. He also
    /// blinks. The expressions are shape keys, made by ArtSource/BigFoot/expressions.py.
    /// </summary>
    [RequireComponent(typeof(BigFoot))]
    public sealed class BigFootFace : MonoBehaviour
    {
        public const string MadName = "Mad";
        public const string BlinkName = "Blink";

        /// <summary>How long his eyes are gone, in seconds.</summary>
        public const float BlinkTime = 0.14f;

        /// <summary>He blinks once in each of these stretches of time, in seconds, at a moment that looks random.</summary>
        public const float BlinkEvery = 3.2f;

        // Seconds from one face to the other.
        const float ChangeTime = 0.15f;

        readonly List<(SkinnedMeshRenderer level, int mad, int blink)> levels = new();
        BigFoot self;
        bool isShown;

        /// <summary>0 with his usual face, 1 when he is as mad as he gets.</summary>
        public float Madness { get; private set; }

        public bool IsBlinking { get; private set; }

        public static bool IsMadWhen(BigFootState state) => state is BigFootState.Chase or BigFootState.Throw or BigFootState.Stomp
            or BigFootState.Argue;

        /// <summary>Only depends on the clock of the match, so everyone sees the same, also in their photos.</summary>
        public static bool BlinksAt(double time)
        {
            double turn = Math.Floor(time / BlinkEvery);
            // The golden ratio spreads the moments evenly, without a rhythm that anyone would notice.
            double share = turn * 0.6180339887 - Math.Floor(turn * 0.6180339887);
            double since = time - turn * BlinkEvery - share * (BlinkEvery - BlinkTime);
            return since >= 0.0 && since < BlinkTime;
        }

        void Awake()
        {
            self = GetComponent<BigFoot>();
            foreach (SkinnedMeshRenderer level in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int mad = level.sharedMesh.GetBlendShapeIndex(MadName);
                int blink = level.sharedMesh.GetBlendShapeIndex(BlinkName);
                if (mad >= 0 && blink >= 0)
                {
                    levels.Add((level, mad, blink));
                }
            }
        }

        void Update()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            float madness = Mathf.MoveTowards(Madness, IsMadWhen(self.State) ? 1f : 0f, Time.deltaTime / ChangeTime);
            Show(madness, self.State == BigFootState.Sleeping || BlinksAt(self.NetworkManager.ServerTime.Time));
        }

        void Show(float madness, bool blinks)
        {
            if (isShown && Mathf.Approximately(madness, Madness) && blinks == IsBlinking)
            {
                return;
            }

            isShown = true;
            Madness = madness;
            IsBlinking = blinks;
            foreach ((SkinnedMeshRenderer level, int mad, int blink) in levels)
            {
                level.SetBlendShapeWeight(mad, 100f * Mathf.SmoothStep(0f, 1f, madness));
                level.SetBlendShapeWeight(blink, blinks ? 100f : 0f);
            }
        }
    }
}
