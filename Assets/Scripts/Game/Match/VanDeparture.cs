using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// What everyone sees and hears of the van at the end: it shakes while it starts, and then it goes home by the road. Each
    /// computer moves its own, because nothing depends on where it is any more.
    /// </summary>
    [DefaultExecutionOrder(300)] // After the photographers have put their camera where it normally goes.
    [RequireComponent(typeof(Van), typeof(AudioSource))]
    public sealed class VanDeparture : MonoBehaviour
    {
        const float Shake = 0.022f;
        const float Tilt = 1.1f;
        const float TopSpeed = 17f;
        const float Acceleration = 6f;
        // Tighter than a real van, so it stays between the fences.
        const float TurnRadius = 3.2f;
        // Behind it and above, for whoever is inside.
        static readonly Vector3 PassengerView = new(0f, 3.4f, -8.5f);

        [Tooltip("The road home, on the ground.")]
        [SerializeField] Vector3[] road;

        AudioSource engine;
        Collider body;
        Vector3 parkedAt;
        Quaternion parkedTurn;
        Vector3 place;
        float heading;
        float speed;
        int next;
        bool isAway;

        void Awake()
        {
            engine = GetComponent<AudioSource>();
            body = GetComponent<Collider>();
            parkedAt = place = transform.position;
            parkedTurn = transform.rotation;
            heading = parkedTurn.eulerAngles.y;
        }

        void LateUpdate()
        {
            MatchFlow flow = MatchFlow.Current;
            bool leaves = flow != null && flow.Stage == MatchStage.Won;
            bool runs = leaves || (flow != null && flow.IsEngineRunning);
            Sound(runs, flow);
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
            place = parkedAt;
            heading = parkedTurn.eulerAngles.y;
            speed = 0f;
            next = 0;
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
            engine.pitch = isAway ? 1.15f + 0.5f * speed / TopSpeed : Mathf.Lerp(0.7f, 1.1f, flow != null ? flow.Leaving : 0f);
        }

        void Drive()
        {
            speed = Mathf.MoveTowards(speed, TopSpeed, Acceleration * Time.deltaTime);
            if (next < road.Length)
            {
                Vector3 way = road[next] - place;
                way.y = 0f;
                if (way.magnitude < 4f)
                {
                    next++;
                }

                float wanted = Quaternion.LookRotation(way).eulerAngles.y;
                heading = Mathf.MoveTowardsAngle(heading, wanted, speed / TurnRadius * Mathf.Rad2Deg * Time.deltaTime);
            }

            Vector3 ahead = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            place += speed * Time.deltaTime * ahead;
            if (next < road.Length)
            {
                place.y = Mathf.MoveTowards(place.y, road[next].y, speed * 0.3f * Time.deltaTime);
            }

            transform.SetPositionAndRotation(place + Rattle(), Quaternion.Euler(0f, heading, 0f) * Sway());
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
                    Vector3 behind = place + Quaternion.Euler(0f, heading, 0f) * PassengerView;
                    Camera.main.transform.SetPositionAndRotation(behind, Quaternion.LookRotation(place + 1.6f * Vector3.up - behind));
                }
            }
        }

        static Vector3 Rattle() => Shake * Mathf.Sin(Time.time * 61f) * Vector3.up;

        static Quaternion Sway() => Quaternion.Euler(0f, 0f, Tilt * Mathf.Sin(Time.time * 23f));
    }
}
