using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The face of a photographer, for the others: scared while Bigfoot is after them or they fly covered in yogurt, and calm
    /// the rest of the time. They also blink. The expressions are the shape keys of every human character.
    /// </summary>
    [RequireComponent(typeof(Photographer), typeof(PhotographerStun))]
    public sealed class PhotographerFace : NetworkBehaviour
    {
        public const string FearName = "Fear";
        public const string CalmName = "Calm";
        public const string MouthClosedName = "MouthClosed";
        public static readonly IReadOnlyList<string> BlinkNames = new[] { "Blink_L", "Blink_R" };

        // Seconds from one face to the other.
        const float ChangeTime = 0.2f;
        // Whole, the eyelids are so heavy that they look asleep.
        const float Calmness = 0.25f;
        // So they don't all blink at once, nor at the same time as Bigfoot.
        const float BlinkShift = 0.77f;

        readonly List<Level> levels = new();
        Photographer self;
        PhotographerStun stun;
        bool isShown;

        /// <summary>From 0, calm, to 1.</summary>
        public float Fear { get; private set; }

        public bool IsBlinking { get; private set; }

        public static bool IsScaredWhen(BigFootState hisState, bool isAfterThem, bool isStunned) =>
            isStunned || (isAfterThem && BigFootFace.IsMadWhen(hisState));

        void Awake()
        {
            self = GetComponent<Photographer>();
            stun = GetComponent<PhotographerStun>();
            foreach (SkinnedMeshRenderer body in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (body.sharedMesh.GetBlendShapeIndex(FearName) >= 0)
                {
                    levels.Add(new Level(body));
                }
            }
        }

        void Update()
        {
            // Everything here is already the same for everyone, so the faces are too.
            if (!IsSpawned)
            {
                return;
            }

            BigFoot him = BigFoot.Current;
            bool scared = IsScaredWhen(him != null ? him.State : BigFootState.Wander, him != null && him.Target == self, stun.IsStunned);
            float fear = Mathf.MoveTowards(Fear, scared ? 1f : 0f, Time.deltaTime / ChangeTime);
            // Nobody blinks in front of an angry Bigfoot.
            bool blinks = fear <= 0f && BigFootFace.BlinksAt(NetworkManager.ServerTime.Time + (self.Slot + 1) * BlinkShift);
            Show(fear, blinks);
        }

        void Show(float fear, bool blinks)
        {
            if (isShown && Mathf.Approximately(fear, Fear) && blinks == IsBlinking)
            {
                return;
            }

            isShown = true;
            Fear = fear;
            IsBlinking = blinks;
            foreach (Level level in levels)
            {
                level.Show(Mathf.SmoothStep(0f, 1f, fear), blinks);
            }
        }

        readonly struct Level
        {
            readonly SkinnedMeshRenderer body;
            readonly int fear;
            readonly int calm;
            readonly int mouthClosed;
            readonly int left;
            readonly int right;

            public Level(SkinnedMeshRenderer body)
            {
                this.body = body;
                Mesh mesh = body.sharedMesh;
                fear = mesh.GetBlendShapeIndex(FearName);
                calm = mesh.GetBlendShapeIndex(CalmName);
                mouthClosed = mesh.GetBlendShapeIndex(MouthClosedName);
                left = mesh.GetBlendShapeIndex(BlinkNames[0]);
                right = mesh.GetBlendShapeIndex(BlinkNames[1]);
            }

            public void Show(float howScared, bool blinks)
            {
                body.SetBlendShapeWeight(fear, 100f * howScared);
                // The eyelids of both would add up.
                body.SetBlendShapeWeight(calm, blinks ? 0f : 100f * Calmness * (1f - howScared));
                // The model itself has its mouth open.
                body.SetBlendShapeWeight(mouthClosed, 100f * (1f - howScared));
                body.SetBlendShapeWeight(left, blinks ? 100f : 0f);
                body.SetBlendShapeWeight(right, blinks ? 100f : 0f);
            }
        }
    }
}
