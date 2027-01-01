using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DontMess
{
    public enum MenuPage
    {
        /// <summary>The menu is closed.</summary>
        None,
        Main,
        Join,
        Connecting,
        Pause,
        /// <summary>Leads to the next three, which have the settings.</summary>
        Settings,
        GameSettings,
        ScreenSettings,
        ControlSettings,
        /// <summary>Which button does what.</summary>
        Controls,
        /// <summary>Between two matches.</summary>
        Studio,
        Albums,
        /// <summary>Who the player is, and their color and their name.</summary>
        Character,
        /// <summary>What their character wears.</summary>
        Clothes,
        /// <summary>Everyone chooses what to take, and the van leaves.</summary>
        Packing,
    }

    /// <summary>
    /// Hosts, joins and leaves matches, and changes the preferences. During a match it opens over the game, which goes on.
    /// Its looks are for now: 3.19 makes the final ones.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(AudioSource))]
    public sealed class Menu : MonoBehaviour
    {
        const string AnyAddress = "0.0.0.0";

        /// <summary>The one in the scene, or null.</summary>
        public static Menu Current { get; private set; }

        [SerializeField] Session session;
        [SerializeField] CameraArt art;
        [Tooltip("Where the camera is while there is no match.")]
        [SerializeField] Transform view;
        [Tooltip("Where it is between two matches.")]
        [SerializeField] StudioRoom room;
        [Tooltip("What reads the mouse, the keyboard and the gamepad for the menu. It is off while the menu is closed.")]
        [SerializeField] GameObject events;

        [Header("Pages")]
        [SerializeField] GameObject title;
        [SerializeField] GameObject mainPage;
        [SerializeField] GameObject joinPage;
        [SerializeField] GameObject connectingPage;
        [SerializeField] GameObject pausePage;
        [SerializeField] GameObject settingsPage;
        [SerializeField] GameObject gameSettingsPage;
        [SerializeField] GameObject screenSettingsPage;
        [SerializeField] GameObject controlSettingsPage;
        [SerializeField] ControlsPage controlsPage;

        [Header("Main")]
        [SerializeField] Button hostButton;
        [SerializeField] Button joinButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button quitButton;

        [Header("Join")]
        [SerializeField] InputField addressField;
        [SerializeField] Text addressLabel;
        [SerializeField] Button connectButton;
        [SerializeField] Button joinBackButton;
        [SerializeField] Button cancelButton;
        [SerializeField] Text connectingLabel;

        [Header("Pause")]
        [SerializeField] Button resumeButton;
        [SerializeField] Button pauseSettingsButton;
        [SerializeField] Button leaveButton;
        [SerializeField] GameObject hostAddress;
        [SerializeField] Text hostAddressLabel;

        [Header("Settings")]
        [SerializeField] SettingRows rows;
        [SerializeField] Button gameSettingsButton;
        [SerializeField] Button screenSettingsButton;
        [SerializeField] Button controlSettingsButton;
        [SerializeField] Button resetButton;
        [SerializeField] Button controlsButton;
        [Tooltip("The ones that go back from the settings and from each of their pages.")]
        [SerializeField] Button[] settingsBackButtons;

        [Header("Studio")]
        [SerializeField] StudioPage studio;
        [SerializeField] GameObject studioPage;
        [SerializeField] PackingPage packing;
        [SerializeField] GameObject packingPage;
        [SerializeField] GameObject albumsPage;
        [SerializeField] CharacterPage character;
        [SerializeField] GameObject characterPage;
        [SerializeField] GameObject clothesPage;
        [SerializeField] Button characterButton;
        [SerializeField] Button albumsButton;
        [SerializeField] Button studioSettingsButton;
        [SerializeField] Button studioLeaveButton;
        [SerializeField] Button albumsBackButton;
        [SerializeField] GameObject studioAddress;
        [SerializeField] Text studioAddressLabel;

        [Header("Messages")]
        [SerializeField] GameObject message;
        [SerializeField] Text messageLabel;

        Canvas canvas;
        AudioSource voice;
        EventSystem system;
        InputSystemUIInputModule input;
        PlayerControls paused;
        SessionStatus? known;
        string listenAddress = AnyAddress;
        bool takesCursor = true;
        bool skipsStudio;
        bool introducesCharacter = true;
        float viewAngle;
        bool suspended;
        // The page of the studio that the group was on, or None in the forest.
        MenuPage groupPage;
        // The levels that they could choose the last time, or 0 before they have seen any.
        int knownLevels;

        public MenuPage Page { get; private set; }

        static bool IsInStudio => Studio.Current != null && Studio.Current.IsOpen;

        static MenuPage PageOfTheGroup => !IsInStudio ? MenuPage.None : Studio.Current.IsPacking ? MenuPage.Packing : MenuPage.Studio;

        /// <summary>The controls page wants the next button for itself, whatever it is.</summary>
        public bool IsWaitingForAButton => controlsPage.IsBusy;

        /// <summary>What it says to the player, or nothing.</summary>
        public string Message => message.activeSelf ? messageLabel.text : "";

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            voice = GetComponent<AudioSource>();
            system = events.GetComponent<EventSystem>();
            input = events.GetComponent<InputSystemUIInputModule>();
            viewAngle = Camera.main.fieldOfView;

            hostButton.onClick.AddListener(Host);
            joinButton.onClick.AddListener(() => Open(MenuPage.Join));
            settingsButton.onClick.AddListener(() => Open(MenuPage.Settings));
            quitButton.onClick.AddListener(Quit);
            connectButton.onClick.AddListener(Join);
            addressField.onSubmit.AddListener(_ => Join());
            joinBackButton.onClick.AddListener(Back);
            cancelButton.onClick.AddListener(Back);
            resumeButton.onClick.AddListener(Back);
            pauseSettingsButton.onClick.AddListener(() => Open(MenuPage.Settings));
            leaveButton.onClick.AddListener(session.Leave);
            gameSettingsButton.onClick.AddListener(() => Open(MenuPage.GameSettings));
            screenSettingsButton.onClick.AddListener(() => Open(MenuPage.ScreenSettings));
            controlSettingsButton.onClick.AddListener(() => Open(MenuPage.ControlSettings));
            controlsButton.onClick.AddListener(() => Open(MenuPage.Controls));
            resetButton.onClick.AddListener(ResetSettings);
            studio.GoButton.onClick.AddListener(() => Studio.Current.Pack(true));
            packing.BackButton.onClick.AddListener(StopPacking);
            albumsButton.onClick.AddListener(() => Open(MenuPage.Albums));
            characterButton.onClick.AddListener(() => Open(MenuPage.Character));
            character.ClothesButton.onClick.AddListener(() => Open(MenuPage.Clothes));
            character.DoneButton.onClick.AddListener(Back);
            character.ClothesBackButton.onClick.AddListener(Back);
            character.ClothesDoneButton.onClick.AddListener(() => Open(MenuPage.Studio));
            studioSettingsButton.onClick.AddListener(() => Open(MenuPage.Settings));
            studioLeaveButton.onClick.AddListener(session.Leave);
            albumsBackButton.onClick.AddListener(Back);
            foreach (Button one in settingsBackButtons)
            {
                one.onClick.AddListener(Back);
            }

            addressField.text = OnlineMatch.IsAvailable ? "" : Session.LocalAddress;
            Preferences.Load();
            Show(MenuPage.None);
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>
        /// For the bots: it doesn't take the mouse of whoever uses the computer, and only accepts players of the same
        /// computer, so the firewall doesn't ask.
        /// </summary>
        public void StayOutOfTheWay(bool usesStudio)
        {
            takesCursor = false;
            skipsStudio = !usesStudio;
            introducesCharacter = false;
            listenAddress = Session.LocalAddress;
        }

        /// <summary>For the bot that checks what somebody new sees.</summary>
        public void IntroduceCharacter() => introducesCharacter = true;

        bool IsWriting => addressField.isFocused || character.IsWriting;

        void Update()
        {
            if (session.State != known)
            {
                known = session.State;
                Follow(session.State);
            }

            if (PageOfTheGroup != groupPage)
            {
                // Whatever they were doing, it is time to pack, the van leaves or the match is over.
                groupPage = PageOfTheGroup;
                if (session.State == SessionStatus.Playing)
                {
                    paused = null;
                    // Somebody new meets the characters first.
                    Show(groupPage == MenuPage.Studio && introducesCharacter && !Progress.Player.HasChosenCharacter ? MenuPage.Character : groupPage);
                }
            }

            TellAboutLevels();
            if (suspended || controlsPage.IsBusy)
            {
                return;
            }

            // WASD would leave the field in the middle of a word.
            system.sendNavigationEvents = !IsWriting;

            Photographer me = Photographer.Local;
            PlayerControls controls = me != null ? me.Movement.Controls : null;
            if (IsWriting && input.cancel.action.WasPressedThisFrame())
            {
                // With a gamepad there is no other way out of a field.
                addressField.DeactivateInputField();
                character.StopWriting();
            }
            else if (Page == MenuPage.None)
            {
                if (session.State == SessionStatus.Playing && controls != null && controls.Pause.WasPressedThisFrame())
                {
                    paused = controls;
                    paused.SetPaused(true);
                    Open(MenuPage.Pause);
                }
            }
            else if (!IsWriting
                && (input.cancel.action.WasPressedThisFrame() || (controls != null && controls.Pause.WasPressedThisFrame())))
            {
                Back();
            }
        }

        // Only the host's files know the levels, so the number can arrive after the page is open.
        void TellAboutLevels()
        {
            if (session.State != SessionStatus.Playing)
            {
                knownLevels = 0;
            }
            else if (Page == MenuPage.Studio && Studio.Current.Levels != knownLevels)
            {
                bool isNew = knownLevels > 0 && Studio.Current.Levels > knownLevels;
                knownLevels = Studio.Current.Levels;
                if (isNew)
                {
                    Say(GameText.NewLevel(knownLevels));
                }
            }
        }

        // After the game had its say, because the player's view is gone but its last place isn't.
        void LateUpdate()
        {
            if (Camera.main == null)
            {
                return;
            }

            if (session.State == SessionStatus.Playing && IsInStudio)
            {
                room.Look(Camera.main, Page);
                return;
            }

            room.Leave();
            if (session.State != SessionStatus.Playing)
            {
                Camera.main.transform.SetPositionAndRotation(view.position, view.rotation);
                Camera.main.fieldOfView = viewAngle;
            }
        }

        void Follow(SessionStatus state)
        {
            switch (state)
            {
                case SessionStatus.Playing:
                    Show(MenuPage.None);
                    break;
                case SessionStatus.Connecting:
                    Show(MenuPage.Connecting);
                    break;
                default:
                    paused = null;
                    // Whoever wrote a wrong address or code wants to correct it.
                    Show(session.End is SessionEnd.CouldNotConnect or SessionEnd.Full or SessionEnd.WrongCode ? MenuPage.Join : MenuPage.Main);
                    Say(GameText.Of(session.End));
                    break;
            }
        }

        void Open(MenuPage page)
        {
            Effects.Play(voice, art.paperSlide, 0.5f);
            Show(page);
        }

        // For whoever isn't the host, the button says that they leave the group.
        void StopPacking()
        {
            if (Studio.Current.IsServer)
            {
                Studio.Current.Pack(false);
            }
            else
            {
                session.Leave();
            }
        }

        void Back()
        {
            switch (Page)
            {
                case MenuPage.Join:
                    Open(MenuPage.Main);
                    break;
                case MenuPage.Connecting:
                    session.Leave();
                    break;
                case MenuPage.Pause:
                    Open(MenuPage.None);
                    break;
                case MenuPage.Settings:
                    PlayerPrefs.Save();
                    Open(IsInStudio ? MenuPage.Studio : session.State == SessionStatus.Playing ? MenuPage.Pause : MenuPage.Main);
                    break;
                case MenuPage.GameSettings or MenuPage.ScreenSettings or MenuPage.ControlSettings:
                    PlayerPrefs.Save();
                    Open(MenuPage.Settings);
                    break;
                case MenuPage.Clothes:
                    Open(MenuPage.Character);
                    break;
                case MenuPage.Albums or MenuPage.Character:
                    Open(MenuPage.Studio);
                    break;
                case MenuPage.Packing when Studio.Current.IsServer:
                    StopPacking();
                    break;
                case MenuPage.Controls:
                    PlayerPrefs.Save();
                    Open(MenuPage.ControlSettings);
                    break;
            }
        }

        void Show(MenuPage page)
        {
            Page = page;
            Say("");
            bool open = page != MenuPage.None;
            canvas.enabled = open;
            MenuEvents.Set(events, open && !suspended);
            // During a match, the proof meter is in its place.
            title.SetActive(page is MenuPage.Main or MenuPage.Join or MenuPage.Connecting);
            mainPage.SetActive(page == MenuPage.Main);
            joinPage.SetActive(page == MenuPage.Join);
            connectingPage.SetActive(page == MenuPage.Connecting);
            pausePage.SetActive(page == MenuPage.Pause);
            settingsPage.SetActive(page == MenuPage.Settings);
            gameSettingsPage.SetActive(page == MenuPage.GameSettings);
            screenSettingsPage.SetActive(page == MenuPage.ScreenSettings);
            controlSettingsPage.SetActive(page == MenuPage.ControlSettings);
            controlsPage.gameObject.SetActive(page == MenuPage.Controls);
            studioPage.SetActive(page == MenuPage.Studio);
            albumsPage.SetActive(page == MenuPage.Albums);
            packingPage.SetActive(page == MenuPage.Packing);
            characterPage.SetActive(page == MenuPage.Character);
            clothesPage.SetActive(page == MenuPage.Clothes);
            if (page is MenuPage.Character or MenuPage.Clothes)
            {
                character.Write();
            }
            else
            {
                character.Close();
            }

            if (page == MenuPage.Packing)
            {
                packing.Write();
            }

            if (page is MenuPage.Studio or MenuPage.Albums)
            {
                studio.Write();
                WriteAddress(studioAddress, studioAddressLabel);
            }

            if (!open && paused != null)
            {
                paused.SetPaused(false);
                paused = null;
            }

            if (page is MenuPage.GameSettings or MenuPage.ScreenSettings or MenuPage.ControlSettings)
            {
                rows.Write();
            }

            if (page == MenuPage.Join)
            {
                addressLabel.text = OnlineMatch.IsAvailable ? GameText.CodeOrAddress : GameText.Address;
            }

            if (page == MenuPage.Connecting)
            {
                connectingLabel.text = session.IsOpening ? GameText.Opening : GameText.Connecting;
            }

            if (page == MenuPage.Pause)
            {
                WriteAddress(hostAddress, hostAddressLabel);
            }

            system.SetSelectedGameObject(First(page));
            ShowCursor();
        }

        /// <summary>
        /// While the window of the bugs is open, the mouse and the buttons are for it, and not for the page or the match behind it.
        /// </summary>
        public void Suspend(bool wanted)
        {
            suspended = wanted;
            bool open = Page != MenuPage.None;
            GameObject chosen = system.currentSelectedGameObject;
            MenuEvents.Set(events, open && !suspended);
            if (open && !suspended)
            {
                system.SetSelectedGameObject(chosen != null ? chosen : First(Page));
            }

            Photographer me = Photographer.Local;
            if (me != null && me.Movement.Controls != null)
            {
                me.Movement.Controls.SetPaused(open || suspended);
            }

            ShowCursor();
        }

        void ShowCursor()
        {
            if (takesCursor && known != null)
            {
                bool free = Page != MenuPage.None || suspended;
                Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = free;
            }
        }

        GameObject First(MenuPage page) => page switch
        {
            MenuPage.Main => hostButton.gameObject,
            MenuPage.Join => connectButton.gameObject,
            MenuPage.Connecting => cancelButton.gameObject,
            MenuPage.Pause => resumeButton.gameObject,
            MenuPage.Settings => gameSettingsButton.gameObject,
            MenuPage.GameSettings => FirstOf(gameSettingsPage),
            MenuPage.ScreenSettings => FirstOf(screenSettingsPage),
            MenuPage.ControlSettings => FirstOf(controlSettingsPage),
            MenuPage.Controls => controlsPage.First,
            MenuPage.Studio => (Studio.Current.IsServer ? studio.GoButton : albumsButton).gameObject,
            MenuPage.Packing => packing.First,
            MenuPage.Albums => albumsBackButton.gameObject,
            MenuPage.Character => character.FirstRow,
            MenuPage.Clothes => character.FirstClothesRow,
            _ => null,
        };

        static GameObject FirstOf(GameObject page) => page.GetComponentInChildren<Selectable>().gameObject;

        /// <summary>What friends write to join, if they can.</summary>
        void WriteAddress(GameObject note, Text label)
        {
            note.SetActive(session.Code.Length > 0 || session.HostAddress.Length > 0);
            label.text = session.Code.Length > 0 ? GameText.JoinWith(session.Code) : GameText.JoinAt(session.HostAddress);
        }

        void Say(string words)
        {
            message.SetActive(words.Length > 0);
            messageLabel.text = words;
        }

        void ResetSettings()
        {
            Preferences.ResetAll();
            Effects.Play(voice, art.paperSlide, 0.5f);
            Say(GameText.SettingsRestored);
        }

        void Host()
        {
            session.GetComponent<MatchLoop>().StartsInStudio = !skipsStudio;
            // Without the servers, only the ones in the same network can join.
            if (OnlineMatch.IsAvailable && listenAddress == AnyAddress)
            {
                session.HostOnline();
                return;
            }

            var port = (ushort)LaunchOptions.Current.GetInt("port", Session.DefaultPort);
            if (!session.Host(port, listenAddress))
            {
                Say(GameText.CouldNotHost);
            }
        }

        void Join()
        {
            if (OnlineMatch.IsAvailable && OnlineMatch.IsCode(addressField.text))
            {
                session.JoinByCode(addressField.text);
            }
            else if (!MatchAddress.TryParse(addressField.text, out string address, out ushort port))
            {
                Say(OnlineMatch.IsAvailable ? GameText.BadCode : GameText.BadAddress);
            }
            else if (!session.Join(address, port))
            {
                Say(GameText.Of(SessionEnd.CouldNotConnect));
            }
        }

        static void Quit()
        {
            PlayerPrefs.Save();
            Application.Quit();
        }
    }
}
