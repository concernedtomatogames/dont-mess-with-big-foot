using UnityEngine;

namespace DontMess
{
    /// <summary>The images, materials and sounds of the camera and its photos. Assets/Editor/CameraAssets.cs fills it in.</summary>
    public sealed class CameraArt : ScriptableObject
    {
        [Header("Prints")]
        public Material picture;
        public Material ink;
        public Material capture;
        public Texture2D paper;
        public Texture2D star;
        public Texture2D starEmpty;
        public Texture2D digits;
        [Tooltip("Goes over a print that Bigfoot stomped on.")]
        public Texture2D footprint;

        [Header("Sounds")]
        public AudioClip shutter;
        [Tooltip("The button of a camera without film, or broken.")]
        public AudioClip empty;
        public AudioClip print;
        public AudioClip paperSlide;
        public AudioClip stamp;
        public AudioClip stomp;
        [Tooltip("The van, starting and leaving. It loops.")]
        public AudioClip engine;
    }
}
