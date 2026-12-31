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
        const float Speed = 13f;

        // Up the path past the lake to the cabin, the river, the foot of the mountain, the cliff, and back to the van.
        static readonly Vector2[] Route =
        {
            new(0f, -98f), new(-15f, -76f), new(3f, -46f), new(8f, -32f), new(9f, -17f), new(1f, -3f), new(-9f, 14f), new(-12f, 32f),
            new(-2f, 50f), new(3f, 64f), new(-6f, 78f), new(50f, 60f), new(88f, 42f), new(134f, 30f), new(100f, 108f), new(10f, 116f), new(-90f, 100f), new(-130f, 40f), new(-110f, -30f), new(-20f, -88f),
        };

        public override float TimeLimit => 100f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            Transform view = Camera.main.transform;
            Vector3 van = GameObject.Find("/World/Van").transform.position;
            view.position = OnGround(new Vector2(7.5f, -99.5f)) + 0.4f * Vector3.up;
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

            Transform cabin = GameObject.Find("/World/Cabin").transform;
            yield return Home(new Vector3(1.6f, 1.6f, -14f), new Vector3(0.3f, 3.2f, 0f), "home");
            yield return Home(new Vector3(-1.2f, 1.9f, -8f), new Vector3(-0.3f, 2.4f, -3f), "home-door");
            yield return Home(new Vector3(1.9f, 2.1f, -2.6f), new Vector3(-0.9f, 1.3f, 2.2f), "home-inside");
            yield return Home(new Vector3(-1.6f, 2.2f, 2.6f), new Vector3(3f, 1.2f, -0.4f), "home-tv");
            yield return Home(new Vector3(-0.55f, 2.15f, 2.01f), new Vector3(0.18f, 2.03f, 2.7f), "home-machine");
            yield return Home(new Vector3(12f, 3f, -8f), new Vector3(1.5f, 3.4f, 0f), "home-chimney");

            IEnumerator Home(Vector3 from, Vector3 at, string name)
            {
                view.position = cabin.position + from;
                view.LookAt(cabin.position + at);
                yield return test.Wait(0.5f);
                yield return test.Shot(name);
            }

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

                if (i == 2)
                {
                    yield return test.Shot("to-the-lake");
                }
                else if (i == 10)
                {
                    yield return test.Shot("cabin");
                }
            }

            // The limits of the forest.
            yield return Look(new Vector2(36f, 82f), new Vector3(-14f, 34f, 170f), "mountain");
            // From the air, because boulders hide the drop from the ground.
            view.position = new Vector3(-158f, 12f, -70f);
            view.LookAt(new Vector3(-140f, -10f, -10f));
            yield return test.Wait(0.7f);
            yield return test.Shot("cliff");
            yield return Look(new Vector2(139f, -30f), new Vector3(158f, -2f, 20f), "river");
            yield return Look(new Vector2(3f, -46f), new Vector3(-70f, 4f, -60f), "far");

            // From up there the fog would hide the map.
            RenderSettings.fog = false;
            Camera.main.farClipPlane = 1000f;
            view.SetPositionAndRotation(new Vector3(0f, 165f, -215f), Quaternion.Euler(42f, 0f, 0f));
            yield return null;
            yield return test.Wait(0.7f);
            yield return test.Shot("map");

            IEnumerator Look(Vector2 from, Vector3 at, string name)
            {
                view.position = OnGround(from);
                view.LookAt(at);
                yield return test.Wait(0.7f);
                yield return test.Shot(name);
            }
        }

        static Vector3 OnGround(Vector2 at)
        {
            // Trees and rocks may be in the way of the camera, so only the ground counts.
            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, 150f, at.y), Vector3.down, 250f, 1 << Layers.World))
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
