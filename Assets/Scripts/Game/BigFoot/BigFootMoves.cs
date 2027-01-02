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

        // His routine. These repeat until he is done.
        public const float Water = 4.8f;
        public const float WatchTv = 7.2f;
        public const float Dance = 4f;
        public const float Sleep = 5.2f;

        /// <summary>One foot and then the other.</summary>
        public const float WashFeet = 5f;

        /// <summary>He looks at the stone, throws it low over the water, and watches it.</summary>
        public const float SkipStone = 3.8f;

        /// <summary>When the stone leaves his hand, and when he has the next one.</summary>
        public const float SkipRelease = 1.25f;
        public const float SkipNext = 3.3f;

        /// <summary>He takes one for the yogurt and one for himself. The same for the three <see cref="Ingredient"/>s.</summary>
        public const float Gather = 6f;

        /// <summary>He stirs the bucket, fills a cup at the tap and tastes it.</summary>
        public const float Yogurt = 9f;

        /// <summary>When he takes the cup, when it is full, and when he puts it away.</summary>
        public const float YogurtCup = 2.9f;
        public const float YogurtFull = 5.4f;
        public const float YogurtTasted = 8.5f;

        /// <summary>True if there is a cup in his hand, this long after he started to make yogurt.</summary>
        public static bool HasCup(float since) => Mathf.Repeat(since, Yogurt) is >= YogurtCup and < YogurtTasted;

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
