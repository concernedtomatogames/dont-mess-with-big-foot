using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// What else the van does for whoever stands next to it: new film at once, one slow repair of their camera, and the way
    /// home. It uses the
    /// same button as the photos, which <see cref="PhotoHand"/> takes first.
    /// </summary>
    [DefaultExecutionOrder(5)] // After PhotoHand has found out what is in reach.
    [RequireComponent(typeof(PhotoHand), typeof(Film), typeof(CameraDamage))]
    public sealed class VanStop : NetworkBehaviour
    {
        /// <summary>Seconds with the button down. Long enough for Bigfoot to come and see what is going on.</summary>
        public const float RepairTime = 8f;

        [SerializeField] CameraArt art;

        PhotographerMovement movement;
        PhotographerStun stun;
        CameraInHand cameraInHand;
        PhotoHand hand;
        Film film;
        CameraDamage damage;
        bool asked;

        /// <summary>From 0 to 1.</summary>
        public float Repairing { get; private set; }

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            stun = GetComponent<PhotographerStun>();
            cameraInHand = GetComponent<CameraInHand>();
            hand = GetComponent<PhotoHand>();
            film = GetComponent<Film>();
            damage = GetComponent<CameraDamage>();
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            // A photo on the ground comes first.
            bool isServed = !stun.IsStunned && !cameraInHand.IsRaised && hand.InReach == null
                && Van.Current != null && Van.Current.IsInReach(transform.position)
                && !(Newspaper.Current != null && Newspaper.Current.IsOpen);
            PlayerControls controls = movement.Controls;
            if (isServed && !film.IsFull && controls.Interact.WasPressedThisFrame())
            {
                // Also while banking, so nobody presses twice.
                film.Refill();
                Effects.PlayAt(art.print, transform.position + Vector3.up * 1.5f, 0.5f);
            }

            isServed &= !hand.CanBank && !hand.IsLooking;
            // Nothing else matters any more, not even the film.
            MatchFlow flow = MatchFlow.Current;
            if (flow != null && flow.Stage == MatchStage.Finale)
            {
                Repairing = 0f;
                if (isServed)
                {
                    StartVan(flow, controls);
                }

                return;
            }

            Repair(isServed && film.IsFull && controls.Interact.IsPressed());
            if (isServed)
            {
                ShowPrompt(controls);
            }
        }

        static void StartVan(MatchFlow flow, PlayerControls controls)
        {
            if (controls.Interact.WasPressedThisFrame())
            {
                flow.StartEngine();
            }

            if (Prompt.Current != null)
            {
                Prompt.Current.Show(controls.NameOf(controls.Interact), flow.IsEngineRunning ? GameText.StayAtTheVan : GameText.StartTheVan);
            }
        }

        void Repair(bool works)
        {
            // The host may take a moment to answer.
            asked &= damage.CanBeRepaired;
            if (!works || !damage.CanBeRepaired || asked)
            {
                Repairing = 0f;
                return;
            }

            Repairing += Time.deltaTime / RepairTime;
            if (Repairing >= 1f)
            {
                Repairing = 0f;
                asked = true;
                damage.Repair();
                Effects.PlayAt(art.stamp, transform.position + Vector3.up * 1.5f, 0.7f);
            }
        }

        void ShowPrompt(PlayerControls controls)
        {
            if (Prompt.Current == null)
            {
                return;
            }

            string key = controls.NameOf(controls.Interact);
            if (!film.IsFull)
            {
                Prompt.Current.Show(key, GameText.Refill);
            }
            else if (damage.CanBeRepaired && !asked)
            {
                // Without a camera, a clean lens is worth nothing.
                Prompt.Current.Show(key, Repairing > 0f ? GameText.Repairing(Repairing) : GameText.Repair, damage.IsBroken || Repairing > 0f);
            }
        }
    }
}
