using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// Three handwritten notes in the first match of whoever plays at this computer, one after another: take a photo, bring it to
    /// the van, crouch. Each one stays until they do it.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class FirstNotes : MonoBehaviour
    {
        enum Note
        {
            Photo,
            Van,
            Crouch,
            None,
        }

        const float FadeTime = 0.35f;

        /// <summary>The one in the scene, or null.</summary>
        public static FirstNotes Current { get; private set; }

        /// <summary>For the playtests, which are about something else.</summary>
        public static bool AreOff { get; set; }

        [SerializeField] Text label;

        CanvasGroup group;
        ProofMeter match;
        Note note;
        bool hasBegun;

        /// <summary>What it says now, or nothing.</summary>
        public string Text => group.alpha > 0.5f ? label.text : "";

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        void Update()
        {
            Photographer me = Photographer.Local;
            ProofMeter meter = ProofMeter.Current;
            bool plays = !AreOff && me != null && me.IsSpawned && meter != null && meter.IsSpawned && MatchFlow.Current != null && MatchFlow.IsPlaying;
            if (plays && !hasBegun)
            {
                Begin(meter);
            }

            bool shows = false;
            string words = label.text;
            if (plays && note != Note.None)
            {
                var hand = me.GetComponent<PhotoHand>();
                if (meter != match || MatchFlow.Current.Stage != MatchStage.Hunt)
                {
                    note = Note.None;
                }
                else if (IsDone(me, hand, meter))
                {
                    note++;
                }

                // Nothing between them and the photo.
                shows = note != Note.None && !me.GetComponent<CameraInHand>().IsRaised && !hand.IsLooking;
                words = shows ? WordsFor(me.Movement.Controls) : words;
            }

            // The old note leaves before the new one comes.
            bool isNew = words != label.text;
            group.alpha = Mathf.MoveTowards(group.alpha, shows && !isNew ? 1f : 0f, Time.deltaTime / FadeTime);
            if (isNew && group.alpha <= 0f)
            {
                label.text = words;
            }
        }

        void Begin(ProofMeter meter)
        {
            hasBegun = true;
            match = meter;
            note = Progress.Player.SawNotes ? Note.None : Note.Photo;
            if (note != Note.None)
            {
                Progress.Player.SawNotes = true;
                if (!Progress.Player.Save())
                {
                    Debug.LogWarning("The notes will come back in the next match: " + Progress.Player.State);
                }
            }
        }

        bool IsDone(Photographer me, PhotoHand hand, ProofMeter meter)
        {
            switch (note)
            {
                case Note.Photo:
                    for (int i = 0; i < hand.Count; i++)
                    {
                        if (hand[i].ShowsBigFoot)
                        {
                            return true;
                        }
                    }

                    return false;
                case Note.Van:
                    for (int i = 0; i < meter.Count; i++)
                    {
                        if (meter[i].Author == me.OwnerClientId)
                        {
                            return true;
                        }
                    }

                    return false;
                default:
                    return me.Movement.Stance == Stance.Crouching;
            }
        }

        string WordsFor(PlayerControls controls) => note switch
        {
            Note.Photo => GameText.PhotoNote(controls.NameOf(controls.RaiseCamera.Button), controls.NameOf(controls.Primary)),
            Note.Van => GameText.VanNote(controls.NameOf(controls.Interact)),
            _ => GameText.CrouchNote(controls.NameOf(controls.Crouch.Button)),
        };
    }
}
