using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Plays the sounds that aren't music, as loud as the player likes them. Use this and not Unity's own methods, or the
    /// setting won't change them.
    /// </summary>
    public static class Effects
    {
        /// <summary>For sources that keep playing, which must follow the setting by themselves.</summary>
        public static float Loudness => Preferences.LoudnessOf(Preferences.EffectsVolume);

        public static void Play(AudioSource voice, AudioClip clip, float loudness) => voice.PlayOneShot(clip, loudness * Loudness);

        public static void PlayAt(AudioClip clip, Vector3 place, float loudness) =>
            AudioSource.PlayClipAtPoint(clip, place, loudness * Loudness);
    }
}
