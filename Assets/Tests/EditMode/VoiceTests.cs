using NUnit.Framework;
using UnityEngine;

namespace DontMess.Tests
{
    public sealed class VoiceTests
    {
        const float Normal = -30f;

        [Test]
        public void ANormalVoiceAndAShoutCarryWhatTheDesignSays()
        {
            Assert.That(VoiceLoudness.Reach(Normal, Normal), Is.EqualTo(VoiceLoudness.Talking).Within(0.01f));
            Assert.That(VoiceLoudness.Reach(Normal + 15f, Normal), Is.EqualTo(VoiceLoudness.Shouting).Within(0.01f));
            Assert.That(VoiceLoudness.Reach(0f, Normal), Is.EqualTo(VoiceLoudness.Shouting).Within(0.01f));
        }

        [Test]
        public void NobodyHearsSilence()
        {
            Assert.That(VoiceLoudness.Reach(float.NegativeInfinity, Normal), Is.Zero);
            Assert.That(VoiceLoudness.Reach(Normal - 25f, Normal), Is.Zero);
        }

        [Test]
        public void ALouderVoiceNeverCarriesLess()
        {
            float before = 0f;
            for (float level = -80f; level <= 0f; level += 0.5f)
            {
                float reach = VoiceLoudness.Reach(level, Normal);
                Assert.That(reach, Is.GreaterThanOrEqualTo(before), "at " + level);
                before = reach;
            }
        }

        [Test]
        public void AQuietMicrophoneIsAsGoodAsALoudOne()
        {
            Assert.That(VoiceLoudness.Reach(-44f, -50f), Is.EqualTo(VoiceLoudness.Reach(-14f, -20f)).Within(0.01f));
        }

        [Test]
        public void DecibelsOfAFullAndAHalfWave()
        {
            var samples = new float[1600];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = Mathf.Sin(2f * Mathf.PI * i / 16f);
            }

            float full = VoiceLoudness.Decibels(samples, samples.Length);
            Assert.That(full, Is.EqualTo(-3f).Within(0.1f));
            Assert.That(VoiceLoudness.Decibels(System.Array.ConvertAll(samples, one => one / 2f), samples.Length), Is.EqualTo(full - 6f).Within(0.1f));
        }
    }
}
