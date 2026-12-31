using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The two trips of the van. At the beginning it brings everyone and turns around at its place, so it is ready to flee. At the end
    /// it shakes while it starts, and then goes home by the road. Each computer moves its own, because nothing depends on where it is then.
    /// </summary>
    [DefaultExecutionOrder(300)] // After the photographers have put their camera where it normally goes.
    [RequireComponent(typeof(Van), typeof(AudioSource))]
    public sealed class VanTrips : MonoBehaviour
    {
        const float Shake = 0.022f;
        const float Tilt = 1.1f;
        const float TopSpeed = 17f;
        const float Acceleration = 6f;
        // Tighter than a real van, so it stays between the fences.
        const float TurnRadius = 3.2f;
        // Behind it and above, for whoever is inside.
        static readonly Vector3 PassengerView = new(0f, 3.4f, -8.5f);
        // How long the camera takes to go from the van to the eyes of the player.
        const float ViewTime = 0.9f;
        // The way there is calculated from its end to its beginning, in steps this long.
        const float Step = 1f / 30f;
        // Where the camera is while the van arrives, from its place: on the other side of the road from where it turns around.
        static readonly Vector3 ArrivalView = new(5.5f, 2.6f, 11f);
        // How far the ground can be from the straight line between two points of the road.
        const float MostBump = 1.2f;
        // On its way to the eyes of the player the camera flies over the van, not through it.
        const float ViewHop = 1.6f;

        [Tooltip("The road home, on the ground.")]
        [SerializeField] Vector3[] road;

        AudioSource engine;
        Collider body;
        Vector3 parkedAt;
        Quaternion parkedTurn;
        Ride ride;
        bool isAway;
        bool isArriving;
        // The least time left so far. The clock shared by everyone is corrected now and then, and the van must not go back with it.
        float leastUntilHere = float.MaxValue;
        readonly List<Ride> wayHere = new();
        readonly List<Renderer> hidden = new();

        void Awake()
        {
            engine = GetComponent<AudioSource>();
            body = GetComponent<Collider>();
            parkedAt = transform.position;
            parkedTurn = transform.rotation;
            ride = Parked;
            // Backwards in time it leaves its place tail first, so it has to turn around to follow the road.
            Ride back = Parked;
            back.Heading += 180f;
            for (float time = 0f; time < MatchFlow.ArrivalTime + Step; time += Step)
            {
                Ride here = back;
                here.Heading -= 180f;
                wayHere.Add(here);
                back.Advance(road, Step);
            }
        }

        Ride Parked => new() { Place = parkedAt, Heading = parkedTurn.eulerAngles.y };

        void LateUpdate()
        {
            MatchFlow flow = MatchFlow.Current;
            bool leaves = flow != null && flow.Stage == MatchStage.Won;
            float untilHere = flow != null ? flow.UntilArrival : 0f;
            bool runs = leaves || untilHere > 0f || (flow != null && flow.IsEngineRunning);
            Sound(runs, flow);
            if (untilHere > 0f)
            {
                Arrive(untilHere);
                return;
            }

            if (isArriving)
            {
                GetOut();
            }

            if (!leaves)
            {
                if (isAway)
                {
                    Park();
                }

                transform.SetPositionAndRotation(parkedAt + (runs ? Rattle() : Vector3.zero), parkedTurn * (runs ? Sway() : Quaternion.identity));
                return;
            }

            isAway = true;
            // It would push whoever stands in front of it.
            body.enabled = false;
            Drive();
            ShowPassengers(flow);
        }

        void Park()
        {
            isAway = false;
            body.enabled = true;
            ride = Parked;
        }

        void Arrive(float untilHere)
        {
            isArriving = true;
            untilHere = leastUntilHere = Mathf.Min(leastUntilHere, untilHere);
            // Everyone already stands around its place.
            body.enabled = false;
            float step = Mathf.Min(untilHere / Step, wayHere.Count - 1);
            int before = Mathf.Min((int)step, wayHere.Count - 2);
            ride = Ride.Between(wayHere[before], wayHere[before + 1], step - before);
            transform.SetPositionAndRotation(OnGround(ride.Place) + Rattle(), ride.Turn * Sway());

            foreach (Photographer one in Photographer.All)
            {
                foreach (Renderer part in one.GetComponentsInChildren<Renderer>())
                {
                    if (!part.forceRenderingOff)
                    {
                        part.forceRenderingOff = true;
                        hidden.Add(part);
                    }
                }
            }

            if (Photographer.Local == null)
            {
                return;
            }

            if (Menu.Current == null || Menu.Current.Page == MenuPage.None)
            {
                Photographer.Local.Movement.Controls.SetPaused(true);
            }

            Transform view = Camera.main.transform;
            Vector3 from = parkedAt + parkedTurn * ArrivalView;
            Quaternion turn = Quaternion.LookRotation(ride.Place + 1.2f * Vector3.up - from);
            float share = Mathf.SmoothStep(0f, 1f, untilHere / ViewTime);
            Vector3 hop = 4f * ViewHop * share * (1f - share) * Vector3.up;
            view.SetPositionAndRotation(Vector3.Lerp(view.position, from, share) + hop, Quaternion.Slerp(view.rotation, turn, share));
        }

        void GetOut()
        {
            isArriving = false;
            leastUntilHere = float.MaxValue;
            Park();
            foreach (Renderer part in hidden)
            {
                if (part != null)
                {
                    part.forceRenderingOff = false;
                }
            }

            hidden.Clear();
            // Otherwise the menu gives them back when it closes.
            if (Photographer.Local != null && (Menu.Current == null || Menu.Current.Page == MenuPage.None))
            {
                Photographer.Local.Movement.Controls.SetPaused(false);
            }
        }

        void Sound(bool runs, MatchFlow flow)
        {
            if (runs != engine.isPlaying)
            {
                if (runs)
                {
                    engine.Play();
                }
                else
                {
                    engine.Stop();
                }
            }

            engine.volume = Effects.Loudness;
            // It coughs at first, and sounds better the closer it is to leaving.
            engine.pitch = isAway || isArriving ? 1.15f + 0.5f * ride.Speed / TopSpeed : Mathf.Lerp(0.7f, 1.1f, flow != null ? flow.Leaving : 0f);
        }

        void Drive()
        {
            ride.Advance(road, Time.deltaTime);
            transform.SetPositionAndRotation(OnGround(ride.Place) + Rattle(), ride.Turn * Sway());
        }

        // The road only has a few points, and the ground goes up and down between them. The van's own collider is off on its trips.
        static Vector3 OnGround(Vector3 place)
        {
            if (Physics.Raycast(place + MostBump * Vector3.up, Vector3.down, out RaycastHit ground, 2f * MostBump, 1 << Layers.World, QueryTriggerInteraction.Ignore))
            {
                place.y = ground.point.y;
            }

            return place;
        }

        void ShowPassengers(MatchFlow flow)
        {
            foreach (Photographer one in Photographer.All)
            {
                if (!flow.IsPassenger(one.Slot))
                {
                    continue;
                }

                foreach (Renderer part in one.GetComponentsInChildren<Renderer>())
                {
                    part.enabled = false;
                }

                if (one == Photographer.Local)
                {
                    Vector3 behind = ride.Place + ride.Turn * PassengerView;
                    Camera.main.transform.SetPositionAndRotation(behind, Quaternion.LookRotation(ride.Place + 1.6f * Vector3.up - behind));
                }
            }
        }

        static Vector3 Rattle() => Shake * Mathf.Sin(Time.time * 61f) * Vector3.up;

        static Quaternion Sway() => Quaternion.Euler(0f, 0f, Tilt * Mathf.Sin(Time.time * 23f));

        /// <summary>Where the van is on its way home.</summary>
        struct Ride
        {
            public Vector3 Place;
            public float Heading;
            public float Speed;
            int next;

            public readonly Quaternion Turn => Quaternion.Euler(0f, Heading, 0f);

            public void Advance(Vector3[] road, float time)
            {
                Speed = Mathf.MoveTowards(Speed, TopSpeed, Acceleration * time);
                if (next < road.Length)
                {
                    Vector3 way = road[next] - Place;
                    way.y = 0f;
                    if (way.magnitude < 4f)
                    {
                        next++;
                    }

                    float wanted = Quaternion.LookRotation(way).eulerAngles.y;
                    Heading = Mathf.MoveTowardsAngle(Heading, wanted, Speed / TurnRadius * Mathf.Rad2Deg * time);
                }

                Place += Speed * time * (Turn * Vector3.forward);
                if (next < road.Length)
                {
                    Place.y = Mathf.MoveTowards(Place.y, road[next].y, Speed * 0.3f * time);
                }
            }

            public static Ride Between(Ride a, Ride b, float share) => new()
            {
                Place = Vector3.Lerp(a.Place, b.Place, share),
                Heading = Mathf.LerpAngle(a.Heading, b.Heading, share),
                Speed = Mathf.Lerp(a.Speed, b.Speed, share),
            };
        }
    }
}
