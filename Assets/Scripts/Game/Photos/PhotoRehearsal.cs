using System.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The first photo needs code and shaders that nothing has used yet, and the game stopped for up to 0.1 s, just when Bigfoot
    /// hears it. So each computer makes one while the match loads. Nobody sees it, hears it or gets it.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class PhotoRehearsal
    {
        static bool isDone;

        public static IEnumerator Run(CameraArt art, PhotoRules rules)
        {
            if (isDone)
            {
                yield break;
            }

            isDone = true;
            // The world has to be there.
            while (Camera.main == null || ScoreFeedback.Current == null || BigFootBody.Current == null)
            {
                yield return null;
            }

            Camera view = Camera.main;
            BigFootBody.Current.Look(view);
            PhotoLight.TryFindSun(view, out _);
            var facts = new PhotoFacts { Visible = 1f, Middle = new Vector2(0.5f, 0.5f), Height = 1f, Distance = 5f, Stance = Stance.Crouching, Night = true };
            PhotoScore score = PhotoScore.Of(facts, rules);
            RenderTexture image = PhotoCapture.Take(view, art.capture, Vector2.zero, null);
            yield return new WaitForEndOfFrame();
            if (ScoreFeedback.Current == null)
            {
                // The match ended meanwhile.
                image.Release();
                yield break;
            }

            PhotoHand.Encode(image, _ => { });
            var print = new PhotoPrint(art, new PhotoInfo { Points = score.Points, Stars = (byte)score.Stars });
            print.SetPicture(image);
            print.Develop(0.1f);
            Effects.PlayAt(art.shutter, view.transform.position, 0f);
            yield return null;
            if (ScoreFeedback.Current != null)
            {
                yield return ScoreFeedback.Current.Rehearse(score, print);
            }

            print.Release();
        }
    }
}
