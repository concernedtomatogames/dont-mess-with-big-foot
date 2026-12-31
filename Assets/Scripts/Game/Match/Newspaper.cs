using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// The front page that ends every match, with the best photo of the group or the most embarrassing fall. It spins in
    /// like in an old film, and stays until the player closes it.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(AudioSource))]
    public sealed class Newspaper : MonoBehaviour
    {
        // First everyone sees the van leave, or what happened.
        const float OpensAfter = 3.2f;
        const float SpinTime = 0.75f;
        const float Turns = 3f;
        // Nobody should close it by mistake with the button that they were pressing.
        const float StaysAtLeast = 2.5f;
        // The match ends for everyone when the host leaves, so it gives the others time to read.
        const float HostWaits = 15f;

        /// <summary>The one in the scene, or null.</summary>
        public static Newspaper Current { get; private set; }

        [SerializeField] CameraArt art;
        [SerializeField] RectTransform page;
        [SerializeField] Text headline;
        [SerializeField] RawImage picture;
        [SerializeField] Text caption;
        [SerializeField] Text story;
        [SerializeField] Text ranking;

        Canvas canvas;
        CanvasGroup group;
        AudioSource voice;
        MatchFlow followed;
        float opensAt;
        float tilt;
        bool wasRead;
        float leavesAt;

        /// <summary>While it is, the interact button only closes it.</summary>
        public bool IsOpen => canvas.enabled;

        /// <summary>For the playtests.</summary>
        public string Headline => headline.text;

        public string RankingText => ranking.text;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
            group = page.GetComponent<CanvasGroup>();
            voice = GetComponent<AudioSource>();
            tilt = page.localEulerAngles.z;
        }

        void OnEnable()
        {
            Current = this;
            GameText.LanguageChanged += PrintAgain;
        }

        void OnDisable()
        {
            GameText.LanguageChanged -= PrintAgain;
            if (Current == this)
            {
                Current = null;
            }
        }

        // After PhotoHand has read the buttons, so the press that closes it does nothing else.
        void LateUpdate()
        {
            MatchFlow flow = MatchFlow.Current;
            // For Unity, a match that is gone and no match are the same.
            if (!ReferenceEquals(flow, followed))
            {
                followed = flow;
                wasRead = false;
                leavesAt = 0f;
                Close();
            }

            if (flow == null || !flow.IsOver || wasRead)
            {
                return;
            }

            if (opensAt <= 0f)
            {
                opensAt = Time.time + OpensAfter;
            }

            float age = Time.time - opensAt;
            if (age < 0f)
            {
                return;
            }

            if (!canvas.enabled)
            {
                canvas.enabled = true;
                Print(flow);
                Effects.Play(voice, art.paperSlide, 1f);
            }

            Animate(age);
            ShowPicture(flow);
            if (age >= StaysAtLeast)
            {
                WaitForButton();
            }
        }

        void PrintAgain()
        {
            if (canvas.enabled)
            {
                Print(followed);
            }
        }

        void Print(MatchFlow flow)
        {
            ProofMeter meter = ProofMeter.Current;
            bool won = flow.Stage == MatchStage.Won;
            headline.text = won ? GameText.Win : GameText.Loss;
            story.text = won ? GameText.Proof(meter.Count, meter.Points) : GameText.Of(flow.Why, meter.Points, meter.Target);
            int who = won ? FrontPage.Current.SlotOf(meter.Best.Author) : FrontPage.Current.WorstFallOf;
            bool hasPicture = won ? meter.Count > 0 : FrontPage.Current.WorstFall != 0;
            caption.text = !hasPicture ? "" : won ? GameText.PhotoBy(who) : GameText.FallOf(who);

            var lines = new List<string>();
            foreach (FrontPage.Place place in FrontPage.Current.Ranking(meter))
            {
                lines.Add($"{lines.Count + 1}.  {GameText.Photographer(place.Slot)}  {GameText.Number(place.Points)}");
            }

            ranking.text = lines.Count > 0 ? string.Join("\n", lines) : GameText.NoPhotos;
        }

        // The image may still be on its way.
        void ShowPicture(MatchFlow flow)
        {
            ulong id = flow.Stage == MatchStage.Won ? ProofMeter.Current.Best.Id : FrontPage.Current.WorstFall;
            if (picture.texture == null && id != 0)
            {
                picture.texture = PhotoAlbum.PrintOf(art, new PhotoInfo { Id = id }).Picture;
            }

            picture.enabled = picture.texture != null;
        }

        void Animate(float age)
        {
            float share = Mathf.Clamp01(age / SpinTime);
            float eased = 1f - (1f - share) * (1f - share) * (1f - share);
            group.alpha = share * 5f;
            page.localScale = Vector3.one * Mathf.Lerp(0.05f, 1f, eased);
            page.localRotation = Quaternion.Euler(0f, 0f, tilt - 360f * Turns * (1f - eased));
        }

        void WaitForButton()
        {
            Photographer me = Photographer.Local;
            if (me == null)
            {
                return;
            }

            PlayerControls controls = me.Movement.Controls;
            if (leavesAt <= 0f && controls.Interact.WasPressedThisFrame())
            {
                leavesAt = Time.time + (me.IsServer ? HostWaits : 0f);
                FrontPage.Current.Read();
            }

            bool goesHome = Studio.Current != null && Studio.Current.IsHome;
            if (goesHome && leavesAt > 0f)
            {
                if (me.IsServer && (Time.time >= leavesAt || FrontPage.Current.WasReadByEveryone))
                {
                    // It takes everyone, and this page closes when the match disappears.
                    me.NetworkManager.GetComponent<MatchLoop>().GoToStudio();
                    return;
                }

                Say(controls, GameText.WaitForOthers);
                return;
            }

            if (leavesAt > 0f && (Time.time >= leavesAt || (me.IsServer && me.NetworkManager.ConnectedClientsIds.Count <= 1)))
            {
                wasRead = true;
                Close();
                me.NetworkManager.GetComponent<Session>().Leave();
            }
            else
            {
                Say(controls, leavesAt > 0f ? GameText.WaitForOthers : goesHome ? GameText.BackToStudio : GameText.BackToMenu);
            }
        }

        static void Say(PlayerControls controls, string words)
        {
            if (Prompt.Current != null)
            {
                Prompt.Current.Show(controls.NameOf(controls.Interact), words, true);
            }
        }

        void Close()
        {
            canvas.enabled = false;
            opensAt = 0f;
            picture.texture = null;
        }
    }
}
