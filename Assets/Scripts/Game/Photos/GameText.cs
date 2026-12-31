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
        public const string Refill = "REFILL FILM";
        public const string Repair = "HOLD TO REPAIR THE CAMERA";
        public const string ProofMeter = "PROOF";
        public const string ToTheVan = "TO THE VAN!";
        public const string StartTheVan = "START THE VAN";
        public const string StayAtTheVan = "STAY HERE UNTIL IT STARTS";
        public const string Finale = "We have the proof! Somebody has to start the van!";

        // The newspaper.
        public const string NewspaperName = "THE FOREST GAZETTE";
        public const string Ranking = "PHOTO OF THE DAY";
        public const string Win = "BIGFOOT IS REAL!";
        public const string Loss = "HIKERS FOUND COVERED IN YOGURT";
        public const string NoPhotos = "Nobody delivered a photo.";
        public const string BackToMenu = "BACK TO THE MENU";
        public const string WaitForOthers = "THE OTHERS ARE STILL READING...";

        // The menu.
        public const string KeepPlaying = "KEEP PLAYING";
        public const string TitleStart = "DON'T MESS WITH";
        public const string TitleEnd = "BIG FOOT";
        public const string Host = "HOST A MATCH";
        public const string Join = "JOIN A MATCH";
        public const string Settings = "SETTINGS";
        public const string Quit = "QUIT";
        public const string Address = "Address";
        public const string CodeOrAddress = "Code";
        public const string Connect = "JOIN";
        public const string Back = "BACK";
        public const string Cancel = "CANCEL";
        public const string Connecting = "Looking for the match...";
        public const string Opening = "Opening the match...";
        public const string Sensitivity = "Sensitivity";
        public const string Volume = "Volume";
        public const string Leave = "LEAVE THE MATCH";
        public const string BadAddress = "That is not an address. It looks like 192.168.0.12";
        public const string BadCode = "That is not a code. It has 6 letters and numbers.";
        public const string CouldNotHost = "The match could not start. Is another one open on this computer?";

        // The controls page.
        public const string Controls = "CONTROLS";
        public const string ResetControls = "RESET ALL";
        public const string ChangeControls = "Choose a button to change it";
        public const string ControlsRestored = "All the buttons are the original ones again";
        public const string MoveForward = "Move forward";
        public const string MoveBack = "Move back";
        public const string MoveLeft = "Move left";
        public const string MoveRight = "Move right";
        public const string Sprint = "Sprint";
        public const string Crouch = "Crouch";
        public const string Jump = "Jump";
        public const string RaiseCamera = "Raise the camera";
        public const string Primary = "Take or drop a photo";
        public const string Next = "Zoom in, next photo";
        public const string Previous = "Zoom out, previous photo";
        public const string Flash = "Flash on or off";
        public const string Interact = "Pick up, bank, repair";
        public const string Photos = "Look at the photos";
        public const string WipeTheLens = "Wipe the lens";
        public const string LeftStick = "LEFT STICK";
        public const string LeftClick = "LEFT CLICK";
        public const string RightClick = "RIGHT CLICK";
        public const string MiddleClick = "MIDDLE CLICK";
        public const string WheelUp = "WHEEL UP";
        public const string WheelDown = "WHEEL DOWN";

        public static string PressFor(PlayerAction action, bool gamepad) =>
            $"{action.Name}: press the new {(gamepad ? "gamepad button" : "key or mouse button")}. {(gamepad ? "Start" : "Escape")} cancels";

        public static string Swapped(PlayerAction changed, PlayerAction other, string button) =>
            $"{changed.Name}: done. That button was taken, so now \"{other.Name}\" is {button}";

        public static string CanNotSwap(string button, PlayerAction owner) =>
            $"{button} is \"{owner.Name}\", which can't be on the wheel. Change that one first";

        // The window of F8. Only for whoever makes the game, so 2.18 doesn't need to translate it.
        public const string BugTitle = "REPORT A BUG";
        public const string BugQuestion = "What is wrong, or what should be fixed?";
        public const string BugSave = "SAVE (CTRL + ENTER)";
        public const string BugCancel = "CANCEL (ESC)";
        public const string BugSaved = "Bug report saved";
        public const string BugNotSaved = "IT COULD NOT BE SAVED. TRY AGAIN";

        /// <param name="share">How much is done, from 0 to 1.</param>
        public static string Repairing(float share) => "REPAIRING... " + Percent(share);

        /// <summary>What the host tells their friends.</summary>
        public static string JoinAt(string address) => "Friends join at " + address;

        public static string JoinWith(string code) => "Friends join with " + code;

        /// <summary>Why the last match ended, or nothing if they already know.</summary>
        public static string Of(SessionEnd end) => end switch
        {
            SessionEnd.None or SessionEnd.Left => "",
            SessionEnd.HostLeft => "The host left, so the match is over.",
            SessionEnd.CouldNotConnect => "Nobody answers at that address.",
            SessionEnd.Full => "That match is full.",
            SessionEnd.WrongCode => "No match has that code.",
            SessionEnd.NoInternet => "The match servers don't answer. Is there internet?",
            _ => throw new ArgumentOutOfRangeException(nameof(end), end, null),
        };

        /// <summary>What the group delivered, for the front page.</summary>
        public static string Proof(int photos, int points) =>
            $"A van full of terrified photographers came back with {photos} {(photos == 1 ? "photo" : "photos")} and {Number(points)} points of proof.";

        public static string Of(LossReason why, int points, int target) => why switch
        {
            LossReason.OutOfTime => $"They were still in the forest at 3 a.m., with {Number(points)} of the {Number(target)} points they needed. Nobody believes them.",
            LossReason.NoCameras => $"All their cameras are broken. They had {Number(points)} of the {Number(target)} points they needed. Nobody believes them.",
            _ => throw new ArgumentOutOfRangeException(nameof(why), why, null),
        };

        // The players have no names yet, so they are the color of their clothes. In the order of Photographer.Colors.
        static readonly string[] Colors = { "Teal", "Yellow", "Blue", "Red", "Purple", "White" };

        /// <param name="slot">Their place in the group, or -1 if nobody remembers them.</param>
        public static string Photographer(int slot) => slot >= 0 && slot < Colors.Length ? Colors[slot] + " photographer" : "Somebody";

        public static string PhotoBy(int slot) => "Photo: " + Photographer(slot);

        public static string FallOf(int slot) => Photographer(slot) + ", moments before the yogurt won";

        /// <summary>For when a photo of this player reaches the van and finds its place in an album.</summary>
        public static string Of(AlbumNews news, int photos, int places) => news.Completed
            ? $"Album complete: {Of(news.Album)}! In the studio: {Of(news.Unlocked)}"
            : $"New photo for the album {Of(news.Album)}: {photos} of {places}";

        public static string Of(Album album) => album.Id switch
        {
            "morning-jog" => "Morning Jog",
            "green-thumb" => "Green Thumb",
            "splash-zone" => "Splash Zone",
            "best-friends" => "Best Friends",
            "couch-potato" => "Couch Potato",
            "night-shift" => "Night Shift",
            "secret-life" => "Secret Life",
            _ => throw new ArgumentOutOfRangeException(nameof(album), album.Id, null),
        };

        public static string Of(Unlock item) => item.Id switch
        {
            "camera-standard" => "Standard camera",
            "camera-steady" => "Steady camera",
            "camera-zoom" => "Zoom camera",
            "camera-night" => "Night camera",
            "outfit-plain" => "Hiking clothes",
            "outfit-simple-hat" => "Simple hat",
            "outfit-gardener" => "Gardener outfit",
            "skin-plain" => "Plain camera",
            "skin-yogurt" => "Yogurt-stained camera",
            "skin-golden" => "Golden camera",
            "stun-plain" => "Somersault",
            _ => throw new ArgumentOutOfRangeException(nameof(item), item.Id, null),
        };

        /// <param name="share">From 0 to 1.</param>
        public static string Percent(float share) => (int)(share * 100f) + "%";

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
            ScoreReason.Yogurt => "YOGURT!",
            ScoreReason.SunFlare => "SUN FLARE",
            ScoreReason.WindowGlare => "WINDOW GLARE",
            ScoreReason.TooDark => "TOO DARK",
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
