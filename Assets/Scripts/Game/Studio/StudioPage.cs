using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// What the menu shows in the studio: who is there, the camera of this player, the photo wall and the albums. Until the
    /// studio has a model of its own, it is a board over the forest. <see cref="Menu"/> goes from one page to another.
    /// </summary>
    public sealed class StudioPage : MonoBehaviour
    {
        [Header("Studio")]
        [SerializeField] MenuOption cameraRow;
        [SerializeField] Text cameraNote;
        [SerializeField] MenuOption skinRow;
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

        List<CameraModel> cameras;
        List<Unlock> skins;

        public Button GoButton => goButton;

        public GameObject First => goButton.interactable ? goButton.gameObject : cameraRow.gameObject;

        void Awake()
        {
            cameraRow.Chosen += index =>
            {
                Progress.Player.Choose(cameras[index].Item);
                Progress.Player.Save();
                if (Studio.Current != null)
                {
                    Studio.Current.Take(cameras[index].Kind);
                }

                WriteCamera();
            };
            skinRow.Chosen += index =>
            {
                Progress.Player.Choose(skins[index]);
                Progress.Player.Save();
                WriteCamera();
            };
            levelRow.Chosen += index => Studio.Current.Choose(index + 1);
        }

        /// <summary>Call it when one of its pages opens.</summary>
        public void Write()
        {
            WriteCamera();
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

        void WriteCamera()
        {
            cameras = CameraModel.All.Where(one => Progress.Player.Has(one.Item)).ToList();
            CameraModel mine = CameraModel.Of(CameraModel.Chosen);
            cameraRow.Show(cameras.ConvertAll(one => GameText.Of(one.Item)), Mathf.Max(0, cameras.IndexOf(mine)));
            cameraRow.interactable = cameras.Count > 1;
            cameraNote.text = GameText.About(mine.Kind);
            skins = Unlocks.All.Where(one => one.Kind == UnlockKind.CameraSkin && Progress.Player.Has(one)).ToList();
            skinRow.Show(skins.ConvertAll(GameText.Of), Mathf.Max(0, skins.IndexOf(CameraSkins.ItemOf(CameraSkins.Chosen))));
            skinRow.interactable = skins.Count > 1;
        }

        // The others come, go and change their camera while the page is open.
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
            goLabel.text = studio.IsServer ? GameText.ToTheForest : GameText.HostDecides;
            people.text = string.Join("     ", Enumerable.Range(0, studio.Count).Select(i =>
                GameText.Photographer(studio[i].Slot) + ": " + GameText.Of(CameraModel.Of(studio[i].Camera).Item)));

            emptyWall.SetActive(studio.Wall.Count == 0);
            for (int i = 0; i < frames.Length; i++)
            {
                bool hangs = i < studio.Wall.Count;
                frames[i].transform.parent.gameObject.SetActive(hangs);
                if (hangs)
                {
                    Studio.Frame photo = studio.Wall[i];
                    frames[i].texture = photo.Picture;
                    frameLabels[i].text = GameText.Number(photo.Points) + "\n" + GameText.Photographer(photo.Slot);
                }
            }
        }
    }
}
