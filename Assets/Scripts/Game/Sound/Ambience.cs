using UnityEngine;

namespace DontMess
{
    /// <summary>Birds and leaves by day, crickets and an owl at night, and the rain. It changes with the light and the weather.</summary>
    public sealed class Ambience : MonoBehaviour
    {
        const float DayLoudness = 0.55f;
        const float NightLoudness = 0.6f;
        const float RainLoudness = 0.7f;
        // Birds and crickets hide from the heaviest rain, but not all of them.
        const float QuietInRain = 0.65f;

        [SerializeField] AudioSource day;
        [SerializeField] AudioSource night;
        [SerializeField] AudioSource rain;

        /// <summary>How much of each one there is. In the middle of the change, both together are as loud as one alone.</summary>
        public static (float day, float night) SharesAt(float hour)
        {
            float darkness = DayTime.Darkness(hour);
            return (Mathf.Sqrt(1f - darkness), Mathf.Sqrt(darkness));
        }

        void OnEnable() => AudioSettings.OnAudioConfigurationChanged += OnDeviceChanged;

        void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= OnDeviceChanged;

        void Start() => Begin();

        // As in Music.
        void OnDeviceChanged(bool deviceWasChanged) => Begin();

        void Begin()
        {
            day.Play();
            night.Play();
            rain.Play();
        }

        void Update()
        {
            (float byDay, float atNight) = SharesAt(DayLight.Current != null ? DayLight.Current.Hour : DayLight.HourWithoutMatch);
            float falling = Weather.Now.rain;
            float singing = 1f - QuietInRain * falling;
            day.volume = DayLoudness * byDay * singing * Effects.Loudness;
            night.volume = NightLoudness * atNight * singing * Effects.Loudness;
            rain.volume = RainLoudness * falling * Effects.Loudness;
        }
    }
}
