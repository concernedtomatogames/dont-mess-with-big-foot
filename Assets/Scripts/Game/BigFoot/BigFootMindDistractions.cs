using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    // What the distractions of the photographers do to his mind. BigFootLife brings him there and says what he does.
    public sealed partial class BigFootMind
    {
        /// <summary>For this long, nobody else gets his attention.</summary>
        public const float Absorbed = 2f;
        /// <summary>After that, only someone who comes this close to him does, in meters.</summary>
        public const float TooClose = 5f;

        Vector3? prize;

        /// <summary>He could leave what he does for something better. Not while he throws a yogurt, for example.</summary>
        public bool CanBeDistracted => State is BigFootState.Wander or BigFootState.Suspicious or BigFootState.Chase;

        /// <summary>He is on his way to something that he finds better than people, or is with it.</summary>
        public bool IsCaptivated => State == BigFootState.Wander && Photo == 0 && prize == Goal;

        /// <summary>The place where he goes now is so interesting that he hardly notices people until he leaves it.</summary>
        public void Captivate() => prize = Goal;

        /// <summary>
        /// The photographers have all the proof they need. From now on he runs wherever he goes and doesn't care about photos on the
        /// ground. The distractions still work.
        /// </summary>
        public bool IsBerserk { get; private set; }

        /// <summary>For the rest of the match. First he has a tantrum, unless he is busy with something that he can't leave.</summary>
        public void GoBerserk()
        {
            if (IsBerserk)
            {
                return;
            }

            IsBerserk = true;
            suspicion.Clear();
            mood = 0f;
            if (CanBeDistracted || State == BigFootState.Notice)
            {
                angry = false;
                Enter(BigFootState.Rage);
                Speed = 0f;
            }
        }

        /// <summary>He stepped on something slippery. False if he can't fall now.</summary>
        /// <param name="position">Where he is.</param>
        public bool Slip(Vector3 position)
        {
            if (State is BigFootState.Slip or BigFootState.InPit or BigFootState.Throw or BigFootState.Celebrate or BigFootState.Stomp)
            {
                return false;
            }

            Goal = position;
            Enter(BigFootState.Slip);
            Speed = 0f;
            return true;
        }

        /// <summary>There is a pit between him and who he runs after, and he doesn't look down. False if he isn't running.</summary>
        /// <param name="ahead">Where he looks.</param>
        public bool FallIn(Vector3 ahead)
        {
            if (State != BigFootState.Chase)
            {
                return false;
            }

            Goal = ahead;
            Enter(BigFootState.InPit);
            Speed = 0f;
            return true;
        }

        // First on his back, and then he looks for the way out.
        void SitInThePit()
        {
            if (Since >= BigFootTricks.InPit)
            {
                suspicion.Clear();
                GoHome();
            }
        }

        void LieThere()
        {
            if (Since >= BigFootTricks.Slip)
            {
                // Whoever he was after is gone by now, or should be.
                suspicion.Clear();
                angry = false;
                Enter(BigFootState.Suspicious);
                LookAround();
            }
        }

        /// <summary>True if he doesn't care who is there.</summary>
        bool Ignores(Vector3 position, IReadOnlyList<Sighting> sightings)
        {
            if (!IsCaptivated)
            {
                if (prize.HasValue)
                {
                    // He has just left it, and forgot everyone meanwhile.
                    prize = null;
                    suspicion.Clear();
                }

                return false;
            }

            if (Since > Absorbed && TryFindNearest(position, sightings, out Sighting nearest) && SuspicionOf(nearest.Id) >= 1f
                && Vector3.Distance(position, nearest.Position) < TooClose)
            {
                prize = null;
                return false;
            }

            return true;
        }
    }
}
