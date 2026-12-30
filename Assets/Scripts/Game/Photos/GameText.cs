using System;
using System.Globalization;

namespace DontMess
{
    /// <summary>
    /// The words of the camera and the photos, all in one place until TO-DO 2.18 moves every text to a table per language.
    /// </summary>
    public static class GameText
    {
        public const string PickUp = "PICK UP";
        public const string Swap = "SWAP";
        public const string Drop = "DROP";
        public const string WipeLens = "WIPE THE LENS";
        public const string Bank = "BANK PHOTOS";
        public const string ProofMeter = "PROOF";
        public const string Win = "BIGFOOT IS REAL!";
        public const string KeepPlaying = "KEEP PLAYING";

        /// <summary>What the group delivered, for the win screen.</summary>
        public static string Proof(int photos, int points) => $"{photos} photos, {Number(points)} points of proof";

        public static string Number(int number) => number.ToString("N0", CultureInfo.InvariantCulture);

        public static string Of(ScoreReason reason) => reason switch
        {
            ScoreReason.Nobody => "WHERE IS HE?",
            ScoreReason.Bullseye => "BULLSEYE!",
            ScoreReason.RuleOfThirds => "RULE OF THIRDS!",
            ScoreReason.CloseUp => "CLOSE-UP!",
            ScoreReason.Danger => "DANGER ZONE!",
            ScoreReason.SteadyHands => "STEADY HANDS!",
            ScoreReason.CutOff => "CUT OFF",
            ScoreReason.OnlyAFoot => "IS THAT A FOOT?",
            ScoreReason.Shaky => "SHAKY",
            ScoreReason.Blurry => "BLURRY",
            ScoreReason.SeenIt => "SEEN IT",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
        };

        public static string Of(BigFootActivity activity) => activity switch
        {
            BigFootActivity.Standing => "Standing around",
            BigFootActivity.Walking => "Taking a walk",
            BigFootActivity.Running => "Running",
            BigFootActivity.Chasing => "Chasing you",
            BigFootActivity.Gathering => "Gathering",
            BigFootActivity.Celebrating => "Celebrating",
            BigFootActivity.InPit => "Stuck in a pit",
            BigFootActivity.Watering => "Watering plants",
            BigFootActivity.WatchingTv => "Watching TV",
            BigFootActivity.MakingYogurt => "Making yogurt",
            BigFootActivity.PettingDog => "Petting his dog",
            BigFootActivity.Sleeping => "Sleeping",
            BigFootActivity.Dancing => "Dancing",
            _ => throw new ArgumentOutOfRangeException(nameof(activity), activity, null),
        };
    }
}
