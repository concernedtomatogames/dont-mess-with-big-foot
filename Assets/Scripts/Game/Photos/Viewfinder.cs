using System.Globalization;
using UnityEngine;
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

        /// <summary>The one in the scene, or null.</summary>
        public static Viewfinder Current { get; private set; }

        [SerializeField] RawImage view;
        [SerializeField] Text zoomLabel;

        Canvas canvas;
        Material material;
        float shownFor;
        float shownZoom;

        public bool IsVisible => canvas.enabled;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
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
            float rounded = Mathf.Round(zoom * 10f) / 10f;
            if (!Mathf.Approximately(rounded, shownZoom))
            {
                shownZoom = rounded;
                zoomLabel.text = "x" + rounded.ToString("0.0", CultureInfo.InvariantCulture);
            }
        }
    }
}
