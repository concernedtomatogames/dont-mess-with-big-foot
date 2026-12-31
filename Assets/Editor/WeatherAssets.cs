using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess.Editor
{
    /// <summary>Builds the rain of the scene. RainView.cs moves it with the camera.</summary>
    public static class WeatherAssets
    {
        /// <summary>Enough for Ultra, which has the most.</summary>
        const int MostDrops = 2000;
        const float Speed = 15f;
        const float Wide = 20f;

        public static void BuildRain(GameObject holder)
        {
            Material material = ForestMaterials.Get("Rain", "Dont Mess/Rain");
            Color color = ForestPalette.Parse(ForestPalette.Load().rainDrop);
            color.a = 0.42f;
            material.SetColor("_Color", color);

            var drops = new GameObject("Drops").AddComponent<ParticleSystem>();
            drops.transform.SetParent(holder.transform, false);
            drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = drops.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = MostDrops;
            main.startLifetime = RainView.FallTime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.02f);
            // They fall straight even if the camera turns.
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            ParticleSystem.EmissionModule emission = drops.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = drops.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Wide, 1f, Wide);
            // With a little wind.
            ParticleSystem.VelocityOverLifetimeModule velocity = drops.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 1.6f;
            velocity.y = -Speed;
            velocity.z = 0.7f;

            var look = drops.GetComponent<ParticleSystemRenderer>();
            look.sharedMaterial = material;
            // Each drop is a line of half a meter.
            look.renderMode = ParticleSystemRenderMode.Stretch;
            look.velocityScale = 0.035f;
            look.lengthScale = 1f;
            look.cameraVelocityScale = 0f;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            Fields.Set(holder.AddComponent<RainView>(), "drops", drops);
        }
    }
}
