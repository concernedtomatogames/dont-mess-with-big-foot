using System.Collections;
using System.Globalization;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>Looks at the lake and at the forest at several hours, and then at a whole day that takes some seconds.</summary>
    public sealed class DayScenario : Scenario
    {
        const float WholeDay = 14f;

        static readonly float[] Hours = { 6f, 9f, 15f, 17.8f, 18.9f, 19.6f, 23f };

        public override float TimeLimit => 90f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            Transform view = Camera.main.transform;
            DayLight day = DayLight.Current;
            Vector3 lake = GameObject.Find("/World/Lake").transform.position;
            Transform cabin = GameObject.Find("/World/Cabin").transform;
            // The game fades in from Unity's logo.
            yield return test.Wait(3f);
            foreach (float hour in Hours)
            {
                day.Held = hour;
                string name = hour.ToString("00.0", CultureInfo.InvariantCulture).Replace('.', '-');
                view.SetPositionAndRotation(lake + new Vector3(16f, 2.6f, -9f), Quaternion.Euler(-4f, -80f, 0f));
                yield return test.Wait(0.4f);
                yield return test.Shot("lake-" + name);
                view.position = cabin.position + new Vector3(5f, 1.9f, -21f);
                view.LookAt(cabin.position + new Vector3(-1f, 4f, 0f));
                yield return test.Wait(0.4f);
                yield return test.Shot("cabin-" + name);
            }

            view.SetPositionAndRotation(lake + new Vector3(0f, 2.6f, 17f), Quaternion.Euler(-24f, 178f, 0f));
            yield return test.Wait(0.4f);
            yield return test.Shot("moon");
            view.SetPositionAndRotation(lake + new Vector3(16f, 2.6f, -9f), Quaternion.Euler(-4f, -80f, 0f));

            float before = 0f;
            for (float passed = 0f; passed < WholeDay; passed += Time.deltaTime)
            {
                day.Held = Mathf.Lerp(DayTime.Start, DayTime.End, passed / WholeDay);
                yield return null;
                test.Check(day.Hour >= before, "the day to go forward");
                before = day.Hour;
            }
        }
    }
}
