using System;
using System.IO;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>Where the animations of the dog are on the timeline of dog.blend. ArtSource/Dog/rig_dog.py writes the list.</summary>
    [Serializable]
    public sealed class DogClips
    {
        public const string ListPath = "Assets/Meshes/Characters/dog_clips.json";

        [Serializable]
        public sealed class Clip
        {
            public string name;
            public int first;
            public int last;
            public bool loops;
            /// <summary>How far it gets each time, in meters. 0 if it stays in place.</summary>
            public float stride;
        }

        public string take;
        public Clip[] clips;

        public static DogClips Load() => JsonUtility.FromJson<DogClips>(File.ReadAllText(ListPath));

        public Clip Of(string name) => Array.Find(clips, one => one.name == name) ?? throw new ArgumentException("No clip " + name + " in " + ListPath);
    }
}
