using System.Linq;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Builds the object of the scene that plays the music, the forest and the footsteps. The files come from
    /// ArtSource/Sounds/make_sounds.py.
    /// </summary>
    public static class SoundAssets
    {
        public const string Folder = "Assets/Sounds/";

        // Six people who run and Bigfoot, without cutting any step.
        const int Voices = 12;

        public static void Build(GameObject holder)
        {
            var music = holder.AddComponent<Music>();
            Fields.Set(music, "calm", Loop(holder, "Calm", "music-calm", 0));
            Fields.Set(music, "melody", Loop(holder, "Melody", "music-calm-melody", 0));
            Fields.Set(music, "chase", Loop(holder, "Chase", "music-chase", 0));

            var forest = holder.AddComponent<Ambience>();
            Fields.Set(forest, "day", Loop(holder, "Day", "forest-day", 10));
            Fields.Set(forest, "night", Loop(holder, "Night", "forest-night", 10));
            Fields.Set(forest, "rain", Loop(holder, "Rain", "rain", 10));

            // It brings the shake with it.
            var steps = holder.AddComponent<Footsteps>();
            Fields.Set(steps, "bigFootSteps", Clips("bigfoot-step-", 3));
            Fields.Set(steps, "steps", Clips("step-", 4));
            Fields.Set(steps, "landing", Clip("landing"));
            Fields.Set(steps, "voices", Enumerable.Range(1, Voices).Select(number => (Object)Voice(holder, number)).ToArray());
        }

        static AudioClip Clip(string name) => CameraAssets.Load<AudioClip>(Folder + name + ".wav");

        static Object[] Clips(string name, int count) =>
            Enumerable.Range(1, count).Select(number => (Object)Clip(name + number)).ToArray();

        static AudioSource Loop(GameObject holder, string name, string clip, int priority)
        {
            AudioSource source = Source(holder, name);
            source.clip = Clip(clip);
            source.loop = true;
            source.spatialBlend = 0f;
            // The scripts decide how loud it is.
            source.volume = 0f;
            source.priority = priority;
            return source;
        }

        static AudioSource Voice(GameObject holder, int number)
        {
            AudioSource source = Source(holder, "Step" + number);
            source.spatialBlend = 1f;
            // Unity only turns it left or right. Footsteps knows how loud it is from far away.
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1000f;
            source.maxDistance = 1001f;
            // It jumps from one foot to another, and that isn't speed.
            source.dopplerLevel = 0f;
            return source;
        }

        static AudioSource Source(GameObject holder, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(holder.transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }
    }
}
