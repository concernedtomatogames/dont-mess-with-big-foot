using UnityEngine;

namespace DontMess
{
    /// <summary>What the light does to a photo: the sun in the lens, the dark and the glare of a window.</summary>
    public static class PhotoLight
    {
        /// <summary>With this much of <see cref="DayTime.Darkness"/>, a photo needs the flash.</summary>
        public const float NeedsFlash = 0.5f;

        const float FarAway = 300f;

        public static float Hour => MatchClock.Current != null ? MatchClock.Current.Hour : DayTime.Noon;

        public static bool IsNight => NeedsFlashAt(Hour);

        public static bool NeedsFlashAt(float hour) => DayTime.Darkness(hour) >= NeedsFlash;

        /// <param name="distance">From the camera to Bigfoot, in meters.</param>
        /// <param name="range">How far the flash of that camera reaches.</param>
        public static bool IsTooDark(float hour, bool flash, float distance, float range) => NeedsFlashAt(hour) && !(flash && distance <= range);

        /// <summary>
        /// Where the sun is in the photo, from (0, 0) in its bottom left corner to (1, 1). False if it isn't in it, or if
        /// something is in front.
        /// </summary>
        public static bool TryFindSun(Camera camera, out Vector2 place)
        {
            place = default;
            if (DayLight.Current == null || DayLook.IsMoon(DayLight.Current.Hour) || Weather.Now.HidesSun)
            {
                return false;
            }

            Vector3 eye = camera.transform.position;
            Vector3 way = -DayLight.Current.transform.forward;
            Vector3 view = camera.WorldToViewportPoint(eye + way * camera.farClipPlane);
            place = PhotoFrame.FromViewport(view, camera.aspect);
            return view.z > 0f && PhotoFrame.Contains(place)
                && !Physics.Raycast(eye, way, FarAway, Layers.BlocksSight, QueryTriggerInteraction.Collide);
        }

        /// <summary>There is a window between the camera and that place.</summary>
        public static bool IsBehindGlass(Vector3 eye, Vector3 place) =>
            Physics.Linecast(eye, place, Layers.Glass, QueryTriggerInteraction.Collide);
    }
}
