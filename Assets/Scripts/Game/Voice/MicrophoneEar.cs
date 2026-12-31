using UnityEngine;

namespace DontMess
{
    /// <summary>Listens to the microphone of this computer. Only how loud it is leaves this class: nothing is recorded or sent.</summary>
    public sealed class MicrophoneEar
    {
        const int Rate = 16000;
        // The last 64 ms.
        const int Window = 1024;

        readonly float[] samples = new float[Window];
        AudioClip clip;

        public static bool IsThere => Microphone.devices.Length > 0;

        public bool IsOpen => clip != null;

        public void Open()
        {
            if (!IsOpen && IsThere)
            {
                // The default one of Windows. It goes round and round over the same second.
                clip = Microphone.Start(null, true, 1, Rate);
            }
        }

        public void Close()
        {
            if (IsOpen)
            {
                Microphone.End(null);
                Object.Destroy(clip);
                clip = null;
            }
        }

        /// <summary>See <see cref="VoiceLoudness.Decibels"/>. Silence until the microphone has started.</summary>
        public float Decibels()
        {
            int end = IsOpen ? Microphone.GetPosition(null) : 0;
            if (end < Window || !clip.GetData(samples, end - Window))
            {
                return float.NegativeInfinity;
            }

            return VoiceLoudness.Decibels(samples, Window);
        }
    }
}
