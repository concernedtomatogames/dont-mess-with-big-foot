namespace DontMess
{
    /// <summary>How fast everyone moves, in meters per second. Nobody outruns Bigfoot.</summary>
    public static class Speeds
    {
        public const float PhotographerWalk = 3f;
        public const float PhotographerSprint = 5.2f;
        public const float PhotographerCrouch = 1.4f;

        /// <summary>The share of their speed that everyone keeps in a puddle of sticky yogurt, Bigfoot too.</summary>
        public const float InStickyYogurt = 0.4f;

        public const float BigFootWalk = 2.2f;
        /// <summary>When he goes to see what made that noise.</summary>
        public const float BigFootSearch = 3f;
        public const float BigFootRun = 7.5f;

        public const float DogWalk = 2.4f;
        public const float DogTrot = 4.5f;
        /// <summary>It never loses Bigfoot.</summary>
        public const float DogRun = 8.5f;
    }
}
