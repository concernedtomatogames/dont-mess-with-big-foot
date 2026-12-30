using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Flies the camera through the forest at eye height and once from above. For looking at the map and measuring it.
    /// </summary>
    public sealed class ForestTourScenario : Scenario
    {
        const float EyeHeight = 1.6f;
        const float Speed = 7f;

        // Van, path, cabin, lake, north rocks, west pit, back to the van.
        static readonly Vector2[] Route =
        {
            new(0f, -48f), new(-9f, -37f), new(3f, -22f), new(5f, -12f), new(12f, 2f), new(20f, 22f), new(2f, 30f),
            new(-20f, 30f), new(-38f, 8f), new(-22f, -20f),
        };

        public override float TimeLimit => 90f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            Transform view = Camera.main.transform;
            Vector3 van = GameObject.Find("/World/Van").transform.position;
            view.position = OnGround(new Vector2(6.5f, -49f)) + 0.4f * Vector3.up;
            view.LookAt(van + 0.9f * Vector3.up);
            // The game fades in from Unity's logo.
            yield return test.Wait(3f);
            yield return test.Shot("van");

            Transform boat = GameObject.Find("/World/Boat").transform;
            view.position = boat.TransformPoint(new Vector3(-2.6f, 0f, 3.1f)) + 2.0f * Vector3.up;
            view.LookAt(boat.TransformPoint(new Vector3(0f, 0.4f, 0.1f)));
            yield return test.Wait(0.5f);
            yield return test.Shot("boat");
            view.position = boat.TransformPoint(new Vector3(-0.75f, 0f, 2.1f)) + 2.1f * Vector3.up;
            view.LookAt(boat.TransformPoint(new Vector3(0f, 0.3f, 0.2f)));
            yield return test.Wait(0.5f);
            yield return test.Shot("boat-inside");

            view.SetPositionAndRotation(OnGround(Route[0]), Quaternion.LookRotation(new Vector3(0f, 0f, 1f)));
            yield return test.Wait(0.5f);

            for (int i = 1; i < Route.Length; i++)
            {
                Vector2 from = Route[i - 1];
                Vector2 to = Route[i];
                float length = Vector2.Distance(from, to);
                for (float walked = 0f; walked < length; walked += Speed * Time.deltaTime)
                {
                    view.position = OnGround(Vector2.Lerp(from, to, walked / length));
                    Vector2 ahead = to - from;
                    Quaternion look = Quaternion.LookRotation(new Vector3(ahead.x, 0f, ahead.y));
                    view.rotation = Quaternion.RotateTowards(view.rotation, look, 120f * Time.deltaTime);
                    yield return null;
                }

                if (i == 3)
                {
                    yield return test.Shot("cabin");
                }
            }

            // From up there the fog would hide the map.
            RenderSettings.fog = false;
            view.SetPositionAndRotation(new Vector3(0f, 85f, -88f), Quaternion.Euler(48f, 0f, 0f));
            yield return null;
            yield return test.Shot("map");
        }

        static Vector3 OnGround(Vector2 at)
        {
            // Trees and rocks may be in the way of the camera, so only the ground counts.
            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, 50f, at.y), Vector3.down, 100f, 1 << Layers.World))
            {
                if (hit.collider.name == "Ground")
                {
                    return hit.point + Vector3.up * EyeHeight;
                }
            }

            return new Vector3(at.x, EyeHeight, at.y);
        }
    }
}
