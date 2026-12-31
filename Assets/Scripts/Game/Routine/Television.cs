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

        readonly NetworkVariable<bool> isOn = new();
        BigFootLife life;

        /// <summary>The one of the match, or null.</summary>
        public static Television Current { get; private set; }

        public bool IsOn => isOn.Value;

        void Awake() => life = GetComponent<BigFootLife>();

        public override void OnNetworkSpawn()
        {
            Current = this;
            isOn.OnValueChanged += OnChanged;
        }

        public override void OnNetworkDespawn()
        {
            isOn.OnValueChanged -= OnChanged;
            if (Current == this)
            {
                Current = null;
            }
        }

        public void ReportFacts(Dictionary<string, string> facts) => facts["tv"] = IsOn ? "on" : "off";

        /// <summary>He did it himself. Only for the host.</summary>
        public void TurnOn() => isOn.Value = true;

        /// <summary>Only for the host.</summary>
        public void TurnOff() => isOn.Value = false;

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

        static void OnChanged(bool before, bool now) => SyncEvents.Raise(now ? "the TV goes on" : "the TV goes off");
    }
}
