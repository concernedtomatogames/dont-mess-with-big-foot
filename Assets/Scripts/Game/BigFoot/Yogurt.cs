using System;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// A yogurt in the air. Every computer moves it along the same path with the clock of the match, and the host decides
    /// what it hits.
    /// </summary>
    public sealed class Yogurt : NetworkBehaviour
    {
        /// <summary>Whoever is this close to the splash gets it too, in meters.</summary>
        public const float SplashRadius = 1.15f;
        const float BodyRadius = 0.5f;
        const float LongestFlight = 2.2f;
        // Long enough for the news to reach everyone.
        const float GoneAfter = 1.5f;
        // How long a client waits for the host to say where it landed.
        const float Patience = 0.25f;

        struct Start : INetworkSerializeByMemcpy
        {
            public Vector3 From;
            public Vector3 Velocity;
            public double At;
            public int Number;
        }

        [SerializeField] Transform cup;
        [SerializeField] Renderer[] parts;

        readonly NetworkVariable<Start> start = new();
        // Server time, on this computer's clock.
        double leftAt;
        bool landed;
        float landedAt;
        float flown;
        float waited;

        /// <summary>Only on the host: it ended, on someone or not.</summary>
        public event Action<bool> Landed;

        /// <summary>Before it is spawned.</summary>
        public void Launch(int number, Vector3 from, Vector3 velocity, double at) =>
            start.Reset(new Start { Number = number, From = from, Velocity = velocity, At = at });

        public override void OnNetworkSpawn()
        {
            transform.position = start.Value.From;
            // A client's clock of the match is always a bit behind the news, so that they arrive in time. If the yogurt followed that
            // clock, the news of its landing would find it a meter away. If this news is the one that came late, it starts further on.
            double behind = IsServer ? 0 : NetworkManager.NetworkTimeSystem.ServerBufferSec;
            leftAt = Math.Min(start.Value.At - behind, NetworkManager.ServerTime.Time);
            SyncEvents.Raise("yogurt " + start.Value.Number + " thrown");
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && !landed)
            {
                Landed?.Invoke(false);
            }
        }

        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (landed)
            {
                if (IsServer && Time.time - landedAt > GoneAfter)
                {
                    NetworkObject.Despawn();
                }

                return;
            }

            Start path = start.Value;
            float time = Mathf.Clamp((float)(NetworkManager.ServerTime.Time - leftAt), flown, LongestFlight);
            Vector3 before = YogurtFlight.At(path.From, path.Velocity, flown);
            Vector3 now = YogurtFlight.At(path.From, path.Velocity, time);
            if (IsServer)
            {
                flown = time;
                transform.position = now;
                CheckHits(before, now, time);
            }
            else if (waited < Patience && now != before && YogurtFlight.Hits(before, now, out RaycastHit hit))
            {
                // It would look odd to fly into the ground and splash there a moment later. It doesn't wait at people: the host
                // sees them a moment later than they see themselves, so it may say that they got away.
                waited += Time.deltaTime;
                transform.position = hit.point;
            }
            else
            {
                flown = time;
                transform.position = now;
            }

            // It turns forward while it flies.
            Vector3 way = path.Velocity;
            way.y = 0f;
            cup.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(40f + flown * 620f, 0f, 0f);
            if (YogurtSplash.Current != null)
            {
                YogurtSplash.Current.Trail(transform.position, Time.deltaTime);
            }
        }

        void CheckHits(Vector3 before, Vector3 now, float time)
        {
            Photographer victim = FindVictim(before, now, out Vector3 end);
            if (victim != null)
            {
                Land(end, Vector3.up, victim);
                return;
            }

            if (now != before && YogurtFlight.Hits(before, now, out RaycastHit hit))
            {
                Land(hit.point, hit.normal, FindNear(hit.point));
            }
            else if (time >= LongestFlight)
            {
                Land(now, Vector3.up, null);
            }
        }

        /// <param name="end">Where it touches them.</param>
        static Photographer FindVictim(Vector3 before, Vector3 now, out Vector3 end)
        {
            const int steps = 3;
            for (int i = 0; i <= steps; i++)
            {
                end = Vector3.Lerp(before, now, (float)i / steps);
                foreach (Photographer one in Photographer.All)
                {
                    if (one.Stun.CanBeHit && DistanceTo(one, end) < BodyRadius)
                    {
                        return one;
                    }
                }
            }

            end = now;
            return null;
        }

        static Photographer FindNear(Vector3 splash)
        {
            Photographer nearest = null;
            float best = SplashRadius;
            foreach (Photographer one in Photographer.All)
            {
                float distance = DistanceTo(one, splash);
                if (one.Stun.CanBeHit && distance < best && BigFootSenses.IsClear(splash + Vector3.up * 0.2f, one.transform.position + Vector3.up * 0.5f))
                {
                    best = distance;
                    nearest = one;
                }
            }

            return nearest;
        }

        /// <summary>From the middle of a person to a point.</summary>
        static float DistanceTo(Photographer who, Vector3 point)
        {
            float height = who.Movement.Stance == Stance.Crouching ? 0.9f : 1.6f;
            Vector3 way = point - who.transform.position;
            way.y -= Mathf.Clamp(way.y, 0.25f, height);
            return way.magnitude;
        }

        void Land(Vector3 point, Vector3 normal, Photographer victim)
        {
            landed = true;
            landedAt = Time.time;
            if (victim != null)
            {
                Vector3 push = start.Value.Velocity;
                push.y = 0f;
                victim.Stun.Hit(push.normalized);
            }

            SplashRpc(point, normal, victim != null ? victim.Slot : -1);
            Landed?.Invoke(victim != null);
        }

        [Rpc(SendTo.Everyone)]
        void SplashRpc(Vector3 point, Vector3 normal, int victim)
        {
            landed = true;
            transform.position = point;
            foreach (Renderer part in parts)
            {
                part.enabled = false;
            }

            if (YogurtSplash.Current != null)
            {
                Vector3 way = start.Value.Velocity;
                YogurtSplash.Current.Splash(point, normal, new Vector3(way.x, 0f, way.z).normalized, victim >= 0, start.Value.Number);
            }

            SyncEvents.Raise("yogurt " + start.Value.Number + (victim >= 0 ? " hit player " + victim : " missed"));
        }
    }
}
