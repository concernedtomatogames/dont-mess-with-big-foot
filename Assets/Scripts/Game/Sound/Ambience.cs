using UnityEngine;

namespace DontMess
{
    /// <summary>Birds and leaves by day, crickets and an owl at night. It changes with the light.</summary>
    public sealed class Ambience : MonoBehaviour
    {
        const float DayLoudness = 0.55f;
        const float NightLoudness = 0.6f;

        [SerializeField] AudioSource day;
        [SerializeField] AudioSource night;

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
        }

        void Update()
        {
            (float byDay, float atNight) = SharesAt(DayLight.Current != null ? DayLight.Current.Hour : DayLight.HourWithoutMatch);
            day.volume = DayLoudness * byDay * Effects.Loudness;
            night.volume = NightLoudness * atNight * Effects.Loudness;
        }
    }
}
