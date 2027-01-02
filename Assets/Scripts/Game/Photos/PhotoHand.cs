using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// The photos that a photographer carries, three at most. The host decides who has each one, so two players can't pick up
    /// the same photo.
    /// </summary>
    public sealed class PhotoHand : NetworkBehaviour, IReportsFacts
    {
        public const int MaxPhotos = HeldItems.Photos;

        /// <summary>The side in pixels of the images that travel to the others, about 20 KB each.</summary>
        const int SentSize = 320;
        const int SentQuality = 80;
        const float Reach = 2.9f;
        const float ReachAngle = 28f;

        [SerializeField] CameraArt art;
        [SerializeField] NetworkObject droppedPhoto;

        readonly NetworkList<PhotoInfo> carried = new();
        readonly NetworkVariable<bool> looking = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly List<PhotoPrint> prints = new();
        PhotographerMovement movement;
        CameraInHand cameraInHand;
        PhotographerStun stun;
        DistractionHand distractions;
        uint taken;

        public int Count => carried.Count;

        public PhotoInfo this[int index] => carried[index];

        /// <summary>They are looking at their photos, to choose one, while they hold the button. Everyone knows.</summary>
        public bool IsLooking
        {
            get => looking.Value;
            private set
            {
                if (looking.Value != value)
                {
                    looking.Value = value;
                }
            }
        }

        /// <summary>The chosen photo while looking at them.</summary>
        public int Chosen { get; private set; }

        /// <summary>The photo on the ground that the owner could take now, or null.</summary>
        public DroppedPhoto InReach { get; private set; }

        /// <summary>The owner is at the van with something to deliver.</summary>
        public bool CanBank { get; private set; }

        /// <summary>The number of the last photo that the owner took.</summary>
        public ulong LastTaken => PhotoInfo.MakeId(OwnerClientId, taken);

        /// <summary>The prints of the carried photos, in order.</summary>
        public IReadOnlyList<PhotoPrint> Prints
        {
            get
            {
                prints.Clear();
                for (int i = 0; i < carried.Count; i++)
                {
                    prints.Add(PhotoAlbum.PrintOf(art, carried[i]));
                }

                return prints;
            }
        }

        public static bool IsInUse(ulong id)
        {
            foreach (Photographer one in Photographer.All)
            {
                if (one.TryGetComponent(out PhotoHand hand) && hand.IndexOf(id) >= 0)
                {
                    return true;
                }
            }

            foreach (DroppedPhoto one in DroppedPhoto.All)
            {
                if (one.Photo.Id == id)
                {
                    return true;
                }
            }

            // The newspaper shows the best one, also to whoever joined after it was banked. Or the worst fall.
            return (ProofMeter.Current != null && ProofMeter.Current.Best.Id == id)
                || (FrontPage.Current != null && FrontPage.Current.WorstFall == id)
                || (ScoreFeedback.Current != null && ScoreFeedback.Current.Photo == id);
        }

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            cameraInHand = GetComponent<CameraInHand>();
            stun = GetComponent<PhotographerStun>();
            distractions = GetComponent<DistractionHand>();
        }

        public override void OnNetworkSpawn()
        {
            carried.OnListChanged += OnCarriedChanged;
            if (IsServer && IsOwner)
            {
                NetworkManager.OnClientConnectedCallback += SendAlbum;
            }
        }

        public override void OnNetworkDespawn()
        {
            carried.OnListChanged -= OnCarriedChanged;
            if (IsServer && IsOwner)
            {
                NetworkManager.OnClientConnectedCallback -= SendAlbum;
            }

            if (IsOwner)
            {
                PhotoAlbum.Clear();
            }
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["looking"] = IsLooking.ToString();
            for (int i = 0; i < carried.Count; i++)
            {
                facts["photo" + i] = carried[i].Id + " " + carried[i].Points + " points " + carried[i].Stars + " stars";
            }
        }

        public int IndexOf(ulong id)
        {
            for (int i = 0; i < carried.Count; i++)
            {
                if (carried[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        // Every computer notices each change once.
        void OnCarriedChanged(NetworkListEvent<PhotoInfo> change)
        {
            switch (change.Type)
            {
                case NetworkListEvent<PhotoInfo>.EventType.Add:
                    SyncEvents.Raise("photo " + change.Value.Id + ", move " + change.Value.Moves + ", to player " + OwnerClientId);
                    break;
                case NetworkListEvent<PhotoInfo>.EventType.RemoveAt:
                    SyncEvents.Raise("photo " + change.Value.Id + ", move " + change.Value.Moves + ", away from player " + OwnerClientId);
                    break;
            }

            Chosen = Mathf.Clamp(Chosen, 0, Mathf.Max(0, carried.Count - 1));
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            PhotoAlbum.Update();
            if (stun.IsStunned)
            {
                IsLooking = false;
                InReach = null;
                CanBank = false;
                return;
            }

            PlayerControls controls = movement.Controls;
            bool wantsToLook = controls.Photos.IsPressed() && !cameraInHand.IsRaised && carried.Count > 0 && !distractions.IsHolding;
            if (wantsToLook != IsLooking)
            {
                IsLooking = wantsToLook;
                if (IsLooking)
                {
                    Chosen = WorstOf(carried);
                }

                Effects.PlayAt(art.paperSlide, transform.position + Vector3.up * 1.5f, IsLooking ? 0.5f : 0.3f);
            }

            FindInReach();
            FindVan();
            if (IsLooking)
            {
                Choose(controls);
            }

            if (CanBank && controls.Interact.WasPressedThisFrame())
            {
                BankRpc();
                Effects.PlayAt(art.paperSlide, transform.position + Vector3.up * 1.5f, 0.5f);
            }
            else if (InReach != null && controls.Interact.WasPressedThisFrame())
            {
                PickUpRpc(InReach.Photo.Id, IsLooking ? carried[Chosen].Id : 0);
            }

            ShowPrompt(controls);
        }

        void Choose(PlayerControls controls)
        {
            int step = (controls.Next.WasPressedThisFrame() ? 1 : 0) - (controls.Previous.WasPressedThisFrame() ? 1 : 0);
            Chosen = (Chosen + step + carried.Count) % carried.Count;
            if (controls.Primary.WasPressedThisFrame())
            {
                DropRpc(carried[Chosen].Id);
            }
        }

        void FindInReach()
        {
            InReach = null;
            if (cameraInHand.IsRaised || Camera.main == null || IsReadingNewspaper)
            {
                return;
            }

            Transform eyes = Camera.main.transform;
            float best = ReachAngle;
            foreach (DroppedPhoto one in DroppedPhoto.All)
            {
                Vector3 way = one.transform.position - eyes.position;
                float angle = Vector3.Angle(eyes.forward, way);
                if (way.magnitude < Reach && angle < best && !one.IsFalling && !one.IsRuined)
                {
                    best = angle;
                    InReach = one;
                }
            }
        }

        // The same button closes it.
        static bool IsReadingNewspaper => Newspaper.Current != null && Newspaper.Current.IsOpen;

        void FindVan()
        {
            CanBank = carried.Count > 0 && !cameraInHand.IsRaised && !IsReadingNewspaper
                && Van.Current != null && Van.Current.IsInReach(transform.position);
            // One button for two things. A photo on the ground comes first, unless there is no hand for it.
            if (CanBank && InReach != null)
            {
                CanBank = carried.Count >= MaxPhotos && !IsLooking;
                InReach = CanBank ? null : InReach;
            }
        }

        void ShowPrompt(PlayerControls controls)
        {
            if (Prompt.Current == null)
            {
                return;
            }

            if (CanBank)
            {
                Prompt.Current.Show(controls.NameOf(controls.Interact), GameText.Bank);
            }
            else if (InReach != null)
            {
                Prompt.Current.Show(controls.NameOf(controls.Interact), carried.Count >= MaxPhotos ? GameText.Swap : GameText.PickUp);
            }
            else if (IsLooking)
            {
                Prompt.Current.Show(controls.NameOf(controls.Primary), GameText.Drop);
            }
        }

        /// <summary>Puts a new photo in the owner's hand and sends its image to the others.</summary>
        /// <param name="yogurt">What is on the lens, or null if it is clean.</param>
        public PhotoPrint Take(PhotoScore score, in PhotoView view, RenderTexture image, YogurtLens yogurt)
        {
            var photo = new PhotoInfo
            {
                Id = PhotoInfo.MakeId(OwnerClientId, ++taken),
                Points = score.Points,
                Stars = (byte)score.Stars,
                Activity = score.Activity,
                ShowsBigFoot = score.Base > 0,
                IsBullseye = score.Has(ScoreReason.Bullseye),
                IsNight = score.IsNight,
                View = view,
            };
            PhotoPrint print = PhotoAlbum.PrintOf(art, photo);
            print.SetPicture(image);
            TakeRpc(photo);
            StartCoroutine(Send(photo.Id, image, yogurt));
            return print;
        }

        /// <summary>For an image that isn't a photo of anyone's hand. Nobody else may use it: it is released afterwards.</summary>
        public void SendPicture(ulong id, RenderTexture image) => StartCoroutine(Send(id, image, null, true));

        System.Collections.IEnumerator Send(ulong id, RenderTexture image, YogurtLens yogurt, bool release = false)
        {
            // The camera draws it at the end of this frame.
            yield return new WaitForEndOfFrame();
            if (image == null)
            {
                yield break;
            }

            if (yogurt != null)
            {
                yogurt.Smear(image, art.ink);
            }

            Encode(image, bytes =>
            {
                if (this != null && IsSpawned)
                {
                    PhotoAlbum.AddFile(id, bytes);
                    SendImageRpc(id, bytes);
                }
            });
            if (release)
            {
                image.Release();
                Destroy(image);
            }
        }

        /// <summary>Makes the small JPG file that the others get. It is ready a few frames later.</summary>
        public static void Encode(Texture image, System.Action<byte[]> ready)
        {
            RenderTexture small = RenderTexture.GetTemporary(SentSize, SentSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(image, small);
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, request =>
            {
                RenderTexture.ReleaseTemporary(small);
                if (!request.hasError)
                {
                    using var file = ImageConversion.EncodeNativeArrayToJPG(request.GetData<byte>(), small.graphicsFormat, SentSize, SentSize, 0, SentQuality);
                    ready(file.ToArray());
                }
            });
        }

        /// <summary>The host throws all the photos of this player around them. For when something hits them.</summary>
        public void ScatterAll()
        {
            for (int i = carried.Count - 1; i >= 0; i--)
            {
                Vector2 way = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.6f);
                LetGo(i, stun.Lands + new Vector3(way.x, 0f, way.y));
            }
        }

        [Rpc(SendTo.Server)]
        void TakeRpc(PhotoInfo photo, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId || photo.Author != OwnerClientId || IsInHands(photo.Id))
            {
                return;
            }

            carried.Add(photo);
            if (stun.IsStunned)
            {
                // Taken in the last moment before the hit. It falls like the others.
                ScatterAll();
            }
            else if (carried.Count > MaxPhotos)
            {
                LetGo(WorstOf(carried), InFront());
            }
        }

        [Rpc(SendTo.Server)]
        void DropRpc(ulong id, RpcParams rpc = default)
        {
            int index = IndexOf(id);
            if (rpc.Receive.SenderClientId == OwnerClientId && index >= 0)
            {
                LetGo(index, Thrown(), true);
            }
        }

        [Rpc(SendTo.Server)]
        void PickUpRpc(ulong id, ulong instead, RpcParams rpc = default)
        {
            DroppedPhoto photo = DroppedPhoto.Find(id);
            // Someone else may have been faster. The distance allows for a slow connection.
            if (rpc.Receive.SenderClientId != OwnerClientId || photo == null || photo.IsRuined
                || Vector3.Distance(photo.transform.position, transform.position) > Reach + 2f)
            {
                return;
            }

            Vector3 place = photo.transform.position;
            PhotoInfo info = photo.Photo;
            info.Moves++;
            photo.NetworkObject.Despawn();
            if (carried.Count >= MaxPhotos)
            {
                int index = IndexOf(instead);
                LetGo(index >= 0 ? index : WorstOf(carried), place);
            }

            carried.Add(info);
        }

        /// <summary>Everything in the hand goes to the van.</summary>
        [Rpc(SendTo.Server)]
        void BankRpc(RpcParams rpc = default)
        {
            // The distance allows for a slow connection, like when picking up a photo.
            if (rpc.Receive.SenderClientId != OwnerClientId || stun.IsStunned || ProofMeter.Current == null
                || !Van.Current.IsInReach(transform.position, 2f))
            {
                return;
            }

            while (carried.Count > 0)
            {
                PhotoInfo photo = carried[0];
                carried.RemoveAt(0);
                photo.Moves++;
                ProofMeter.Current.Bank(photo);
            }
        }

        [Rpc(SendTo.Server)]
        void SendImageRpc(ulong id, byte[] file, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId)
            {
                return;
            }

            PhotoAlbum.AddFile(id, file);
            foreach (ulong client in NetworkManager.ConnectedClientsIds)
            {
                if (client != OwnerClientId && client != NetworkManager.ServerClientId)
                {
                    ImageRpc(id, file, RpcTarget.Single(client, RpcTargetUse.Temp));
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void ImageRpc(ulong id, byte[] file, RpcParams rpc) => PhotoAlbum.AddFile(id, file);

        void SendAlbum(ulong client)
        {
            foreach (KeyValuePair<ulong, byte[]> one in PhotoAlbum.Images)
            {
                if (client != NetworkManager.ServerClientId && IsInUse(one.Key))
                {
                    ImageRpc(one.Key, one.Value, RpcTarget.Single(client, RpcTargetUse.Temp));
                }
            }
        }

        static bool IsInHands(ulong id)
        {
            foreach (Photographer one in Photographer.All)
            {
                if (one.GetComponent<PhotoHand>().IndexOf(id) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        Vector3 InFront() => transform.position + transform.rotation * new Vector3(Random.Range(-0.35f, 0.1f), 0f, Random.Range(0.9f, 1.2f));

        // Far enough to see it turn, and near enough to pick it up again without a step. Never through a wall.
        Vector3 Thrown()
        {
            Vector3 way = transform.rotation * new Vector3(Random.Range(-0.15f, 0.15f), 0f, 1f).normalized;
            float far = Random.Range(1.6f, 2f);
            if (Physics.Raycast(transform.position + 1.1f * Vector3.up, way, out RaycastHit wall, far + 0.3f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                far = Mathf.Max(wall.distance - 0.3f, 0.1f);
            }

            return transform.position + far * way;
        }

        void LetGo(int index, Vector3 place, bool isThrown = false)
        {
            PhotoInfo photo = carried[index];
            carried.RemoveAt(index);
            photo.Moves++;
            DroppedPhoto.Drop(droppedPhoto, photo, transform.position + transform.rotation * new Vector3(-0.2f, 1.1f, 0.35f), place, isThrown);
        }

        /// <summary>The one with the fewest points. Of two equal ones, the oldest.</summary>
        static int WorstOf(NetworkList<PhotoInfo> photos)
        {
            int worst = 0;
            for (int i = 1; i < photos.Count; i++)
            {
                if (photos[i].Points < photos[worst].Points)
                {
                    worst = i;
                }
            }

            return worst;
        }
    }
}
