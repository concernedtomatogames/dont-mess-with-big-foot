using System;
using System.Globalization;

namespace DontMess
{
    /// <summary>
    /// The words of the camera, the photos and the menu, all in one place until TO-DO 2.18 moves every text to a table per language.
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

        // The menu.
        public const string TitleStart = "DON'T MESS WITH";
        public const string TitleEnd = "BIG FOOT";
        public const string Host = "HOST A MATCH";
        public const string Join = "JOIN A MATCH";
        public const string Settings = "SETTINGS";
        public const string Quit = "QUIT";
        public const string Address = "Address";
        public const string Connect = "JOIN";
        public const string Back = "BACK";
        public const string Cancel = "CANCEL";
        public const string Connecting = "Looking for the match...";
        public const string Sensitivity = "Sensitivity";
        public const string Volume = "Volume";
        public const string Leave = "LEAVE THE MATCH";
        public const string BadAddress = "That is not an address. It looks like 192.168.0.12";
        public const string CouldNotHost = "The match could not start. Is another one open on this computer?";

        /// <summary>What the host tells their friends.</summary>
        public static string JoinAt(string address) => "Friends join at " + address;

        /// <summary>Why the last match ended, or nothing if they already know.</summary>
        public static string Of(SessionEnd end) => end switch
        {
            SessionEnd.None or SessionEnd.Left => "",
            SessionEnd.HostLeft => "The host left, so the match is over.",
            SessionEnd.CouldNotConnect => "Nobody answers at that address.",
            SessionEnd.Full => "That match is full.",
            _ => throw new ArgumentOutOfRangeException(nameof(end), end, null),
        };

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
