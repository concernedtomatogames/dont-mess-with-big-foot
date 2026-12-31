using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>What the body of the camera shows: the shots left, the cracks and the small yellow light of the flash.</summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class CameraDisplay : MonoBehaviour
    {
        [Tooltip("The camera itself. This is seen only when the camera is.")]
        [SerializeField] Renderer body;
        [SerializeField] Text counter;
        [Tooltip("One for each hit.")]
        [SerializeField] RawImage[] cracks;
        [SerializeField] Image lamp;

        Canvas canvas;
        int shownFilm = -1;

        void Awake() => canvas = GetComponent<Canvas>();

        // The body of whoever plays here only casts a shadow, and the camera at the eye isn't drawn.
        void LateUpdate() => canvas.enabled = body.enabled && body.shadowCastingMode != ShadowCastingMode.ShadowsOnly;

        public void Show(int film, int damage, bool flash)
        {
            if (film != shownFilm)
            {
                shownFilm = film;
                counter.text = film.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            for (int i = 0; i < cracks.Length; i++)
            {
                cracks[i].enabled = i < damage;
            }

            lamp.enabled = flash;
        }
    }
}
