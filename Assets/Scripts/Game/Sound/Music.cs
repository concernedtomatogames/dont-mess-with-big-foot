using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Calm music, and the frantic one while Bigfoot chases whoever plays on this computer. The melody of the calm one is
    /// another file, so it can rest for a while and the same half minute doesn't repeat for the whole match.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        // He appears at once, but nobody calms down so fast. In seconds.
        const float ToChase = 0.5f;
        const float ToCalm = 3.5f;
        const float MelodyFade = 1.5f;
        const float CalmLoudness = 0.6f;
        const float MelodyLoudness = 0.32f;
        const float ChaseLoudness = 0.5f;
        // Nobody can hear it. At zero, Unity may stop playing one of the two and they would no longer go together.
        const float Silence = 0.0003f;

        [SerializeField] AudioSource calm;
        [SerializeField] AudioSource melody;
        [SerializeField] AudioSource chase;

        int rounds;
        int lastSample;
        float singing = 1f;

        /// <summary>The one in the scene.</summary>
        public static Music Current { get; private set; }

        /// <summary>From 0, calm, to 1, frantic.</summary>
        public float Fear { get; private set; }

        /// <summary>From when he sees them until he gives up or hits them. The others hear nothing special.</summary>
        /// <param name="isTheirs">He is after whoever plays on this computer.</param>
        /// <param name="isOver">The match has ended.</param>
        public static bool IsChase(BigFootState state, bool isTheirs, bool isOver) =>
            isTheirs && !isOver && state is (BigFootState.Notice or BigFootState.Chase or BigFootState.Throw);

        /// <summary>The next <see cref="Fear"/>.</summary>
        public static float Fade(float fear, bool isChase, float seconds) =>
            Mathf.MoveTowards(fear, isChase ? 1f : 0f, seconds / (isChase ? ToChase : ToCalm));

        /// <summary>Two rounds with the melody and two without it.</summary>
        /// <param name="rounds">How many times the calm music has played.</param>
        public static bool HasMelody(float rounds) => Mathf.Repeat(rounds, 4f) < 2f;

        void OnEnable()
        {
            Current = this;
            AudioSettings.OnAudioConfigurationChanged += OnDeviceChanged;
        }

        void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnDeviceChanged;
            if (Current == this)
            {
                Current = null;
            }
        }

        void Start() => Begin();

        // Other headphones, for example. Unity stops everything that was playing.
        void OnDeviceChanged(bool deviceWasChanged)
        {
            Begin();
            if (Fear > 0f)
            {
                chase.Play();
            }
        }

        void Begin()
        {
            rounds = 0;
            lastSample = 0;
            // Both at the same moment, not one after the other.
            double soon = AudioSettings.dspTime + 0.2;
            calm.PlayScheduled(soon);
            melody.PlayScheduled(soon);
        }

        void Update()
        {
            BigFoot him = BigFoot.Current;
            Photographer me = Photographer.Local;
            MatchFlow flow = MatchFlow.Current;
            bool isChase = him != null && me != null && IsChase(him.State, him.Target == me, flow != null && flow.IsOver);
            float before = Fear;
            Fear = Fade(Fear, isChase, Time.deltaTime);
            if (Fear > 0f && before <= 0f)
            {
                chase.Play();
            }
            else if (Fear <= 0f && before > 0f)
            {
                chase.Stop();
            }

            Sing();
            float loudness = Preferences.LoudnessOf(Preferences.MusicVolume);
            float peace = (1f - Fear) * loudness;
            calm.volume = Mathf.Max(Silence, CalmLoudness * peace);
            melody.volume = Mathf.Max(Silence, MelodyLoudness * singing * peace);
            chase.volume = ChaseLoudness * Fear * loudness;
        }

        void Sing()
        {
            int sample = calm.timeSamples;
            rounds += sample < lastSample ? 1 : 0;
            lastSample = sample;
            // A bit before the next round, because the first note is right at its start.
            float soon = rounds + (sample + MelodyFade * calm.clip.frequency) / calm.clip.samples;
            singing = Mathf.MoveTowards(singing, HasMelody(soon) ? 1f : 0f, Time.deltaTime / MelodyFade);
        }
    }
}
