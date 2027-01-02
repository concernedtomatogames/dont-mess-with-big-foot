using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Scripting.LifecycleManagement;

namespace DontMess
{
    /// <summary>
    /// Every word that the player sees, in their language. The words are in Assets/Resources/Texts, in one file for each
    /// language. For a new one, add a line to every file and a property here with the same name as its key.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class GameText
    {
        static Language language;
        static Dictionary<string, string> table;

        /// <summary>For what is already written on the screen.</summary>
        public static event Action LanguageChanged;

        /// <summary>English until <see cref="Preferences"/> says what this player speaks.</summary>
        public static Language Language
        {
            get => language;
            set
            {
                if (language == value)
                {
                    return;
                }

                language = value;
                table = null;
                LanguageChanged?.Invoke();
            }
        }

        public static string PickUp => Get();
        public static string Swap => Get();
        public static string Drop => Get();
        public static string WipeLens => Get();
        public static string Throw => Get();
        public static string Bank => Get();
        public static string Refill => Get();
        public static string Repair => Get();
        public static string CameraBroken => Get();
        public static string TakeItToTheVan => Get();
        public static string BrokenForGood => Get();
        public static string TurnOnTv => Get();
        public static string ProofMeter => Get();
        public static string ToTheVan => Get();
        public static string StartTheVan => Get();
        public static string StayAtTheVan => Get();
        public static string Finale => Get();
        public static string VanStalled => Get();

        static string NotePhoto => Get();
        static string NoteVan => Get();
        static string NoteCrouch => Get();

        public static string PhotoNote(string raise, string shoot) => string.Format(NotePhoto, raise, shoot);
        public static string VanNote(string interact) => string.Format(NoteVan, interact);
        public static string CrouchNote(string crouch) => string.Format(NoteCrouch, crouch);
        public static string CanNotLeave => Get();

        // The newspaper.
        public static string NewspaperName => Get();
        public static string Ranking => Get();
        public static string Win => Get();
        public static string Loss => Get();
        public static string NoPhotos => Get();
        public static string BackToMenu => Get();
        public static string BackToStudio => Get();
        public static string StudioTitle => Get();
        public static string CameraRow => Get();
        public static string ToTheForest => Get();
        public static string ContinueToTheBags => Get();
        public static string PackingTitle => Get();
        /// <summary>The button of whoever has packed, and the stamp that the others see.</summary>
        public static string Ready => Get();
        public static string NotReady => Get();
        public static string LeaveWithoutWaiting => Get();
        /// <summary>The stamp on what the player takes.</summary>
        public static string Packed => Get();
        public static string HostDecides => Get();
        public static string LevelRow => Get();
        public static string MicrophoneSetting => Get();
        public static string CalibrateSetting => Get();
        public static string PressToCalibrate => Get();
        public static string TalkNow => Get();
        public static string VoiceMeasured => Get();
        public static string VoiceNotHeard => Get();
        public static string SkinRow => Get();
        public static string YourCharacter => Get();
        public static string NameRow => Get();
        public static string CharacterRow => Get();
        public static string ColorRow => Get();
        public static string MovesRow => Get();
        public static string OnFoot => Get();
        public static string InWheelchair => Get();
        public static string ToTheClothes => Get();
        public static string ClothesTitle => Get();
        public static string HatRow => Get();
        public static string GlassesRow => Get();
        public static string OutfitRow => Get();
        public static string Done => Get();
        public static string WinForNextLevel => Get();
        static string NewLevelOpen => Get();
        public static string AlbumsTitle => Get();
        /// <summary>The stamp on an album that has all its photos.</summary>
        public static string AlbumStamp => Get();
        public static string LeaveGroup => Get();
        public static string EmptyWall => Get();
        public static string WaitForOthers => Get();

        // The menu.
        public static string KeepPlaying => Get();
        public static string TitleStart => Get();
        public static string TitleEnd => Get();
        public static string Host => Get();
        public static string Join => Get();
        public static string Settings => Get();
        public static string Quit => Get();
        public static string Address => Get();
        public static string CodeOrAddress => Get();
        public static string Connect => Get();
        public static string Back => Get();
        public static string Cancel => Get();
        public static string Connecting => Get();
        public static string Opening => Get();
        public static string Leave => Get();
        public static string BadAddress => Get();
        public static string BadCode => Get();
        public static string CouldNotHost => Get();

        // The settings. Raising the camera, crouching and sprinting are called as on the controls page.
        public static string GameSettings => Get();
        public static string ScreenSettings => Get();
        public static string ResetSettings => Get();
        public static string SettingsRestored => Get();
        public static string LanguageSetting => Get();
        public static string Volume => Get();
        public static string MusicVolume => Get();
        public static string EffectsVolume => Get();
        public static string ScreenShake => Get();
        public static string Quality => Get();
        public static string Resolution => Get();
        public static string WindowMode => Get();
        public static string Fullscreen => Get();
        public static string Window => Get();
        public static string VSync => Get();
        public static string FrameLimit => Get();
        public static string NoLimit => Get();
        public static string MouseSensitivity => Get();
        public static string StickSensitivity => Get();
        public static string VerticalLook => Get();
        public static string Normal => Get();
        public static string Inverted => Get();
        public static string Hold => Get();
        public static string PressOnce => Get();
        public static string On => Get();
        public static string Off => Get();
        public static string ChangeButtons => Get();

        // The controls page.
        public static string Controls => Get();
        public static string ResetControls => Get();
        public static string ChangeControls => Get();
        public static string ControlsRestored => Get();
        public static string MoveForward => Get();
        public static string MoveBack => Get();
        public static string MoveLeft => Get();
        public static string MoveRight => Get();
        public static string Sprint => Get();
        public static string Crouch => Get();
        public static string Jump => Get();
        public static string RaiseCamera => Get();
        public static string Primary => Get();
        public static string Next => Get();
        public static string Previous => Get();
        public static string Flash => Get();
        public static string Interact => Get();
        public static string Photos => Get();
        public static string WipeTheLens => Get();
        public static string FirstSlot => Get();
        public static string SecondSlot => Get();
        public static string ThirdSlot => Get();
        public static string LeftStick => Get();
        public static string ZoomButtons => Get();
        public static string LeftClick => Get();
        public static string RightClick => Get();
        public static string MiddleClick => Get();
        public static string WheelUp => Get();
        public static string WheelDown => Get();

        // With something to fill in, by the methods below.
        static string RepairingNow => Get();
        static string PackedMany => Get();
        static string AlbumUnlocks => Get();
        static string LockedItem => Get();
        static string ProofOfOnePhoto => Get();
        static string ProofOfPhotos => Get();
        static string PhotoCredit => Get();
        static string FallCaption => Get();
        static string Somebody => Get();
        static string AlbumPhotoAdded => Get();
        static string AlbumCompleted => Get();
        static string FriendsAddress => Get();
        static string FriendsCode => Get();
        static string NewKey => Get();
        static string NewGamepadButton => Get();
        static string ButtonsSwapped => Get();
        static string WheelRefused => Get();
        static string FpsNumber => Get();

        // The window of F8. Only for whoever makes the game, so it is always in English.
        public const string BugTitle = "REPORT A BUG";
        public const string BugQuestion = "What is wrong, or what should be fixed?";
        public const string BugSave = "SAVE (CTRL + ENTER)";
        public const string BugCancel = "CANCEL (ESC)";
        public const string BugSaved = "Bug report saved";
        public const string BugNotSaved = "IT COULD NOT BE SAVED. TRY AGAIN";

        /// <param name="key">A line of the files in Assets/Resources/Texts.</param>
        public static string Get([CallerMemberName] string key = "")
        {
            table ??= TextTable.Load(language);
            // A strange word on the screen is better than a match that stops. A test fails long before that.
            return table.TryGetValue(key, out string words) ? words : key;
        }

        public static string PressFor(PlayerAction action, bool gamepad) => string.Format(gamepad ? NewGamepadButton : NewKey, action.Name);

        public static string Swapped(PlayerAction changed, PlayerAction other, string button) =>
            string.Format(ButtonsSwapped, changed.Name, other.Name, button);

        public static string CanNotSwap(string button, PlayerAction owner) => string.Format(WheelRefused, button, owner.Name);

        /// <param name="share">How much is done, from 0 to 1.</param>
        public static string Repairing(float share) => string.Format(RepairingNow, Percent(share));

        /// <summary>What the host tells their friends.</summary>
        public static string JoinAt(string address) => string.Format(FriendsAddress, address);

        public static string JoinWith(string code) => string.Format(FriendsCode, code);

        /// <summary>Why the last match ended, or nothing if they already know.</summary>
        public static string Of(SessionEnd end) => end is SessionEnd.None or SessionEnd.Left ? "" : Get("SessionEnd." + end);

        /// <summary>What the group delivered, for the front page.</summary>
        public static string Proof(int photos, int points) =>
            string.Format(photos == 1 ? ProofOfOnePhoto : ProofOfPhotos, photos, Number(points));

        public static string Of(LossReason why, int points, int target) =>
            string.Format(Get("LossReason." + why), Number(points), Number(target));

        /// <summary>For whoever has no name.</summary>
        /// <param name="slot">Their place in the group, or -1 if nobody remembers them.</param>
        public static string Photographer(int slot) => slot is >= 0 and < Session.MaxPlayers ? Get("Photographer." + slot) : Somebody;

        /// <summary>What the game calls a player.</summary>
        /// <param name="name">What they want to be called, or nothing.</param>
        public static string NameOf(FixedString64Bytes name, int slot) => name.IsEmpty ? Photographer(slot) : name.ToString();

        public static string PhotoBy(string name) => string.Format(PhotoCredit, name);

        public static string FallOf(string name) => string.Format(FallCaption, name);

        /// <summary>For when a photo of this player reaches the van and finds its place in an album.</summary>
        public static string Of(AlbumNews news, int photos, int places) => news.Completed
            ? string.Format(AlbumCompleted, Of(news.Album), Of(news.Unlocked))
            : string.Format(AlbumPhotoAdded, Of(news.Album), photos, places);

        public static string Of(Album album) => Get("Album." + album.Id);

        public static string Of(Unlock item) => Get("Unlock." + item.Id);

        /// <summary>The name of something that the player doesn't have yet, for a list where it is between the others.</summary>
        public static string Locked(Unlock item) => string.Format(LockedItem, Of(item));

        public static string Of(ClothesColor color) => Get("Color." + color.Id);

        public static string About(CharacterKind character) => Get("AboutCharacter." + character);

        /// <param name="number">From 1.</param>
        public static string Level(int number) => Get("Level." + number);

        public static string NewLevel(int number) => string.Format(NewLevelOpen, Level(number));

        public static string AboutLevel(int number) => Get("AboutLevel." + number);

        /// <summary>What a camera is good and bad at.</summary>
        public static string About(CameraKind camera) => Get("Camera." + camera);

        public static string About(DistractionKind distraction) => Get("AboutDistraction." + distraction);

        public static string PackedTimes(int times) => string.Format(PackedMany, times);

        /// <summary>How far they are from getting what this album unlocks.</summary>
        public static string NeedsAlbum(Album album, int photos, int places) => string.Format(AlbumUnlocks, Of(album), photos, places);

        /// <summary>Which photos an album is waiting for.</summary>
        public static string AlbumNeeds(Album album) => Get("AlbumNeeds." + album.Id);

        public static string Of(ScoreReason reason) => Get("ScoreReason." + reason);

        public static string Of(BigFootActivity activity) => Get("BigFootActivity." + activity);

        /// <summary>In its own language, so whoever ends up in the wrong one finds the way back.</summary>
        public static string Of(Language one) => Get("Language." + one);

        /// <param name="level">One of QualitySettings.names.</param>
        public static string OfQuality(string level) => Get("Quality." + level);

        public static string FramesPerSecond(int frames) => string.Format(FpsNumber, frames);

        /// <param name="button">Its path in the gamepad, for example "dpad/up".</param>
        public static string OfGamepad(string button) => Get("Gamepad." + button);

        public static string NameOf(DistractionKind kind) => Get("DistractionKind." + kind);

        /// <param name="share">From 0 to 1.</param>
        public static string Percent(float share) => (int)(share * 100f) + "%";

        /// <summary>3,120 in English and 3.120 in Spanish.</summary>
        public static string Number(int number) => number.ToString("N0", Numbers);

        /// <summary>What a bonus or a penalty does to the points, for example "x1.5".</summary>
        public static string Times(float multiplier) => "x" + multiplier.ToString("0.##", Numbers);

        // Not the ones of the computer, because the numbers must go with the words around them.
        static NumberFormatInfo Numbers => language == Language.Spanish
            ? new NumberFormatInfo { NumberGroupSeparator = ".", NumberDecimalSeparator = "," }
            : NumberFormatInfo.InvariantInfo;
    }
}
