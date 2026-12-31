using UnityEngine;
using UnityEngine.AI;

namespace DontMess.Playtest
{
    /// <summary>
    /// Walks the bot anywhere in the forest, around trees and rocks. It uses the map that Bigfoot walks with, and gets out of
    /// the way by itself when something else stops it, like another player.
    /// </summary>
    public sealed class Guide
    {
        const float PlanEvery = 0.3f;
        const float CornerReached = 0.6f;
        const float StuckAfter = 0.4f;
        const float DetourTime = 0.7f;

        readonly PlaytestRunner test;
        readonly NavMeshPath path = new();
        Vector3 corner;
        Vector3 before;
        float nextPlan;
        float slowFor;
        float detourUntil;
        float side = 1f;

        public Guide(PlaytestRunner test) => this.test = test;

        static Vector3 Me => Photographer.Local.transform.position;

        /// <summary>One frame of the way there. Call it again in the next one.</summary>
        /// <param name="weave">How much to run from side to side, from 0 to 1.</param>
        public void Step(Vector3 goal, bool sprint, float weave = 0f)
        {
            if (Time.time >= nextPlan || Flat(corner - Me).magnitude < CornerReached)
            {
                nextPlan = Time.time + PlanEvery;
                corner = NextCorner(goal);
            }

            Watch();
            test.Bot.Set(BotButton.Sprint, sprint);
            if (Flat(corner - Me).magnitude < 0.2f)
            {
                test.Bot.LookStick(Vector2.zero);
                test.Bot.Move(Vector2.zero);
                return;
            }

            float turn = test.TurnTo(new Vector3(corner.x, Camera.main.transform.position.y, corner.z));
            float sideways = Time.time < detourUntil ? side : Mathf.Repeat(Time.time, 1.4f) < 0.7f ? weave : -weave;
            // First turn, then walk.
            test.Bot.Move(Mathf.Abs(turn) > 50f ? Vector2.zero : new Vector2(sideways, 1f).normalized);
            slowFor = Mathf.Abs(turn) > 50f ? 0f : slowFor;
        }

        Vector3 NextCorner(Vector3 goal)
        {
            if (!NavMesh.SamplePosition(Me, out NavMeshHit from, 4f, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(goal, out NavMeshHit to, 6f, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path))
            {
                return goal;
            }

            foreach (Vector3 one in path.corners)
            {
                if (Flat(one - Me).magnitude > CornerReached)
                {
                    return one;
                }
            }

            // The last bit may be off the map, like a photo next to a rock.
            return goal;
        }

        void Watch()
        {
            float moved = Flat(Me - before).magnitude;
            before = Me;
            slowFor = moved < Time.deltaTime ? slowFor + Time.deltaTime : 0f;
            if (slowFor > StuckAfter && Time.time > detourUntil)
            {
                // The other side each time, in case this one is blocked too.
                side = -side;
                slowFor = 0f;
                detourUntil = Time.time + DetourTime;
            }
        }

        static Vector3 Flat(Vector3 way) => new(way.x, 0f, way.z);
    }
}
