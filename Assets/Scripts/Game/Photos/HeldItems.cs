using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>A Polaroid and up to three photos, held by nobody in first person or by <see cref="PhotographerBody"/>.</summary>
    public sealed class HeldItems : MonoBehaviour
    {
        public const int Photos = 3;
        /// <summary>From the middle to the edge of a photo, in meters.</summary>
        const float HalfPhoto = 0.0535f;
        /// <summary>From one photo to the next when they are side by side.</summary>
        const float SideBySide = 0.095f;

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

        [SerializeField] Transform polaroid;
        [SerializeField] CameraDisplay display;
        [Tooltip("One for each photo in the hand, from left to right.")]
        [SerializeField] Renderer[] prints;

        MaterialPropertyBlock block;

        /// <summary>Puts the camera there, in world space.</summary>
        public void PlaceCamera(Vector3 position, Quaternion rotation) => polaroid.SetPositionAndRotation(position, rotation);

        /// <summary>The film, the cracks and the light of the flash, on the body of the camera.</summary>
        public CameraDisplay Display => display;

        /// <summary>Hides the photos that are no longer in the hand, and leaves the rest where they are.</summary>
        public void KeepPhotos(int count)
        {
            for (int i = count; i < prints.Length; i++)
            {
                prints[i].gameObject.SetActive(false);
            }
        }

        /// <summary>How many photos can be seen. For the playtests.</summary>
        public int PhotosShown => System.Array.FindAll(prints, one => one.gameObject.activeSelf).Length;

        /// <summary>
        /// Opens the photos like a fan, or puts them side by side, in world space. The place is the bottom of the fan, and its forward is where the
        /// photos look.
        /// </summary>
        /// <param name="row">0 is the fan, and 1 is side by side.</param>
        /// <param name="chosen">The one that sticks out in front of the others, or -1.</param>
        /// <param name="standOut">How much it sticks out, from 0 to 1.</param>
        public void PlacePhotos(Vector3 position, Quaternion rotation, IReadOnlyList<PhotoPrint> photos, float row, int chosen, float standOut,
            float photoScale)
        {
            block ??= new MaterialPropertyBlock();
            int count = Mathf.Min(photos.Count, Photos);
            float size = photoScale * transform.lossyScale.x;
            for (int i = 0; i < prints.Length; i++)
            {
                bool shows = i < count;
                if (prints[i].gameObject.activeSelf != shows)
                {
                    prints[i].gameObject.SetActive(shows);
                }

                if (!shows)
                {
                    continue;
                }

                // Seen from the front, the first one is on the left and the last one on top.
                float raised = i == chosen ? standOut : 0f;
                float fromMiddle = i - (count - 1) / 2f;
                Quaternion tilt = rotation * Quaternion.Euler(0f, 0f, fromMiddle * Mathf.Lerp(16f, 3.5f, row) * (1f - raised));
                Vector3 place = position + tilt * new Vector3(0f, (HalfPhoto + 0.012f * raised) * size, 0f)
                    + rotation * new Vector3(-fromMiddle * SideBySide * row, 0f, 0.0045f * i + 0.014f * raised) * size;
                prints[i].transform.SetPositionAndRotation(place, tilt);
                prints[i].transform.localScale = Vector3.one * photoScale;
                block.SetTexture(BaseMap, photos[i].Texture);
                block.SetTexture(EmissionMap, photos[i].Texture);
                prints[i].SetPropertyBlock(block, 0);
            }
        }
    }
}
