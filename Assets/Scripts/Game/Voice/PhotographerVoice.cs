using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Bigfoot hears the player talk, if they let the game use their microphone. Each computer measures its own and sends only
    /// how far the voice carries. If several talk, he only goes to the one that carries the furthest.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class PhotographerVoice : NetworkBehaviour
    {
        const float SendEvery = 0.2f;
        /// <summary>The host forgets a voice after this, because the last message may be lost.</summary>
        const float Lasts = 0.5f;

        static readonly List<PhotographerVoice> Everyone = new();

        readonly MicrophoneEar ear = new();
        float loudest;
        float nextSend;
        bool wasSilent = true;
        float heardReach;
        float heardUntil;
        float nextNoise;

        /// <summary>For the bots, which have no microphone: how far it carries, or a negative number to use the real one.</summary>
        public float Fake { get; set; } = -1f;

        /// <summary>How far they are heard now, in meters. Only on the host.</summary>
        public float Reach => Time.time < heardUntil ? heardReach : 0f;

        public override void OnNetworkSpawn() => Everyone.Add(this);

        public override void OnNetworkDespawn()
        {
            Everyone.Remove(this);
            ear.Close();
        }

        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsOwner)
            {
                Listen();
            }

            if (IsServer)
            {
                Tell();
            }
        }

        void Listen()
        {
            if (Fake >= 0f)
            {
                loudest = Fake;
            }
            else if (!Preferences.Microphone)
            {
                ear.Close();
                loudest = 0f;
            }
            else
            {
                ear.Open();
                loudest = Mathf.Max(loudest, VoiceLoudness.Reach(ear.Decibels(), Preferences.VoiceLevel));
            }

            if (Time.time < nextSend)
            {
                return;
            }

            nextSend = Time.time + SendEvery;
            // Silence is said only once.
            if (loudest > 0f || !wasSilent)
            {
                SpeakRpc((byte)Mathf.CeilToInt(Mathf.Min(loudest, VoiceLoudness.Shouting)));
            }

            wasSilent = loudest <= 0f;
            loudest = 0f;
        }

        // A lost one is replaced by the next.
        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        void SpeakRpc(byte meters)
        {
            heardReach = Mathf.Min(meters, VoiceLoudness.Shouting);
            heardUntil = Time.time + Lasts;
        }

        void Tell()
        {
            if (Reach <= 0f || Time.time < nextNoise)
            {
                return;
            }

            nextNoise = Time.time + Lasts;
            foreach (PhotographerVoice other in Everyone)
            {
                if (other != this && other.Reach > Reach)
                {
                    return;
                }
            }

            Noises.Make(transform.position, Reach);
        }
    }
}
