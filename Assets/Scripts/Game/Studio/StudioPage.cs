using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// What the menu shows in the studio: who is there, the level, the photo wall and the albums. The photos
    /// hang in <see cref="StudioRoom"/>, and the rest is on the screen. <see cref="Menu"/> goes from one page to another.
    /// </summary>
    public sealed class StudioPage : MonoBehaviour
    {
        [Header("Studio")]
        [SerializeField] MenuOption levelRow;
        [SerializeField] Text levelNote;
        [Tooltip("Only the host can press it.")]
        [SerializeField] Button goButton;
        [SerializeField] Text goLabel;
        [SerializeField] Text people;
        [Tooltip("From the best photo to the worst.")]
        [SerializeField] RawImage[] frames;
        [SerializeField] Text[] frameLabels;
        [SerializeField] GameObject emptyWall;

        [Header("Albums")]
        [Tooltip("One for each album, in the order of Albums.All.")]
        [SerializeField] Text[] albumNames;
        [SerializeField] Text[] albumRewards;
        [SerializeField] GameObject[] albumStamps;

        public Button GoButton => goButton;

        void Awake() => levelRow.Chosen += index => Studio.Current.Choose(index + 1);

        /// <summary>Call it when one of its pages opens.</summary>
        public void Write()
        {
            for (int i = 0; i < Albums.All.Count; i++)
            {
                Album album = Albums.All[i];
                AlbumPhoto[] photos = Progress.Player.PhotosOf(album);
                int there = photos.Count(one => one != null);
                bool complete = there == photos.Length;
                albumNames[i].text = GameText.Of(album) + "  " + there + " / " + photos.Length;
                albumStamps[i].SetActive(complete);
                albumRewards[i].text = complete ? GameText.Of(album.Reward) : GameText.AlbumNeeds(album);
            }
        }

        // The others come and go while the page is open.
        void Update()
        {
            Studio studio = Studio.Current;
            if (studio == null || !studio.IsOpen)
            {
                return;
            }

            goButton.interactable = studio.IsServer;
            levelRow.Show(Enumerable.Range(1, studio.Levels).Select(GameText.Level).ToArray(), studio.Level - 1);
            levelRow.interactable = studio.IsServer && studio.Levels > 1;
            levelNote.text = studio.Levels < GroupProgress.LevelCount && studio.Level == studio.Levels
                ? GameText.AboutLevel(studio.Level) + " " + GameText.WinForNextLevel
                : GameText.AboutLevel(studio.Level);
            goLabel.text = studio.IsServer ? GameText.ContinueToTheBags : GameText.HostDecides;
            people.text = string.Join("     ", Enumerable.Range(0, studio.Count).Select(i =>
                GameText.NameOf(studio[i].Name, studio[i].Slot) + ": " + GameText.Of(CameraModel.Of(studio[i].Camera).Item)));

            emptyWall.SetActive(studio.Wall.Count == 0);
            for (int i = 0; i < frames.Length; i++)
            {
                bool hangs = i < studio.Wall.Count;
                frames[i].transform.parent.gameObject.SetActive(hangs);
                if (hangs)
                {
                    Studio.Frame photo = studio.Wall[i];
                    frames[i].texture = photo.Picture;
                    frameLabels[i].text = GameText.Number(photo.Points) + "\n" + photo.Photographer;
                }
            }
        }
    }
}
