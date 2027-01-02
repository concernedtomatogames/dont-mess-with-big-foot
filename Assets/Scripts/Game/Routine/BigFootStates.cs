namespace DontMess
{
    /// <summary>What the things of his routine mean for his body, for a photo and for the others.</summary>
    public static class BigFootStates
    {
        /// <summary>True if he does it in a place of his <see cref="Routine"/>.</summary>
        public static bool IsRoutine(this BigFootState state) => state is (>= BigFootState.Watering and <= BigFootState.Sleeping) or BigFootState.Gathering;

        /// <summary>His feet aren't on the ground under him.</summary>
        public static bool IsSeated(this BigFootState state) => state is BigFootState.WatchingTv or BigFootState.Sleeping;

        /// <summary>What a photo of him counts as, or null if it depends on how he moves.</summary>
        public static BigFootActivity? ActivityOf(BigFootState state) => state switch
        {
            BigFootState.Watering => BigFootActivity.Watering,
            BigFootState.MakingYogurt => BigFootActivity.MakingYogurt,
            BigFootState.WatchingTv => BigFootActivity.WatchingTv,
            BigFootState.Dancing => BigFootActivity.Dancing,
            BigFootState.Sleeping => BigFootActivity.Sleeping,
            BigFootState.Gathering => BigFootActivity.Gathering,
            // He dances for his cardboard friend as if he had hit someone.
            BigFootState.Admire => BigFootActivity.Celebrating,
            BigFootState.PetDog => BigFootActivity.PettingDog,
            BigFootState.InPit => BigFootActivity.InPit,
            BigFootState.WashFeet => BigFootActivity.WashingFeet,
            BigFootState.SkipStone => BigFootActivity.SkippingStones,
            _ => null,
        };
    }
}
