using UnityEngine;

namespace DontMess
{
    /// <summary>The project's physics layers. The numbers must match ProjectSettings/TagManager.asset.</summary>
    public static class Layers
    {
        public const int World = 0;
        public const int Photographer = 6;
        public const int BigFoot = 7;
        /// <summary>Bushes stop eyes but not bodies: they are triggers, and only sight checks look for them.</summary>
        public const int Bush = 8;

        /// <summary>The windows of the cabin. Unity's "Ignore Raycast", so eyes go through them.</summary>
        public const int Glass = 1 << 2;

        /// <summary>Everything that nobody can see through.</summary>
        public const int BlocksSight = (1 << World) | (1 << Bush);
    }
}
