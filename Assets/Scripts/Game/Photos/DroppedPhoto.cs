using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>A photo on the ground. Anyone can pick it up. Only the host makes and removes them.</summary>
    [AutoStaticsCleanup]
    public sealed partial class DroppedPhoto : NetworkBehaviour, IReportsFacts
    {
        const float FallTime = 0.75f;
        /// <summary>Bigger than in the hand, or nobody would find it in the grass.</summary>
        const float Scale = 2.4f;
        const float LiftTime = 0.15f;

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");
        static readonly List<DroppedPhoto> Everything = new();

        [SerializeField] CameraArt art;
        [SerializeField] Renderer print;

        readonly NetworkVariable<PhotoInfo> photo = new();
        readonly NetworkVariable<Vector3> fallsFrom = new();

        readonly NetworkVariable<bool> ruined = new();

        float age;
        float lift;
        float flutter;

        public static IReadOnlyList<DroppedPhoto> All => Everything;

        public PhotoInfo Photo => photo.Value;

        /// <summary>Bigfoot stomped on it. It stays there, but nobody can pick it up.</summary>
        public bool IsRuined => ruined.Value;

        public bool IsFalling => age < FallTime;

        public static DroppedPhoto Find(ulong id) => Everything.Find(one => one.Photo.Id == id);

        /// <summary>Only for the host. It lands on whatever is under the place, but never in the lake.</summary>
        public static void Drop(NetworkObject prefab, PhotoInfo info, Vector3 from, Vector3 to)
        {
            to = Lake.Current != null ? Lake.Current.OutOfWater(to) : to;
            // The shore is higher than someone in the water.
            var above = new Vector3(to.x, Mathf.Max(from.y, to.y + 1f) + 0.6f, to.z);
            Vector3 up = Vector3.up;
            if (Physics.Raycast(above, Vector3.down, out RaycastHit hit, 30f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                to = hit.point;
                up = hit.normal;
            }

            // Face up, with its bottom near the one who dropped it, but not perfectly.
            Vector3 away = Vector3.ProjectOnPlane(to - from, up).normalized;
            Quaternion turn = Quaternion.LookRotation(up, away == Vector3.zero ? Vector3.forward : away) * Quaternion.Euler(-9f, 0f, Random.Range(-35f, 35f));
            NetworkObject instance = Instantiate(prefab, to + up * 0.05f, turn);
            var dropped = instance.GetComponent<DroppedPhoto>();
            dropped.photo.Reset(info);
            dropped.fallsFrom.Reset(from);
            instance.Spawn(true);
        }

        public override void OnNetworkSpawn()
        {
            Everything.Add(this);
            flutter = Photo.Id % 7;
            SyncEvents.Raise("photo " + Photo.Id + ", move " + Photo.Moves + ", on the ground");
            ruined.OnValueChanged += OnRuined;
            Place();
        }

        /// <summary>Only for the host.</summary>
        public void Ruin() => ruined.Value = true;

        // Every computer notices it once. Whoever joins later only sees it.
        void OnRuined(bool before, bool now)
        {
            SyncEvents.Raise("photo " + Photo.Id + ", move " + Photo.Moves + ", ruined");
            AudioSource.PlayClipAtPoint(art.stomp, transform.position, 1f);
        }

        public override void OnNetworkDespawn()
        {
            ruined.OnValueChanged -= OnRuined;
            Everything.Remove(this);
        }

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["photo"] = Photo.Id + " " + Photo.Points + " points " + Photo.Stars + " stars" + (IsRuined ? ", ruined" : "");
        }

        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            age += Time.deltaTime;
            Photographer me = Photographer.Local;
            bool chosen = me != null && me.TryGetComponent(out PhotoHand hand) && hand.InReach == this;
            lift = Mathf.MoveTowards(lift, chosen ? 1f : 0f, Time.deltaTime / LiftTime);
            var block = new MaterialPropertyBlock();
            PhotoPrint paper = PhotoAlbum.PrintOf(art, Photo);
            if (IsRuined)
            {
                paper.Ruin();
            }

            Texture front = paper.Texture;
            block.SetTexture(BaseMap, front);
            block.SetTexture(EmissionMap, front);
            print.SetPropertyBlock(block, 0);
            Place();
        }

        // Only what is seen moves. The object itself is already where it lands, on every computer.
        void Place()
        {
            Transform card = print.transform;
            float fallen = Mathf.Clamp01(age / FallTime);
            Vector3 place = Vector3.Lerp(fallsFrom.Value, transform.position, 1f - (1f - fallen) * (1f - fallen));
            place.y = Mathf.Lerp(fallsFrom.Value.y, transform.position.y, fallen * fallen);
            float swing = (1f - fallen) * Mathf.Sin(age * 13f + flutter);
            Quaternion turn = transform.rotation * Quaternion.Euler(swing * 55f, swing * 30f, (1f - fallen) * 160f);
            float size = Mathf.Lerp(1f, Scale, fallen);

            if (lift > 0f && Camera.main != null)
            {
                // It rises a little towards whoever looks at it.
                float soft = Mathf.SmoothStep(0f, 1f, lift);
                Vector3 eyes = Camera.main.transform.position - place;
                Quaternion facing = Quaternion.LookRotation(eyes, Vector3.ProjectOnPlane(transform.up, eyes));
                place += Vector3.up * (soft * 0.13f);
                turn = Quaternion.Slerp(turn, facing, soft * 0.55f);
            }

            card.SetPositionAndRotation(place, turn);
            card.localScale = Vector3.one * size;
        }
    }
}
