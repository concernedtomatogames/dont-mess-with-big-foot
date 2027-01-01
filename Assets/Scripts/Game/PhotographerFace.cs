using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The face of a photographer, for the others: scared while Bigfoot is after them or they fly covered in yogurt, and calm
    /// the rest of the time. They also blink.
    /// </summary>
    [RequireComponent(typeof(Photographer), typeof(PhotographerStun))]
    public sealed class PhotographerFace : NetworkBehaviour
    {
        // Seconds from one face to the other.
        const float ChangeTime = 0.2f;
        // So they don't all blink at once, nor at the same time as Bigfoot.
        const float BlinkShift = 0.77f;

        [SerializeField] Figure figure;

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
            float howScared = Mathf.SmoothStep(0f, 1f, fear);
            figure.Face.Show(new Expression
            {
                Fear = howScared,
                Calm = FigureFace.UsualCalm * (1f - howScared),
                MouthClosed = 1f - howScared,
                LeftEyeClosed = blinks ? 1f : 0f,
                RightEyeClosed = blinks ? 1f : 0f,
            });
        }
    }
}
