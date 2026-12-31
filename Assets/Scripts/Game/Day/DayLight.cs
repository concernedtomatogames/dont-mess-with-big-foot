using UnityEngine;

namespace DontMess
{
    /// <summary>Changes the sky, the fog and the light with the clock of the match. Each computer does it on its own.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class DayLight : MonoBehaviour
    {
        /// <summary>What the menu shows, before any match.</summary>
        public const float HourWithoutMatch = 15f;

        static readonly int Horizon = Shader.PropertyToID("_Horizon");
        static readonly int Top = Shader.PropertyToID("_Top");
        static readonly int Toward = Shader.PropertyToID("_Toward");
        static readonly int Disc = Shader.PropertyToID("_Disc");
        static readonly int Moon = Shader.PropertyToID("_Moon");
        static readonly int Stars = Shader.PropertyToID("_Stars");

        [SerializeField] DayLook look;

        Light sun;
        Material sky;

        public static DayLight Current { get; private set; }

        /// <summary>For playtests: always this hour, whatever the clock says.</summary>
        public float? Held { get; set; }

        /// <summary>The hour that the light shows.</summary>
        public float Hour => Held ?? (MatchClock.Current != null ? MatchClock.Current.Hour : HourWithoutMatch);

        void Awake()
        {
            Current = this;
            sun = GetComponent<Light>();
            // A copy, or playing in the editor would change the file.
            sky = new Material(RenderSettings.skybox);
            RenderSettings.skybox = sky;
        }

        void OnDestroy()
        {
            Destroy(sky);
            if (Current == this)
            {
                Current = null;
            }
        }

        void LateUpdate() => Show(look, Hour, sun, sky);

        public static void Show(DayLook look, float hour, Light sun, Material sky)
        {
            DayMoment now = look.At(hour);
            Quaternion direction = DayLook.Direction(hour);
            sun.color = now.light;
            sun.intensity = now.lightStrength;
            sun.transform.rotation = direction;

            // The same color on purpose. With any other, a line shows where the trees end and the sky starts.
            RenderSettings.fogColor = now.horizon;
            RenderSettings.ambientSkyColor = now.shadeAbove;
            RenderSettings.ambientEquatorColor = now.shadeAround;
            RenderSettings.ambientGroundColor = now.shadeBelow;
            RenderSettings.reflectionIntensity = now.reflections;

            // Unity converts the color of the fog to linear by itself, but not the HDR colors of a material.
            sky.SetColor(Horizon, now.horizon.linear);
            sky.SetColor(Top, now.skyTop.linear);
            sky.SetVector(Toward, direction * Vector3.back);
            bool isMoon = DayLook.IsMoon(hour);
            // It fades with its light.
            sky.SetColor(Disc, now.light.linear * (isMoon ? 1.6f * Mathf.Clamp01(now.lightStrength / 0.4f) : 2.6f * Mathf.Clamp01(now.lightStrength)));
            sky.SetFloat(Moon, isMoon ? 1f : 0f);
            sky.SetFloat(Stars, now.stars);
        }
    }
}
