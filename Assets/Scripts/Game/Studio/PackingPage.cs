using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// What the menu shows before the van leaves: each player chooses one of their cameras, what they wear and three distractions, and sees what
    /// the others bring. A card for each thing says what it is good for. <see cref="Menu"/> opens it.
    /// </summary>
    public sealed class PackingPage : MonoBehaviour
    {
        /// <summary>A camera or a distraction. A click on it takes it.</summary>
        [Serializable]
        struct Card
        {
            public Button button;
            public Text title;
            public Text note;
            [Tooltip("The stamp of what they take.")]
            public GameObject stamp;
            public Text stampLabel;
        }

        /// <summary>What someone in the group brings.</summary>
        [Serializable]
        struct Line
        {
            public GameObject root;
            public Text photographer;
            public Text camera;
            [Tooltip("One for each slot.")]
            public Image[] bag;
            public GameObject ready;
        }

        [SerializeField] DistractionArt art;
        [SerializeField] MenuOption cameraRow;
        [SerializeField] MenuOption skinRow;
        [SerializeField] MenuOption outfitRow;
        [Tooltip("One for each slot.")]
        [SerializeField] MenuOption[] slotRows;
        [SerializeField] Button readyButton;
        [SerializeField] Text readyLabel;
        [SerializeField] Button backButton;
        [SerializeField] Text backLabel;
        [Tooltip("In the order of CameraModel.All.")]
        [SerializeField] Card[] cameraCards;
        [Tooltip("In the order of DistractionKind, without None.")]
        [SerializeField] Card[] distractionCards;
        [Tooltip("One for each place in the group.")]
        [SerializeField] Line[] lines;

        List<CameraModel> cameras;
        List<Unlock> skins;
        List<Unlock> outfits;
        // Where the next card goes.
        int nextSlot;

        public Button BackButton => backButton;

        public GameObject First => (cameraRow.interactable ? cameraRow : slotRows[0]).gameObject;

        static IEnumerable<DistractionKind> Kinds => Enumerable.Range(0, (int)DistractionKind.Treat).Select(KindOf);

        static DistractionKind KindOf(int index) => (DistractionKind)((int)DistractionKind.Toy + index);

        void Awake()
        {
            cameraRow.Chosen += index => Take(cameras[index].Item);
            skinRow.Chosen += index => Take(skins[index]);
            outfitRow.Chosen += index => Take(outfits[index]);
            for (int i = 0; i < slotRows.Length; i++)
            {
                int slot = i;
                slotRows[i].Chosen += index => Put(slot, KindOf(index));
            }

            for (int i = 0; i < cameraCards.Length; i++)
            {
                CameraModel model = CameraModel.All[i];
                cameraCards[i].button.onClick.AddListener(() => Take(model.Item));
            }

            for (int i = 0; i < distractionCards.Length; i++)
            {
                DistractionKind kind = KindOf(i);
                distractionCards[i].button.onClick.AddListener(() => Put(nextSlot, kind));
            }

            readyButton.onClick.AddListener(GetReady);
        }

        void OnEnable() => GameText.LanguageChanged += WriteAgain;

        void OnDisable() => GameText.LanguageChanged -= WriteAgain;

        // Also called in the main menu, where there is no bag yet.
        void WriteAgain()
        {
            if (Studio.Current != null && Studio.Current.IsPacking)
            {
                WriteMine();
            }
        }

        void Take(Unlock item)
        {
            Progress.Player.Choose(item);
            Keep();
        }

        void Put(int slot, DistractionKind kind)
        {
            DistractionSet bag = Progress.Player.Bag;
            bag[slot] = kind;
            nextSlot = (slot + 1) % DistractionSet.Slots;
            Progress.Player.Pack(bag);
            Keep();
        }

        void Keep()
        {
            Progress.Player.Save();
            Studio.Current.Bring();
            WriteMine();
        }

        void GetReady()
        {
            Studio studio = Studio.Current;
            if (!studio.TryGetMe(out Studio.Member me))
            {
                return;
            }

            // The host has the keys of the van.
            if (me.IsReady && studio.IsServer)
            {
                studio.Leave();
            }
            else
            {
                studio.SetReady(!me.IsReady);
            }
        }

        /// <summary>Call it when the page opens.</summary>
        public void Write()
        {
            nextSlot = 0;
            if (!Progress.Player.Bag.IsFull)
            {
                // The first time. They get what the page shows, also if they change nothing.
                Progress.Player.Pack(DistractionSet.ForPlace(Studio.Current.TryGetMe(out Studio.Member me) ? me.Slot : 0));
                Progress.Player.Save();
                Studio.Current.Bring();
            }

            WriteMine();
            WriteGroup();
        }

        void WriteMine()
        {
            PlayerProgress mine = Progress.Player;
            CameraModel chosen = CameraModel.Of(CameraModel.Chosen);
            cameras = CameraModel.All.Where(one => mine.Has(one.Item)).ToList();
            cameraRow.Show(cameras.ConvertAll(one => GameText.Of(one.Item)), Mathf.Max(0, cameras.IndexOf(chosen)));
            cameraRow.interactable = cameras.Count > 1;
            for (int i = 0; i < cameraCards.Length; i++)
            {
                CameraModel model = CameraModel.All[i];
                bool has = mine.Has(model.Item);
                Card card = cameraCards[i];
                card.button.interactable = has;
                card.title.text = GameText.Of(model.Item);
                card.note.text = has ? GameText.About(model.Kind) : NeedsFor(model.Item);
                card.stamp.SetActive(model == chosen);
                card.stampLabel.text = GameText.Packed;
            }

            skins = Unlocks.All.Where(one => one.Kind == UnlockKind.CameraSkin && mine.Has(one)).ToList();
            skinRow.Show(skins.ConvertAll(GameText.Of), Mathf.Max(0, skins.IndexOf(CameraSkins.ItemOf(CameraSkins.Chosen))));
            skinRow.interactable = skins.Count > 1;

            outfits = Unlocks.All.Where(one => one.Kind == UnlockKind.Outfit && mine.Has(one)).ToList();
            outfitRow.Show(outfits.ConvertAll(GameText.Of), Mathf.Max(0, outfits.IndexOf(Outfits.ItemOf(Outfits.Chosen))));
            outfitRow.interactable = outfits.Count > 1;

            DistractionSet bag = mine.Bag;
            string[] names = Kinds.Select(GameText.NameOf).ToArray();
            for (int slot = 0; slot < slotRows.Length; slot++)
            {
                slotRows[slot].Show(names, bag[slot] - DistractionKind.Toy);
            }

            for (int i = 0; i < distractionCards.Length; i++)
            {
                DistractionKind kind = KindOf(i);
                int count = bag.CountOf(kind);
                Card card = distractionCards[i];
                card.title.text = GameText.NameOf(kind);
                card.note.text = GameText.About(kind);
                card.stamp.SetActive(count > 0);
                card.stampLabel.text = count > 1 ? GameText.PackedTimes(count) : GameText.Packed;
            }
        }

        /// <summary>Why they can't take this camera yet.</summary>
        static string NeedsFor(Unlock item)
        {
            Album album = Albums.All.First(one => one.Reward == item);
            AlbumPhoto[] photos = Progress.Player.PhotosOf(album);
            return GameText.NeedsAlbum(album, photos.Count(one => one != null), photos.Length);
        }

        // The others come, go and change their minds while the page is open.
        void Update()
        {
            if (Studio.Current != null && Studio.Current.IsPacking)
            {
                WriteGroup();
            }
        }

        void WriteGroup()
        {
            Studio studio = Studio.Current;
            for (int i = 0; i < lines.Length; i++)
            {
                Line line = lines[i];
                bool there = i < studio.Count;
                line.root.SetActive(there);
                if (!there)
                {
                    continue;
                }

                Studio.Member member = studio[i];
                line.photographer.text = GameText.Photographer(member.Slot);
                line.camera.text = GameText.Of(CameraModel.Of(member.Camera).Item);
                line.ready.SetActive(member.IsReady);
                for (int slot = 0; slot < line.bag.Length; slot++)
                {
                    Sprite picture = member.Bag[slot] == DistractionKind.None ? null : art.Of(member.Bag[slot]).picture;
                    line.bag[slot].sprite = picture;
                    line.bag[slot].enabled = picture != null;
                }
            }

            bool isReady = studio.TryGetMe(out Studio.Member me) && me.IsReady;
            readyLabel.text = studio.Count == 1 ? GameText.ToTheForest
                : !isReady ? GameText.Ready
                : studio.IsServer ? GameText.LeaveWithoutWaiting : GameText.NotReady;
            // Only the host can take everyone back to the wall, so for the others it is the way out.
            backLabel.text = studio.IsServer ? GameText.Back : GameText.LeaveGroup;
        }
    }
}
