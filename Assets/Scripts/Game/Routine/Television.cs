using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// If Bigfoot's TV is on, for everyone. He turns it on when he sits down, and players can do it to bring him to the couch.
    /// It is part of him and not of the TV in the scene, because he is what a match brings and takes away. How it looks and
    /// sounds is in <see cref="TvSet"/>.
    /// </summary>
    [RequireComponent(typeof(BigFootLife))]
    public sealed class Television : NetworkBehaviour, IReportsFacts
    {
        // More than the prompt's reach, because the player may still be moving.
        const float Reach = TvSet.Reach + 2f;

        // How many times it was switched, on or off. So every time is an event of its own, also if it goes on twice a day.
        readonly NetworkVariable<int> switched = new();
        BigFootLife life;

        /// <summary>The one of the match, or null.</summary>
        public static Television Current { get; private set; }

        public bool IsOn => IsOnAfter(switched.Value);

        void Awake() => life = GetComponent<BigFootLife>();

        public override void OnNetworkSpawn()
        {
            Current = this;
            switched.OnValueChanged += OnSwitched;
        }

        public override void OnNetworkDespawn()
        {
            switched.OnValueChanged -= OnSwitched;
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts) => facts["tv"] = IsOn ? "on" : "off";

        /// <summary>He did it himself. Only for the host.</summary>
        public void TurnOn() => Switch(true);

        /// <summary>Only for the host.</summary>
        public void TurnOff() => Switch(false);

        void Switch(bool on)
        {
            if (IsOn != on)
            {
                switched.Value++;
            }
        }

        /// <summary>The player on this computer pressed the button. He hears it from anywhere: nobody touches his TV.</summary>
        public void Lure() => LureRpc();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void LureRpc(RpcParams rpc = default)
        {
            Photographer who = Photographer.Of(rpc.Receive.SenderClientId);
            TvSet set = TvSet.Current;
            if (IsOn || who == null || set == null || !set.IsNear(who.transform.position, Reach))
            {
                return;
            }

            TurnOn();
            // If he is after someone, he comes when he is calm.
            life.GoDo(BigFootState.WatchingTv);
        }

        static bool IsOnAfter(int times) => times % 2 == 1;

        static void OnSwitched(int before, int now) => SyncEvents.Raise((IsOnAfter(now) ? "the TV goes on, " : "the TV goes off, ") + now);
    }
}
