using UnityEngine;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// The yogurt that covers the view of whoever plays here after a hit. It runs down slowly, and stays until they wipe it.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class YogurtLens : MonoBehaviour
    {
        const float WipeTime = 0.5f;
        const float SplatTime = 0.16f;
        const float RunsDown = 55f;

        /// <summary>The one in the scene, or null.</summary>
        public static YogurtLens Current { get; private set; }

        [SerializeField] Image[] smears;

        Canvas canvas;
        Vector2[] places;
        int wiped;
        int shown;
        float age;
        float wiping = -1f;

        /// <summary>Some yogurt still blocks the view.</summary>
        public bool IsDirty => canvas.enabled;

        void Awake()
        {
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
            places = new Vector2[smears.Length];
            for (int i = 0; i < smears.Length; i++)
            {
                places[i] = smears[i].rectTransform.anchoredPosition;
            }
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        void LateUpdate()
        {
            Photographer me = Photographer.Local;
            if (me == null || !me.Stun.IsSpawned)
            {
                Hide();
                wiped = shown = 0;
                return;
            }

            PhotographerStun stun = me.Stun;
            if (wiping >= 0f)
            {
                wiping += Time.deltaTime / WipeTime;
                if (wiping >= 1f || stun.IsStunned)
                {
                    Hide();
                    return;
                }
            }
            else if (!stun.HasYogurtOnLens || stun.Hits == wiped || stun.IsSeenFromOutside)
            {
                Hide();
                return;
            }
            else
            {
                if (shown != stun.Hits)
                {
                    shown = stun.Hits;
                    age = 0f;
                }

                age += Time.deltaTime;
                PlayerControls controls = me.Movement.Controls;
                if (Prompt.Current != null)
                {
                    Prompt.Current.Show(controls.NameOf(controls.WipeLens), GameText.WipeLens);
                }

                if (controls.WipeLens.WasPressedThisFrame())
                {
                    // The hand doesn't wait for the host.
                    wiped = stun.Hits;
                    wiping = 0f;
                    stun.Wipe();
                }
            }

            canvas.enabled = true;
            Draw();
        }

        /// <summary>Leaves the yogurt in a photo, where it covered the view. Call it at the end of the frame of the photo.</summary>
        public void Smear(RenderTexture photo, Material ink)
        {
            var paint = new Material(ink);
            var corners = new Vector3[4];
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = photo;
            GL.PushMatrix();
            GL.LoadProjectionMatrix(Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f));
            GL.modelview = Matrix4x4.identity;
            foreach (Image one in smears)
            {
                paint.mainTexture = one.sprite.texture;
                paint.SetPass(0);
                Rect part = one.sprite.textureRect;
                var size = new Vector2(one.sprite.texture.width, one.sprite.texture.height);
                // From the bottom left corner, clockwise. This canvas measures in pixels of the screen.
                one.rectTransform.GetWorldCorners(corners);
                GL.Begin(GL.QUADS);
                GL.Color(one.color);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 at = PhotoFrame.FromViewport(
                        new Vector2(corners[i].x / Screen.width, corners[i].y / Screen.height), (float)Screen.width / Screen.height);
                    GL.TexCoord2((i < 2 ? part.xMin : part.xMax) / size.x, (i is 0 or 3 ? part.yMin : part.yMax) / size.y);
                    GL.Vertex3(at.x, at.y, 0f);
                }

                GL.End();
            }

            GL.PopMatrix();
            RenderTexture.active = before;
            Destroy(paint);
        }

        void Hide()
        {
            canvas.enabled = false;
            wiping = -1f;
        }

        void Draw()
        {
            for (int i = 0; i < smears.Length; i++)
            {
                float pop = Mathf.Clamp01((age - i * 0.05f) / SplatTime);
                // A bit too big, and back.
                float size = pop <= 0f ? 0f : Mathf.LerpUnclamped(0.5f, 1f, 1f + 2.7f * Mathf.Pow(pop - 1f, 3f) + 1.7f * Mathf.Pow(pop - 1f, 2f));
                Vector2 place = places[i] + Vector2.down * (RunsDown * (1f - Mathf.Exp(-age * 0.12f)));
                Vector2 scale = Vector2.one * size;
                float alpha = 1f;
                if (wiping >= 0f)
                {
                    // One stroke from left to right takes them away, one after the other.
                    float order = Mathf.InverseLerp(-900f, 900f, places[i].x) * 0.45f;
                    float share = Mathf.SmoothStep(0f, 1f, (wiping - order) / 0.55f);
                    place += new Vector2(520f, -70f) * share;
                    scale.x *= 1f + share * 0.7f;
                    scale.y *= 1f - share * 0.35f;
                    alpha = 1f - share * share;
                }

                RectTransform one = smears[i].rectTransform;
                one.anchoredPosition = place;
                one.localScale = new Vector3(scale.x, scale.y, 1f);
                smears[i].color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }
}
