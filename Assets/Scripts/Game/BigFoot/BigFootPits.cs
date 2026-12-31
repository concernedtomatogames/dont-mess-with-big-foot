using UnityEngine;

namespace DontMess
{
    // He falls into a pit when someone lures him over it. Only the host decides it; the others see it in his state and his place.
    public sealed partial class BigFoot
    {
        /// <summary>After he falls he looks where he goes, for this many seconds.</summary>
        const float Careful = 25f;
        const float Jump = 0.7f;

        Vector3 edge;
        Vector3 bottom;
        bool falls;
        float carefulUntil;

        /// <summary>For playtests: he runs after people, but doesn't throw anything at them. Only on the host.</summary>
        public bool HoldsFire { get; set; }

        /// <summary>Where he runs. Whoever he chases can lure him straight to the edge of a pit.</summary>
        Vector3 Goal => IsCareless && Pit.IsFirst(transform.position, mind.Goal, out Vector3 edge) ? edge : mind.Goal;

        bool IsCareless => mind.State == BigFootState.Chase && Time.time >= carefulUntil;

        void LookForPits()
        {
            if (IsCareless)
            {
                Pit pit = Pit.Before(transform.position, mind.Goal);
                if (pit != null && mind.FallIn(transform.position + transform.forward * 5f))
                {
                    carefulUntil = Time.time + Careful;
                    edge = transform.position;
                    bottom = OnNavMesh(pit.Bottom);
                    falls = true;
                    hasPath = false;
                    agent.isStopped = true;
                    agent.velocity = Vector3.zero;
                    // There is no way from the edge to the floor on his map.
                    agent.updatePosition = false;
                }
            }

            if (!falls)
            {
                return;
            }

            float share = mind.State == BigFootState.InPit ? Mathf.Clamp01(mind.Since / BigFootTricks.PitFall) : 1f;
            Vector3 place = Vector3.Lerp(edge, bottom, share);
            // He keeps running in the air for a moment, as in a cartoon.
            place.y = Mathf.Lerp(edge.y, bottom.y, share * share) + Jump * Mathf.Sin(share * Mathf.PI) * (1f - share);
            transform.position = place;
            if (share >= 1f)
            {
                falls = false;
                agent.Warp(bottom);
                agent.updatePosition = true;
            }
        }
    }
}
