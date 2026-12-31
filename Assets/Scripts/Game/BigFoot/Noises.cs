using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Everything that Bigfoot can hear goes through here. Only the host's Bigfoot listens, so only the host needs to call it.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class Noises
    {
        /// <summary>How far each noise carries, in meters.</summary>
        public const float Sprinting = 22f;
        public const float Walking = 9f;
        public const float Crouching = 1.5f;
        public const float Landing = 12f;
        public const float Shutter = 26f;
        /// <summary>Not a noise, but he goes to a light in the dark the same way.</summary>
        public const float FlashAtNight = 55f;

        /// <summary>Where it was and how far it carries.</summary>
        public static event Action<Vector3, float> Made;

        public static void Make(Vector3 position, float reach) => Made?.Invoke(position, reach);

        /// <summary>The footsteps of someone who moves like this.</summary>
        public static float OfSteps(Stance stance, float speed)
        {
            if (speed < 0.4f)
            {
                return 0f;
            }

            return stance switch
            {
                Stance.Sprinting => Sprinting,
                Stance.Crouching => Crouching,
                Stance.Standing => Walking,
                // Nobody steps on the air.
                _ => 0f,
            };
        }
    }
}
