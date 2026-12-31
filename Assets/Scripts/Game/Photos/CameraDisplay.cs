using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>What the body of the camera shows: the shots left, the cracks, the small yellow light of the flash and its skin.</summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class CameraDisplay : MonoBehaviour
    {
        [Tooltip("The camera itself. This is seen only when the camera is.")]
        [SerializeField] Renderer body;
        [SerializeField] Text counter;
        [Tooltip("One for each hit.")]
        [SerializeField] RawImage[] cracks;
        [SerializeField] Image lamp;
        [Tooltip("Only the yogurt skin has them.")]
        [SerializeField] RawImage[] stains;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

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

        /// <summary>The model has a plain color for each part, so gold is only another color for each of them.</summary>
        public void Wear(CameraSkin skin)
        {
            Material[] parts = body.sharedMaterials;
            for (int i = 0; i < parts.Length; i++)
            {
                MaterialPropertyBlock block = null;
                if (skin == CameraSkin.Golden)
                {
                    block = new MaterialPropertyBlock();
                    block.SetColor(BaseColor, CameraSkins.Gild(parts[i].GetColor(BaseColor)));
                }

                body.SetPropertyBlock(block, i);
            }

            foreach (RawImage one in stains)
            {
                one.enabled = skin == CameraSkin.Yogurt;
            }
        }
    }
}
