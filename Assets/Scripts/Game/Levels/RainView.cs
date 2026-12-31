using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The rain around the camera and on its lens. Each computer has its own. The drops of the lens are in RainOnLens.hlsl,
    /// which the viewfinder and the photos already draw, so they cost no pass of their own.
    /// </summary>
    public sealed class RainView : MonoBehaviour
    {
        /// <summary>Seconds from the clouds to the ground, a bit below the feet.</summary>
        public const float FallTime = 0.9f;

        /// <summary>Over the eyes, in meters.</summary>
        const float Height = 8f;
        // Few drops fall behind the player, who doesn't see them.
        const float Ahead = 4f;
        /// <summary>Drops in the air for a level-of-detail bias of 1. Ultra has 2.</summary>
        const float Drops = 850f;
        const float LooksUpEvery = 0.2f;
        const float Roof = 12f;
        const float WetTime = 2f;
        const float DryTime = 7f;

        static readonly int OnLensId = Shader.PropertyToID("_RainOnLens");

        [SerializeField] ParticleSystem drops;

        float nextLook;
        bool isSheltered;

        /// <summary>The one in the scene, or null.</summary>
        public static RainView Current { get; private set; }

        /// <summary>How wet the lens is, from 0 to 1.</summary>
        public float OnLens { get; private set; }

        /// <summary>Drops in the air now.</summary>
        public int InTheAir => drops.particleCount;

        void OnEnable() => Current = this;

        void OnDisable()
        {
            Dry();
            if (Current == this)
            {
                Current = null;
            }
        }

        void LateUpdate()
        {
            float rain = Weather.Now.rain;
            Camera view = Camera.main;
            if (rain <= 0f || view == null)
            {
                Dry();
                return;
            }

            Vector3 eyes = view.transform.position;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + LooksUpEvery;
                isSheltered = Physics.Raycast(eyes, Vector3.up, Roof, 1 << Layers.World, QueryTriggerInteraction.Ignore);
            }

            Vector3 ahead = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            drops.transform.position = eyes + Height * Vector3.up + Ahead * ahead;
            ParticleSystem.EmissionModule emission = drops.emission;
            emission.rateOverTime = isSheltered ? 0f : rain * Drops * QualitySettings.lodBias / FallTime;
            if (!drops.isPlaying)
            {
                drops.Play();
            }

            OnLens = Mathf.MoveTowards(OnLens, isSheltered ? 0f : rain, Time.deltaTime / (isSheltered ? DryTime : WetTime));
            // They take the light of the sky, more or less as dark as the tone mapping leaves it.
            Color light = RenderSettings.fogColor.linear;
            light /= 1f + light.maxColorComponent;
            Shader.SetGlobalVector(OnLensId, new Vector4(light.r, light.g, light.b, OnLens));
        }

        void Dry()
        {
            if (drops != null && drops.isPlaying)
            {
                drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (OnLens > 0f)
            {
                OnLens = 0f;
                Shader.SetGlobalVector(OnLensId, Vector4.zero);
            }
        }
    }
}
