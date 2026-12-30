using System.Collections;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Checks the sync test itself. Everyone runs in circles faster than a photographer can, and the host sends events.
    /// </summary>
    public sealed class CirclesScenario : Scenario
    {
        const string EventMessage = "playtest.event";
        const float Seconds = 10f;
        const float Radius = 3f;
        const float Speed = 6f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitUntil(() => Photographer.All.Count == test.Players, 20f, "to see everyone");
            NetworkManager manager = NetworkManager.Singleton;
            if (!manager.IsHost)
            {
                manager.CustomMessagingManager.RegisterNamedMessageHandler(EventMessage, (_, reader) =>
                {
                    reader.ReadValueSafe(out int number);
                    SyncEvents.Raise("circles " + number);
                });
            }

            Transform me = Photographer.Local.transform;
            // This moves the photographer by hand, through anything in the way.
            me.GetComponent<PhotographerMovement>().enabled = false;
            me.GetComponent<CharacterController>().enabled = false;
            Vector3 center = me.position + Radius * Vector3.left;
            float startedAt = Time.time;
            int sent = 0;
            test.StartCoroutine(test.SharedShot("circles"));
            while (Time.time - startedAt < Seconds)
            {
                float angle = (Time.time - startedAt) * Speed / Radius;
                me.SetPositionAndRotation(
                    center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Radius,
                    Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f));

                if (manager.IsHost && Time.time - startedAt > 1f + sent)
                {
                    sent++;
                    SyncEvents.Raise("circles " + sent);
                    using var writer = new FastBufferWriter(4, Allocator.Temp);
                    writer.WriteValueSafe(sent);
                    manager.CustomMessagingManager.SendNamedMessageToAll(EventMessage, writer);
                }

                yield return null;
            }

            // Let the last positions and events arrive.
            yield return test.Wait(1f);
        }
    }
}
