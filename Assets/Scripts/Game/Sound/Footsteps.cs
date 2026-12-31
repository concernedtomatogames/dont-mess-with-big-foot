using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The steps of everyone, on every computer. Each one sounds when the foot lands: Bigfoot's from his animation, and the
    /// ones of the photographers from how far they have walked, like the swing of their view.
    /// </summary>
    [RequireComponent(typeof(StepShake))]
    [DefaultExecutionOrder(390)] // After everyone has moved, and before the shake.
    public sealed class Footsteps : MonoBehaviour
    {
        /// <summary>How far away his steps can be heard, in meters. Further than he can see, so they are a warning.</summary>
        public const float BigFootReach = 55f;

        const float LandingReach = 22f;
        const float LandingLoudness = 0.5f;
        // Shorter than a jump and longer than the bumps of a slope, in seconds.
        const float LongestBump = 0.25f;

        static readonly int Move = Animator.StringToHash("Move");
        static readonly int Step = Animator.StringToHash("Step");

        sealed class Walker
        {
            public PhotographerView View;
            public readonly StepCounter Steps = new();
            public float InTheAir;
        }

        [SerializeField] AudioClip[] bigFootSteps;
        [SerializeField] AudioClip[] steps;
        [SerializeField] AudioClip landing;
        [Tooltip("As many sounds as there can be at once.")]
        [SerializeField] AudioSource[] voices;

        readonly Dictionary<Photographer, Walker> walkers = new();
        readonly StepCounter his = new();
        readonly StepCounter stomps = new();
        StepShake shake;
        BigFoot him;
        Animator figure;
        int playing;
        int nextVoice;
        int lastClip;

        /// <summary>The one in the scene.</summary>
        public static Footsteps Current { get; private set; }

        /// <summary>How many steps of Bigfoot this computer has noticed. For the playtests.</summary>
        public int BigFootSteps => his.Landed;

        /// <summary>How loud something is from there, from 0 to 1. It gets quiet fast at first, like in a forest.</summary>
        public static float LoudnessAt(float distance, float reach)
        {
            float near = Mathf.Clamp01(1f - distance / reach);
            return near * near;
        }

        /// <summary>How loud the steps of a photographer are, and how far they can be heard.</summary>
        public static (float loudness, float reach) Of(Stance stance) => stance switch
        {
            Stance.Sprinting => (0.6f, 30f),
            Stance.Standing => (0.35f, 17f),
            Stance.Crouching => (0.07f, 5f),
            // Nobody steps on the air.
            _ => (0f, 0f),
        };

        /// <summary>How heavy Bigfoot's steps are, from 0 to 1. The lightest are the ones he takes to turn around.</summary>
        public static float Weight(float speed) => speed < Speeds.BigFootWalk
            ? Mathf.Lerp(0.35f, 0.65f, speed / Speeds.BigFootWalk)
            : Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(Speeds.BigFootWalk, Speeds.BigFootRun, speed));

        void Awake() => shake = GetComponent<StepShake>();

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            Vector3 ears = view.transform.position;
            HearBigFoot(ears);
            HearPhotographers(ears);
        }

        void HearBigFoot(Vector3 ears)
        {
            if (him != BigFoot.Current)
            {
                him = BigFoot.Current;
                figure = him != null ? him.GetComponent<Animator>() : null;
                his.Restart();
                stomps.Restart();
            }

            if (him == null)
            {
                return;
            }

            // His feet land at the start and in the middle of these two animations.
            AnimatorStateInfo state = figure.IsInTransition(0) ? figure.GetNextAnimatorStateInfo(0) : figure.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != playing)
            {
                playing = state.shortNameHash;
                his.Restart();
            }

            if ((playing == Move || playing == Step) && his.Lands(state.normalizedTime * 2f))
            {
                Thump(ears, Weight(him.Speed));
            }

            // His foot on a photo or in a tantrum, or all of him on the floor of a pit.
            bool lands = (him.State is BigFootState.Stomp or BigFootState.Rage && him.Since >= BigFootMoves.StompHit)
                || (him.State == BigFootState.InPit && him.Since >= BigFootTricks.PitFall);
            if (stomps.Lands(lands ? 1f : 0f))
            {
                Thump(ears, 1f);
            }
        }

        void Thump(Vector3 ears, float weight)
        {
            Vector3 place = him.transform.position;
            float distance = Vector3.Distance(ears, place);
            Play(Any(bigFootSteps), place, weight * LoudnessAt(distance, BigFootReach * Weather.Now.StepsShare), 0.06f);
            shake.Hit(weight * StepShake.StrengthAt(distance));
        }

        void HearPhotographers(Vector3 ears)
        {
            if (walkers.Count > Photographer.All.Count)
            {
                // Someone left. The others start to count again.
                walkers.Clear();
            }

            for (int i = 0; i < Photographer.All.Count; i++)
            {
                Photographer one = Photographer.All[i];
                if (!walkers.TryGetValue(one, out Walker walker))
                {
                    walkers[one] = walker = new Walker { View = one.GetComponent<PhotographerView>() };
                }

                Hear(one, walker, ears);
            }
        }

        void Hear(Photographer one, Walker walker, Vector3 ears)
        {
            Vector3 place = one.transform.position;
            float distance = Vector3.Distance(ears, place);
            Stance stance = one.Movement.Stance;
            bool lands = walker.Steps.Lands(walker.View.Walked * PhotographerView.Steps);
            if (stance == Stance.Airborne)
            {
                walker.InTheAir += Time.deltaTime;
                return;
            }

            bool jumped = walker.InTheAir > LongestBump;
            walker.InTheAir = 0f;
            if (jumped)
            {
                Play(landing, place, LandingLoudness * LoudnessAt(distance, LandingReach * Weather.Now.StepsShare), 0.08f);
                return;
            }

            (float loudness, float reach) = Of(stance);
            if (lands && loudness > 0f)
            {
                Play(Any(steps), place, loudness * LoudnessAt(distance, reach * Weather.Now.StepsShare), 0.12f);
            }
        }

        /// <summary>Never the same one twice in a row.</summary>
        AudioClip Any(AudioClip[] clips)
        {
            lastClip = (lastClip + Random.Range(1, clips.Length)) % clips.Length;
            return clips[lastClip];
        }

        /// <param name="change">How much higher or lower than the file it can be, from 0 to 1.</param>
        void Play(AudioClip clip, Vector3 place, float loudness, float change)
        {
            if (loudness < 0.002f)
            {
                return;
            }

            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % voices.Length;
            voice.transform.position = place;
            voice.clip = clip;
            // The source only knows from which side it comes. The distance is already in here.
            voice.volume = loudness * Effects.Loudness;
            voice.pitch = 1f + Random.Range(-change, change);
            voice.Play();
        }
    }
}
