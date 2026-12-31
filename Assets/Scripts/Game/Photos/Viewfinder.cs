using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>What the player sees with the camera at the eye. Its lines and blades are drawn by Viewfinder.shader.</summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class Viewfinder : MonoBehaviour
    {
        /// <summary>When the lens is closed, and when it starts to open, as a share of its time.</summary>
        const float ClosedAt = 0.09f;
        const float OpensAt = 0.68f;
        const float FirstLookTime = 0.16f;

        static readonly int Closed = Shader.PropertyToID("_Closed");
        static readonly int Sun = Shader.PropertyToID("_Sun");

        /// <summary>The one in the scene, or null.</summary>
        public static Viewfinder Current { get; private set; }

        [SerializeField] RawImage view;
        [Tooltip("The colors that separate at the edges. The photo is copied from the screen, so it has them too.")]
        [SerializeField] Volume glass;
        [SerializeField] Color noFilm = Color.red;
        [SerializeField] Text zoomLabel;
        [SerializeField] Text filmLabel;
        [SerializeField] Image flashIcon;
        [Tooltip("One for each hit.")]
        [SerializeField] RawImage[] cracks;

        Canvas canvas;
        Material material;
        float shownFor;
        float shownZoom;
        int shownFilm = -1;

        public bool IsVisible => canvas.enabled;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = glass.enabled = false;
            // A copy, so playing never changes the file.
            material = view.material = new Material(view.material);
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        void OnDestroy() => Destroy(material);

        /// <summary>Call it once per frame.</summary>
        /// <param name="raising">1 when the camera is at the eye.</param>
        /// <param name="sinceShot">Time since the last photo, as a share of what the lens needs.</param>
        public void Show(float raising, float zoom, float sinceShot)
        {
            canvas.enabled = raising >= 1f;
            // Not on Low, the first quality level.
            glass.enabled = canvas.enabled && QualitySettings.GetQualityLevel() > 0;
            if (!canvas.enabled)
            {
                shownFor = 0f;
                return;
            }

            // The view starts dark, as when the eye gets to the eyepiece.
            shownFor += Time.deltaTime;
            float closed = 1f - Mathf.SmoothStep(0f, 1f, shownFor / FirstLookTime);
            if (sinceShot < ClosedAt)
            {
                closed = Mathf.Max(closed, sinceShot / ClosedAt);
            }
            else if (sinceShot < 1f)
            {
                closed = Mathf.Max(closed, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(OpensAt, 1f, sinceShot)));
            }

            material.SetFloat(Closed, closed);
            zoomLabel.canvasRenderer.SetAlpha(1f - closed);
            filmLabel.canvasRenderer.SetAlpha(1f - closed);
            flashIcon.canvasRenderer.SetAlpha(1f - closed);
            float rounded = Mathf.Round(zoom * 10f) / 10f;
            if (!Mathf.Approximately(rounded, shownZoom))
            {
                shownZoom = rounded;
                zoomLabel.text = "x" + rounded.ToString("0.0", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>The condition of the camera. Call it after <see cref="Show"/>.</summary>
        /// <param name="sun">Where the sun is in the photo, if it is in it.</param>
        public void ShowCamera(int film, int damage, bool flash, Vector2? sun)
        {
            if (film != shownFilm)
            {
                shownFilm = film;
                filmLabel.text = film.ToString(CultureInfo.InvariantCulture);
                filmLabel.color = film > 0 ? zoomLabel.color : noFilm;
            }

            flashIcon.enabled = flash;
            for (int i = 0; i < cracks.Length; i++)
            {
                cracks[i].enabled = i < damage;
            }

            material.SetVector(Sun, ForShader(sun));
        }

        /// <summary>From the middle of the photo, and how strong. SunFlare.hlsl draws it.</summary>
        internal static Vector4 ForShader(Vector2? sun) => sun is { } place ? new Vector4(place.x - 0.5f, place.y - 0.5f, 1f, 0f) : Vector4.zero;
    }
}
