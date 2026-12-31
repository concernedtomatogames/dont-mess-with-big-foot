using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The flash of the camera. While it is on, every photo lights what is in front, for everyone. At night that shows Bigfoot
    /// where the photographer is.
    /// </summary>
    [DefaultExecutionOrder(15)] // After CameraInHand, which fires it in the same frame as the photo.
    public sealed class CameraFlash : NetworkBehaviour, IReportsFacts
    {
        // The light goes on a bit further than its range, so there is no hard edge where a photo stops being good.
        const float Beyond = 1.8f;
        // For each square meter of distance, so a longer range is as bright at its end.
        const float Strength = 0.5f;
        const float FadeTime = 0.16f;

        readonly NetworkVariable<bool> on = new(writePerm: NetworkVariableWritePermission.Owner);
        PhotographerMovement movement;
        PhotographerStun stun;
        Light lamp;
        float age;
        float brightest;

        /// <summary>The next photo will use it.</summary>
        public bool IsOn => on.Value;

        /// <summary>It lights the forest at this moment.</summary>
        public bool IsFiring => lamp != null && lamp.enabled;

        void Awake()
        {
            movement = GetComponent<PhotographerMovement>();
            stun = GetComponent<PhotographerStun>();
        }

        public void ReportFacts(Dictionary<string, string> facts) => facts["flash"] = IsOn ? "on" : "off";

        void Update()
        {
            if (IsSpawned && IsOwner && !stun.IsStunned && movement.Controls.Flash.WasPressedThisFrame())
            {
                on.Value = !IsOn;
            }
        }

        /// <summary>Lights this computer's forest from there. The frame that is about to be drawn has all of the light.</summary>
        /// <param name="range">How far it lights well enough for a photo, in meters.</param>
        public void Fire(float range, Vector3 place, Quaternion direction)
        {
            if (lamp == null)
            {
                lamp = new GameObject("Flash").AddComponent<Light>();
                lamp.transform.SetParent(transform, false);
                lamp.type = LightType.Spot;
                lamp.spotAngle = 95f;
                lamp.innerSpotAngle = 50f;
                lamp.color = new Color(1f, 0.96f, 0.88f);
                // It lasts too little for anyone to miss its shadows, and they would cost another view of the forest.
                lamp.shadows = LightShadows.None;
            }

            lamp.transform.SetPositionAndRotation(place, direction);
            lamp.range = range * Beyond;
            lamp.intensity = brightest = Strength * range * range;
            lamp.enabled = true;
            age = 0f;
        }

        void LateUpdate()
        {
            if (!IsFiring)
            {
                return;
            }

            lamp.intensity = brightest * Mathf.Pow(1f - Mathf.Clamp01(age / FadeTime), 2f);
            lamp.enabled = age < FadeTime;
            age += Time.deltaTime;
        }
    }
}
