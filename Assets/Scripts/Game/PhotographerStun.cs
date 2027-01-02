using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess
{
    /// <summary>
    /// What happens to someone who gets a yogurt: they fly and lie on the ground, seen from outside, and stand up with
    /// yogurt on their lens. The lake and the river throw people out in the same way, but it doesn't count as a hit and their lens
    /// stays as it was. The host decides who falls and every computer shows it.
    /// </summary>
    [DefaultExecutionOrder(200)] // After PhotographerView has put the camera and the body where they normally go.
    [RequireComponent(typeof(PhotographerMovement))]
    public sealed partial class PhotographerStun : NetworkBehaviour, IReportsFacts
    {
        /// <summary>Seconds that plain yogurt keeps them down.</summary>
        public const float Plain = 3f;
        /// <summary>Seconds that a fall into the water keeps them down.</summary>
        public const float InWater = 3f;
        /// <summary>After standing up, nobody can hit them for this long.</summary>
        public const float Protection = 3f;

        const float FlightTime = 0.95f;
        const float RiseTime = 0.7f;
        const float ZoomOut = 0.22f;
        const float ZoomIn = 0.4f;
        // The middle of the body, which it turns around.
        const float Middle = 0.85f;
        const float LyingHeight = 0.24f;
        const float CameraDistance = 4.4f;
        const float CameraHeight = 2f;
        const float CameraReach = 4.83f;
        /// <summary>It goes around them slowly, in degrees per second.</summary>
        const float OrbitSpeed = 14f;
        /// <summary>About how far they fly, in meters.</summary>
        const float FlightLength = 4.5f;

        // How long the others' computers take to follow a change of speed, in seconds. The usual one makes steps smooth, but someone
        // who falls at 11 m/s would hang half a meter above the ground.
        const float SmoothSteps = 0.1f;
        const float SmoothFlight = 0.05f;

        struct Fall : INetworkSerializeByMemcpy
        {
            /// <summary>How many times they were hit. 0 is never.</summary>
            public int Hits;
            /// <summary>How many times they went into the lake or the river.</summary>
            public int Swims;
            /// <summary>The last fall was into the water, and this is where they land.</summary>
            public bool IsWater;
            public Vector3 Shore;
            /// <summary>Server time.</summary>
            public double At;
            public Vector3 Push;
            public YogurtKind Kind;

            public readonly int Count => Hits + Swims;
        }

        readonly NetworkVariable<Fall> fall = new();
        readonly NetworkVariable<bool> yogurtOnLens = new();
        readonly Dictionary<Renderer, ShadowCastingMode> hidden = new();

        PhotographerMovement movement;
        PhotographerWheelchair wheels;
        NetworkTransform sync;
        Transform figure;
        Vector3 figureRest;
        Quaternion figureTurn;
        FloppyLimbs limbs;
        Camera view;
        float orbit;
        float reach;
        GameObject blobs;
        int covered;
        bool wasStunned;
        bool cameraIsOut;

        /// <summary>Flying or on the ground, and unable to do anything.</summary>
        public bool IsStunned => IsSpawned && fall.Value.Count > 0 && Since < Seconds;

        /// <summary>Just stood up, so another yogurt does nothing.</summary>
        public bool IsProtected => IsSpawned && fall.Value.Count > 0 && Since >= Seconds && Since < Seconds + Protection;

        public bool CanBeHit => IsSpawned && !IsStunned && !IsProtected && MatchFlow.IsPlaying;

        /// <summary>Until they wipe it.</summary>
        public bool HasYogurtOnLens => yogurtOnLens.Value;

        /// <summary>The camera of whoever plays here is outside their head, or on its way back.</summary>
        public bool IsSeenFromOutside => cameraIsOut || IsStunned;

        /// <summary>How many times they were hit in this match.</summary>
        public int Hits => fall.Value.Hits;

        /// <summary>How many times they went into the lake or the river in this match.</summary>
        public int Swims => fall.Value.Swims;

        /// <summary>How long the last fall keeps them down.</summary>
        public float Seconds => fall.Value.IsWater ? InWater : YogurtRecipe.Stun(fall.Value.Kind);

        /// <summary>Where their things fall.</summary>
        public Vector3 Lands => IsStunned && fall.Value.IsWater ? fall.Value.Shore : transform.position;

        // The higher they go, the longer they fly.
        float InTheAir => fall.Value.IsWater ? PhotographerMovement.TossTime : FlightTime * YogurtRecipe.Lift(fall.Value.Kind);

        /// <summary>Seconds since the last fall, on this computer's clock of the match.</summary>
        public float Since => (float)(NetworkManager.ServerTime.Time - fall.Value.At);

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            wheels = GetComponent<PhotographerWheelchair>();
            sync = GetComponent<NetworkTransform>();
            figure = transform.Find("Figure");
            figureRest = figure.localPosition;
            figureTurn = figure.localRotation;
            limbs = new FloppyLimbs(figure.GetComponentInChildren<Animator>());
        }

        public override void OnNetworkSpawn()
        {
            fall.OnValueChanged += OnHit;
            if (IsOwner)
            {
                view = Camera.main;
            }
        }

        public override void OnNetworkDespawn() => fall.OnValueChanged -= OnHit;

        public void ReportFacts(Dictionary<string, string> facts)
        {
            facts["stunned"] = IsStunned.ToString();
            facts["lens"] = HasYogurtOnLens ? "yogurt" : "clean";
            facts["hits"] = Hits.ToString();
            facts["hit by"] = Hits > 0 ? fall.Value.Kind.ToString() : "nothing";
            facts["swims"] = Swims.ToString();
        }

        /// <summary>Only on the host.</summary>
        /// <param name="push">The way the yogurt was going: flat, and one meter long.</param>
        public void Hit(Vector3 push, YogurtKind kind = YogurtKind.Plain)
        {
            fall.Value = new Fall { Hits = Hits + 1, Swims = Swims, At = NetworkManager.ServerTime.Time, Push = push, Kind = kind };
            yogurtOnLens.Value = true;
            GetComponent<PhotoHand>().ScatterAll();
        }

        void Update()
        {
            // Also just after another fall: nobody stays in the water.
            if (IsSpawned && IsServer && !IsStunned && Water.With(transform.position) is { } water)
            {
                Vector3 shore = water.ShoreFrom(transform.position);
                Vector3 way = shore - transform.position;
                way.y = 0f;
                fall.Value = new Fall
                {
                    Hits = Hits, Swims = Swims + 1, IsWater = true, Shore = shore, At = NetworkManager.ServerTime.Time,
                    Push = way.normalized, Kind = fall.Value.Kind,
                };
                GetComponent<PhotoHand>().ScatterAll();
            }
        }

        /// <summary>The owner cleaned the lens.</summary>
        public void Wipe() => WipeRpc();

        [Rpc(SendTo.Server)]
        void WipeRpc()
        {
            if (!IsStunned)
            {
                yogurtOnLens.Value = false;
            }
        }

        void OnHit(Fall before, Fall now)
        {
            if (now.Count == before.Count)
            {
                return;
            }

            if (now.IsWater)
            {
                SyncEvents.Raise("player " + GetComponent<Photographer>().Slot + " in the water, " + now.Swims);
                Vector3 feet = transform.position;
                if (YogurtSplash.Current != null && Water.Around(feet) is { } water)
                {
                    YogurtSplash.Current.SplashWater(new Vector3(feet.x, water.Level, feet.z), now.Push, water.Drops);
                }
            }

            if (IsOwner && now.IsWater)
            {
                movement.Toss(now.Shore);
            }
            else if (IsOwner)
            {
                movement.Knock(now.Push, now.Kind);
            }
        }

        void LateUpdate()
        {
            if (!IsSpawned)
            {
                return;
            }

            bool stunned = IsStunned;
            sync.PositionMaxInterpolationTime = stunned ? SmoothFlight : SmoothSteps;
            if (stunned && !wasStunned && IsOwner)
            {
                ShowOwnBody(true);
                orbit = FindRoom();
                reach = CameraReach;
                cameraIsOut = true;
            }

            if (stunned)
            {
                Tumble();
            }
            else if (wasStunned)
            {
                figure.SetLocalPositionAndRotation(figureRest, figureTurn);
            }

            if (cameraIsOut)
            {
                MoveCamera(stunned);
            }

            ShowBlobs();

            wasStunned = stunned;
        }

        void Tumble()
        {
            float time = Since;
            Vector3 push = fall.Value.Push;
            // They fall on their back, so they turn away from the yogurt.
            Vector3 axis = Vector3.Cross(Vector3.up, push);
            float flight = Mathf.Clamp01(time / InTheAir);
            float turns = 360f * (fall.Value.IsWater ? 1 : YogurtRecipe.Turns(fall.Value.Kind));
            // Some whole turns and a quarter, fast at first.
            float angle = Mathf.Lerp(0f, turns + 90f, 1f - Mathf.Pow(1f - flight, 1.7f));
            float rise = Mathf.SmoothStep(0f, 1f, (time - (Seconds - RiseTime)) / RiseTime);
            // They fall over together with their wheelchair, and it keeps them higher above the ground.
            bool sits = wheels.IsUsed;
            float lying = sits ? Wheelchair.LyingHeight(Quaternion.Inverse(transform.rotation) * push) : LyingHeight;
            float height = Mathf.Lerp(Middle, lying, Mathf.SmoothStep(0f, 1f, (flight - 0.55f) / 0.45f));
            // Shakes once when they hit the ground.
            float bump = flight >= 1f ? Mathf.Exp(-6f * (time - InTheAir)) * Mathf.Sin((time - InTheAir) * 22f) : 0f;
            angle += bump * 7f;
            height += Mathf.Abs(bump) * 0.08f;
            angle = Mathf.Lerp(angle, turns, rise);
            height = Mathf.Lerp(height, Middle, rise);

            Quaternion turn = Quaternion.AngleAxis(angle, axis);
            Quaternion upright = transform.rotation * figureTurn;
            Vector3 middle = transform.position + Vector3.up * height;
            figure.SetPositionAndRotation(
                middle + turn * (transform.rotation * figureRest - Vector3.up * Middle),
                turn * upright);
            limbs.Flop(time, Mathf.Lerp(1f, 0.35f, flight) * (1f - rise), 1f - flight, !sits);
        }

        void MoveCamera(bool stunned)
        {
            float time = Since;
            float share = stunned
                ? Mathf.SmoothStep(0f, 1f, time / ZoomOut)
                : Mathf.SmoothStep(1f, 0f, (time - Seconds) / ZoomIn);
            Transform eyes = view.transform;
            (Vector3 at, Quaternion turn) = (eyes.position, eyes.rotation);

            Vector3 body = transform.position + Vector3.up * 0.6f;
            Vector3 way = WayToCamera(orbit + Mathf.Min(time, Seconds) * OrbitSpeed);
            // Something in between brings it closer at once. Then it goes back little by little.
            reach = Mathf.Min(RoomFor(body, way), reach + 3f * Time.deltaTime);
            Vector3 outside = body + way * Mathf.Max(reach, 1.2f);
            Quaternion looks = Quaternion.LookRotation(body - outside);
            eyes.SetPositionAndRotation(Vector3.Lerp(at, outside, share), Quaternion.Slerp(turn, looks, share));
            // It also starts at 0, when they are hit.
            if (!stunned && share <= 0f)
            {
                cameraIsOut = false;
                ShowOwnBody(false);
            }
        }

        static Vector3 WayToCamera(float turn) =>
            Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, CameraHeight, -CameraDistance).normalized;

        static float RoomFor(Vector3 body, Vector3 way) =>
            Physics.SphereCast(body, 0.25f, way, out RaycastHit hit, CameraReach, 1 << Layers.World, QueryTriggerInteraction.Ignore)
                ? hit.distance
                : CameraReach;

        /// <summary>
        /// From behind them and a bit to the side, or from another side if a tree or a fence is in the way, now or where they
        /// will lie.
        /// </summary>
        float FindRoom()
        {
            float behind = Quaternion.LookRotation(-fall.Value.Push).eulerAngles.y;
            Vector3 starts = transform.position + Vector3.up * 0.8f;
            Vector3 lies = fall.Value.IsWater
                ? fall.Value.Shore + Vector3.up * 0.8f
                : starts + fall.Value.Push * (FlightLength * YogurtRecipe.Push(fall.Value.Kind) * YogurtRecipe.Lift(fall.Value.Kind));
            float best = 0f;
            float most = -1f;
            foreach (float side in new[] { 25f, -65f, 70f, -110f, 115f, 160f })
            {
                float room = CameraReach;
                for (float later = 0f; later <= Seconds; later += Seconds / 2f)
                {
                    room = Mathf.Min(room, RoomFor(later > 0f ? lies : starts, WayToCamera(behind + side + later * OrbitSpeed)));
                }

                if (room > most + 0.3f)
                {
                    (most, best) = (room, behind + side);
                }
            }

            return best;
        }

        // The others see it until they wipe it. From inside it would float in front of their eyes.
        void ShowBlobs()
        {
            bool shows = HasYogurtOnLens && (!IsOwner || cameraIsOut);
            if (blobs != null && (!shows || covered != Hits))
            {
                Destroy(blobs);
                blobs = null;
            }

            if (blobs == null && shows && YogurtSplash.Current != null)
            {
                covered = Hits;
                blobs = YogurtSplash.Current.Cover(limbs.Chest != null ? limbs.Chest : figure, figure, Hits);
            }
        }

        // Their own body only casts a shadow, because it would block the first person view.
        void ShowOwnBody(bool show)
        {
            if (show)
            {
                hidden.Clear();
                foreach (Renderer part in GetComponentsInChildren<Renderer>())
                {
                    if (part.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                    {
                        hidden[part] = part.shadowCastingMode;
                        part.shadowCastingMode = ShadowCastingMode.On;
                    }
                }

                return;
            }

            foreach ((Renderer part, ShadowCastingMode mode) in hidden)
            {
                if (part != null)
                {
                    part.shadowCastingMode = mode;
                }
            }

            hidden.Clear();
        }
    }
}
