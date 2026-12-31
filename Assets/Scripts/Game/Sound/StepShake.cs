using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Shakes the view when Bigfoot steps close to it. Only what the player sees: the photo of that frame is already taken.
    /// </summary>
    [DefaultExecutionOrder(400)] // After everything that puts the camera somewhere.
    public sealed class StepShake : MonoBehaviour
    {
        /// <summary>From here on, his steps don't move anything.</summary>
        public const float Reach = 20f;
        /// <summary>Closer than this, they can't get stronger.</summary>
        public const float Close = 4f;
        /// <summary>How long it takes, in seconds. When he runs, there is a step every 0.31 seconds.</summary>
        public const float Length = 0.3f;
        /// <summary>In degrees.</summary>
        public const float Most = 0.8f;

        // Without the zoom of the camera, in degrees.
        const float NormalView = 60f;

        float since = Length;
        int side = 1;

        /// <summary>The one in the scene.</summary>
        public static StepShake Current { get; private set; }

        /// <summary>How strong the last step was, from 0 to 1.</summary>
        public float Strength { get; private set; }

        /// <summary>How much a step shakes the view, from 0 to 1.</summary>
        public static float StrengthAt(float distance)
        {
            float near = Mathf.InverseLerp(Reach, Close, distance);
            return near * near;
        }

        /// <summary>First down, like the ground, and then back, smaller and smaller. In degrees.</summary>
        /// <param name="side">1 or -1. The view leans to the foot that landed.</param>
        public static Vector3 TurnAt(float since, float strength, int side)
        {
            if (since < 0f || since >= Length)
            {
                return Vector3.zero;
            }

            float swing = Most * strength * Mathf.Exp(-7f * since) * Mathf.Sin(since * 55f) * (1f - since / Length);
            return new Vector3(swing, 0f, 0.5f * side * swing);
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>A foot has landed.</summary>
        public void Hit(float strength)
        {
            Strength = strength;
            since = 0f;
            side = -side;
        }

        void LateUpdate()
        {
            if (since >= Length)
            {
                return;
            }

            since += Time.deltaTime;
            Photographer me = Photographer.Local;
            Camera view = Camera.main;
            // Someone must put the view straight again in every frame, or it would end up turned.
            if (!Preferences.ScreenShake || view == null || me == null || !me.GetComponent<PhotographerView>().isActiveAndEnabled)
            {
                return;
            }

            // With the zoom, the same angle would move the image much more.
            float share = Mathf.Min(1f, view.fieldOfView / NormalView);
            view.transform.rotation *= Quaternion.Euler(TurnAt(since, Strength, side) * share);
        }
    }
}
