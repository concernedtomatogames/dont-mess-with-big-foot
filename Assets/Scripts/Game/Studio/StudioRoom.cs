using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The room where the group meets, next to the parked van. It is only there while the studio is open. The menu looks at it from
    /// inside, and each of its pages has a view of its own. ArtSource/Studio/build_studio.py makes the model.
    /// </summary>
    public sealed class StudioRoom : MonoBehaviour
    {
        // How fast the eyes go from one view to another.
        const float Glide = 3.2f;
        // They are the eyes of someone, not a tripod. In degrees.
        const float Sway = 0.35f;
        // The views are made for this shape of the screen. On a narrower one, as much is in view from side to side.
        const float Shape = 16f / 9f;

        [Tooltip("The model, its lamps and the photos.")]
        [SerializeField] GameObject room;
        [Tooltip("In front of the photo wall.")]
        [SerializeField] Transform wall;
        [Tooltip("Towards the clothes, the map and the albums.")]
        [SerializeField] Transform things;
        [Tooltip("Towards the group, who pose in front of the curtain.")]
        [SerializeField] Transform people;
        [Tooltip("Nearer to the player's own character.")]
        [SerializeField] Transform clothes;
        [Tooltip("From the top to the bottom of the screen, in degrees.")]
        [SerializeField] float angle = 50f;

        Vector3 place;
        Quaternion turn;

        void Awake() => room.SetActive(false);

        /// <summary>Call it every frame.</summary>
        /// <param name="page">The one that the menu shows.</param>
        public void Look(Camera eyes, MenuPage page)
        {
            Transform wanted = page switch
            {
                MenuPage.Albums or MenuPage.Packing => things,
                MenuPage.Character => people,
                MenuPage.Clothes => clothes,
                _ => wall,
            };
            float share = room.activeSelf ? 1f - Mathf.Exp(-Glide * Time.unscaledDeltaTime) : 1f;
            place = Vector3.Lerp(place, wanted.position, share);
            turn = Quaternion.Slerp(turn, wanted.rotation, share);
            Show(true);
            float time = Time.unscaledTime;
            Quaternion sway = Quaternion.Euler(Sway * Mathf.Sin(time * 0.53f), Sway * Mathf.Sin(time * 0.37f), 0f);
            eyes.transform.SetPositionAndRotation(place, turn * sway);
            eyes.fieldOfView = AngleFor(eyes.aspect, angle);
        }

        public void Leave() => Show(false);

        /// <summary>From the top to the bottom, on a screen of any shape.</summary>
        public static float AngleFor(float aspect, float angle) => aspect >= Shape ? angle
            : 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad) * Shape / aspect);

        void Show(bool shows)
        {
            if (room.activeSelf != shows)
            {
                room.SetActive(shows);
            }
        }
    }
}
