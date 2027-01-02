using System;
using UnityEngine;

namespace DontMess
{
    /// <summary>How each distraction looks and sounds. Assets/Editor/DistractionAssets.cs fills it in.</summary>
    public sealed class DistractionArt : ScriptableObject
    {
        [Serializable]
        public struct Look
        {
            public DistractionKind kind;
            [Tooltip("As big as on the ground, standing on its origin.")]
            public GameObject model;
            [Tooltip("How big it is in the hand, compared with the ground.")]
            public float inHand;
            [Tooltip("How it is turned in front of the eyes of whoever holds it, in degrees.")]
            public Vector3 viewTurn;
            [Tooltip("For the page where the players pack.")]
            public Sprite picture;
        }

        public Look[] looks;

        [Tooltip("A small star that shines over a banana on the ground, so that friends see it.")]
        public ParticleSystem glint;

        [Header("Sounds")]
        public AudioClip squeak;
        public AudioClip slip;
        public AudioClip bark;
        public AudioClip munch;
        [Tooltip("When it lands, and doesn't squeak.")]
        public AudioClip land;
        [Tooltip("When it leaves the hand.")]
        public AudioClip toss;

        public Look Of(DistractionKind kind) => Array.Find(looks, one => one.kind == kind);
    }
}
