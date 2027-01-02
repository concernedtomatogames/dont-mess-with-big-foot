using System.Collections;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace DontMess.Playtest
{
    /// <summary>A list of steps for the bot, with what must be true after them.</summary>
    [NoAutoStaticsCleanup] // The list never changes.
    public abstract class Scenario
    {
        /// <summary>Every scenario, by the name used in "Tools/playtest.ps1 -Scenario name".</summary>
        public static readonly IReadOnlyDictionary<string, Scenario> All = new Dictionary<string, Scenario>
        {
            ["controls"] = new ControlsScenario(),
            ["menu"] = new MenuScenario(),
            ["bug-report"] = new BugReportScenario(),
            ["online"] = new OnlineScenario(),
            ["join"] = new JoinScenario(),
            ["circles"] = new CirclesScenario(),
            ["move"] = new MoveScenario(),
            ["wheelchair"] = new WheelchairScenario(),
            ["forest-tour"] = new ForestTourScenario(),
            ["bigfoot"] = new BigFootScenario(),
            ["bigfoot-moves"] = new BigFootMovesScenario(),
            ["wander"] = new WanderScenario(),
            ["first-walks"] = new FirstWalksScenario(),
            ["routine"] = new RoutineScenario(),
            ["gather"] = new GatherScenario(),
            ["pit"] = new PitScenario(),
            ["yogurt"] = new YogurtScenario(),
            ["special-yogurt"] = new SpecialYogurtScenario(),
            ["chase"] = new ChaseScenario(),
            ["sound"] = new SoundScenario(),
            ["lake"] = new LakeScenario(),
            ["swim"] = new SwimScenario(false),
            ["river"] = new SwimScenario(true),
            ["day"] = new DayScenario(),
            ["clock"] = new ClockScenario(),
            ["weather"] = new WeatherScenario(),
            ["exit"] = new ExitScenario(),
            ["photo"] = new PhotoScenario(),
            ["photos-shared"] = new SharedPhotosScenario(),
            ["photos-late"] = new LatePhotosScenario(),
            ["photo-and-bank"] = new PhotoAndBankScenario(),
            ["ruined-photos"] = new RuinedPhotosScenario(),
            ["arrival"] = new ArrivalScenario(),
            ["scared"] = new ScaredScenario(),
            ["core-loop"] = new CoreLoopScenario(),
            ["full-match"] = new FullMatchScenario(true),
            ["full-match-loss"] = new FullMatchScenario(false),
            ["camera-care"] = new CameraCareScenario(),
            ["finale"] = new FinaleScenario(),
            ["berserk"] = new BerserkScenario(),
            ["loss"] = new LossScenario(true),
            ["no-cameras"] = new LossScenario(false),
            ["light"] = new LightScenario(),
            ["studio"] = new StudioScenario(),
            ["character"] = new CharacterScenario(false),
            ["character-crowd"] = new CharacterScenario(true),
            ["packing"] = new PackingScenario(),
            ["progression"] = new ProgressionScenario(false),
            ["progression-restart"] = new ProgressionScenario(true),
            ["voice"] = new VoiceScenario(),
            ["dog"] = new DogScenario(),
            ["distractions"] = new DistractionsScenario(),
            ["first-notes"] = new FirstNotesScenario(),
        };

        /// <summary>Real seconds. A bot that gets stuck fails when they run out.</summary>
        public virtual float TimeLimit => 60f;

        /// <summary>
        /// True if Bigfoot lives his own life from the start. Otherwise he stays at his door and notices nobody, so he
        /// doesn't bother the bots.
        /// </summary>
        public virtual bool BigFootIsFree => false;

        /// <summary>The same for his dog. Otherwise it stays next to his door, doesn't bark at the bots and he doesn't pet it.</summary>
        public virtual bool DogIsFree => false;

        /// <summary>
        /// True if the day goes by. Otherwise it is always 8:30 a.m., so every run has the same light, unless the level starts later
        /// or the command line says another hour.
        /// </summary>
        public virtual bool ClockRuns => false;

        /// <summary>True if the bots play with the menu. Otherwise it isn't there.</summary>
        public virtual bool UsesMenu => false;

        /// <summary>A match opened from the menu begins in the studio, as for everyone who plays.</summary>
        public virtual bool UsesStudio => false;

        /// <summary>The match begins with the van on the road. In the others everyone stands next to it at once.</summary>
        public virtual bool ShowsArrival => false;

        /// <summary>The notes of the first match are there. Every run is the first match of its bots.</summary>
        public virtual bool ShowsNotes => false;

        /// <summary>
        /// Yield null to wait a frame, or another IEnumerator to run it to the end. A failed check ends the scenario.
        /// </summary>
        public abstract IEnumerator Run(PlaytestRunner test);
    }
}
