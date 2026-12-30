using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Looks at the lake from the shore for a few seconds, with water on most of the screen. That is when it costs the most.
    /// </summary>
    public sealed class LakeScenario : Scenario
    {
        const float Seconds = 8f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            Transform view = Camera.main.transform;
            Vector3 lake = GameObject.Find("/World/Lake").transform.position;
            view.SetPositionAndRotation(lake + new Vector3(-11f, 1.85f, -13f), Quaternion.Euler(14f, 20f, 0f));
            // The game fades in from Unity's logo.
            yield return test.Wait(3f);
            yield return test.Shot("lake");

            // Close to the sand, to see the waves climb it.
            view.SetPositionAndRotation(lake + new Vector3(-7f, 1.75f, -12.8f), Quaternion.Euler(32f, 15f, 0f));
            for (float passed = 0f; passed < Seconds; passed += Time.deltaTime)
            {
                yield return null;
            }

            yield return test.Shot("lake-shore");
        }
    }
}
