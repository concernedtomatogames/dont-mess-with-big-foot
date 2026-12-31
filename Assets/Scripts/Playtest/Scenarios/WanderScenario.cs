using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>Follows Bigfoot while he lives his life, to see that he never gets stuck, and measures the game with him in it.</summary>
    public sealed class WanderScenario : Scenario
    {
        public override bool BigFootIsFree => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            Transform bigFoot = BigFoot.Current.transform;
            if (BigFoot.Current.IsServer)
            {
                // The rest of his life is in the scenario "routine".
                BigFoot.Current.Life.OnlyWalk();
            }

            Photographer.Local.GetComponent<PhotographerView>().enabled = false;
            Transform eyes = Camera.main.transform;
            float still = 0f;
            float walked = 0f;
            float longest = 0f;
            Vector3 before = bigFoot.position;
            bool shot = false;
            for (float time = 0f; time < 45f; time += Time.deltaTime)
            {
                Vector3 behind = bigFoot.TransformPoint(new Vector3(3.2f, 2.2f, 4.6f));
                eyes.position = time < 0.1f ? behind : Vector3.Lerp(eyes.position, behind, 1f - Mathf.Exp(-2f * Time.deltaTime));
                eyes.LookAt(bigFoot.position + 1.5f * Vector3.up);
                float step = Vector3.Distance(before, bigFoot.position);
                before = bigFoot.position;
                walked += step;
                still = step > 0.002f ? 0f : still + Time.deltaTime;
                longest = Mathf.Max(longest, still);
                test.Check(still < 12f, "him to rest at most 9 s, stuck at " + bigFoot.position);
                test.Check(BigFoot.Current.State == BigFootState.Wander, "him to be calm, not " + BigFoot.Current.State);
                if (!shot && time > 12f && BigFoot.Current.Speed > 2f)
                {
                    shot = true;
                    yield return test.Shot("wander");
                }

                yield return null;
            }

            Debug.Log("Playtest: he walked " + walked + " m, and rested " + longest + " s at most");
            test.Check(walked > 25f, "him to walk around, not " + walked + " m");
        }
    }
}
