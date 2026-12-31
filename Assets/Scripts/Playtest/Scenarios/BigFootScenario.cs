using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Looks at Bigfoot and his faces from up close, then steps back until each of his levels of detail had its turn.
    /// For one player. "bigfoot-moves" is the one that compares what several see.
    /// </summary>
    public sealed class BigFootScenario : Scenario
    {
        public override IEnumerator Run(PlaytestRunner test)
        {
            Camera camera = Camera.main;
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            Transform bigFoot = BigFoot.Current.transform;
            BigFoot.Current.MakePuppet(true);
            Photographer.Local.GetComponent<PhotographerView>().enabled = false;
            Transform home = GameObject.Find("/World/BigFootHome").transform;
            BigFoot.Current.PutAt(home.position, home.eulerAngles.y);
            yield return null;
            var group = bigFoot.GetComponent<LODGroup>();
            LOD[] levels = group.GetLODs();
            Vector3 middle = bigFoot.position + 1.5f * Vector3.up;

            Vector3 cabin = GameObject.Find("/World/Cabin").transform.position;
            test.Check(Vector3.Dot(bigFoot.forward, (bigFoot.position - cabin).normalized) > 0.9f, "his back to the cabin");
            camera.transform.position = bigFoot.position + bigFoot.TransformDirection(new Vector3(0.9f, 1.5f, 4.6f));
            camera.transform.LookAt(middle);
            // The game fades in from Unity's logo.
            yield return test.Wait(3f);
            yield return test.Shot("close");

            var face = bigFoot.GetComponent<BigFootFace>();
            camera.transform.position = bigFoot.position + bigFoot.TransformDirection(new Vector3(0.5f, 2.45f, 2.1f));
            camera.transform.LookAt(bigFoot.position + 2.4f * Vector3.up);
            test.Check(face.ShareOf(BigFootExpression.Usual) == 1f, "his usual face");
            yield return test.WaitUntil(() => face.IsBlinking, 2f * BigFootFace.BlinkEvery, "him to blink");
            yield return test.Shot("blink");
            yield return test.WaitUntil(() => !face.IsBlinking, 1f, "his eyes again");
            BigFoot.Current.Perform(BigFootState.Chase);
            yield return test.WaitUntil(() => face.ShareOf(BigFootExpression.Mad) == 1f && !face.IsBlinking, 1f, "a mad face");
            yield return test.Shot("mad");
            foreach ((BigFootState state, BigFootExpression expression) in new[]
            {
                (BigFootState.Notice, BigFootExpression.Surprised), (BigFootState.Admire, BigFootExpression.Happy),
            })
            {
                BigFoot.Current.Perform(state);
                yield return test.WaitUntil(() => face.ShareOf(expression) == 1f && !face.IsBlinking, 1f, "his " + expression + " face");
                yield return test.Shot(expression.ToString().ToLowerInvariant());
            }

            BigFoot.Current.Perform(BigFootState.Wander);
            yield return test.WaitUntil(() => face.ShareOf(BigFootExpression.Mad) == 0f, 1f, "his mad face to go away");

            float nearest = 1f;
            for (int i = 0; i < levels.Length; i++)
            {
                // The middle of the range where this level should show.
                float height = (nearest + Mathf.Max(levels[i].screenRelativeTransitionHeight, 0.03f)) / 2f;
                nearest = levels[i].screenRelativeTransitionHeight;
                float distance = group.size * QualitySettings.lodBias /
                    (2f * height * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
                camera.transform.position = middle + bigFoot.TransformDirection(new Vector3(0f, 0.45f, 0.9f).normalized) * distance;
                camera.transform.LookAt(middle);
                yield return test.Wait(0.5f);

                for (int other = 0; other < levels.Length; other++)
                {
                    test.Check(levels[other].renderers[0].isVisible == (other == i),
                        "only level " + i + " at " + distance.ToString("0") + " m, asked about level " + other);
                }
            }
        }
    }
}
