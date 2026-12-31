using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// How long Bigfoot's animations last, in seconds. The clips are made with these numbers, and his behavior waits for
    /// them. After a change, use Tools > Big Foot > Rebuild Animations.
    /// </summary>
    public static class BigFootMoves
    {
        /// <summary>Two steps. At <see cref="Speeds.BigFootWalk"/> his feet don't slide.</summary>
        public const float WalkCycle = 0.94f;

        /// <summary>Two steps. At <see cref="Speeds.BigFootRun"/> his feet don't slide.</summary>
        public const float RunCycle = 0.62f;

        /// <summary>
        /// The share of a cycle that each foot is on the ground: the left one from the start of the clip, and the right one from
        /// the middle.
        /// </summary>
        public const float WalkGround = 0.6f;
        public const float RunGround = 0.28f;

        /// <summary>Two steps without going anywhere, to turn around.</summary>
        public const float StepCycle = 0.8f;

        public const float Idle = 4f;
        public const float Scratch = 2.8f;
        public const float Search = 3.6f;

        /// <summary>He sees someone, and jumps.</summary>
        public const float Notice = 0.95f;

        public const float Throw = 1.6f;

        /// <summary>When the yogurt leaves his hand.</summary>
        public const float ThrowRelease = 0.72f;

        public const float Celebrate = 3.6f;

        public const float Stomp = 1.5f;

        /// <summary>When his foot hits the photo.</summary>
        public const float StompHit = 0.62f;

        /// <param name="side">0 for the left foot, 1 for the right one.</param>
        /// <param name="phase">How many cycles of steps he has done.</param>
        public static bool IsOnTheGround(int side, float phase, float speed)
        {
            float ground = Mathf.Lerp(WalkGround, RunGround, Mathf.InverseLerp(Speeds.BigFootWalk, Speeds.BigFootRun, speed));
            return Mathf.Repeat(phase + side * 0.5f, 1f) < ground;
        }

        /// <summary>
        /// How fast to play the steps so that the feet don't slide. Between walking and running the clips are mixed, and the
        /// mix covers a bit less ground than it should.
        /// </summary>
        public static float StepRate(float speed)
        {
            const float walkStep = Speeds.BigFootWalk * WalkCycle;
            const float runStep = Speeds.BigFootRun * RunCycle;
            if (speed <= Speeds.BigFootWalk)
            {
                // Slower than a walk, the steps get shorter instead.
                return 1f;
            }

            float share = Mathf.InverseLerp(Speeds.BigFootWalk, Speeds.BigFootRun, speed);
            return speed * Mathf.Lerp(WalkCycle, RunCycle, share) / Mathf.Lerp(walkStep, runStep, share);
        }
    }
}
