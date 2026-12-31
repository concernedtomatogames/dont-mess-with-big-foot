using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    public enum DogState : byte
    {
        /// <summary>Stays at Bigfoot's side.</summary>
        Follow,
        /// <summary>Barks at a photographer.</summary>
        Bark,
        /// <summary>Runs to a toy or a treat.</summary>
        Fetch,
        /// <summary>Found the toy, and plays with it for a moment.</summary>
        Play,
        Eat,
        /// <summary>Holds still while Bigfoot comes to pet it.</summary>
        Wait,
    }

    /// <summary>A photographer that the dog sees or smells now.</summary>
    public struct Stranger
    {
        public ulong Id;
        public Vector3 Position;
    }

    /// <summary>
    /// Decides what Bigfoot's dog does. Like <see cref="BigFootMind"/>, it doesn't touch the scene, and only the host has one.
    /// </summary>
    public sealed class DogMind
    {
        public const float BarkTime = 4.6f;
        public const float BarkEvery = 0.9f;
        /// <summary>After barking at someone, it leaves them alone for this long.</summary>
        public const float BarkPause = 10f;
        public const float EatTime = 2.4f;
        public const float PlayTime = 3.5f;
        /// <summary>It falls behind this much before it runs.</summary>
        public const float RunsFrom = 7f;

        const float FirstBark = 0.35f;
        const float LongestFetch = 14f;
        const float AtTheHeel = 1.1f;
        const float Touches = 0.7f;
        const float SideOfMaster = 1.7f;
        const float BehindMaster = 1.2f;

        readonly HashSet<ulong> friends = new();
        readonly Dictionary<ulong, float> pauses = new();
        float now;
        int barks;
        bool wantsTreat;

        public DogState State { get; private set; } = DogState.Follow;

        /// <summary>Seconds since it started what it does now.</summary>
        public float Since { get; private set; }

        /// <summary>Where it goes, or looks if it stands still.</summary>
        public Vector3 Goal { get; private set; }

        /// <summary>How fast it goes there. 0 is standing still.</summary>
        public float Speed { get; private set; }

        /// <summary>Who it barks at.</summary>
        public ulong Target { get; private set; }

        /// <summary>It would go to a treat if it found one now.</summary>
        public bool IsHungry => State is DogState.Follow or DogState.Bark or DogState.Play || (State == DogState.Fetch && !wantsTreat);

        /// <summary>One bark, at the person who is there.</summary>
        public event Action<Vector3> Barked;

        /// <summary>It finished its treat.</summary>
        public event Action Ate;

        public bool IsFriend(ulong id) => friends.Contains(id);

        /// <summary>It never barks at them again.</summary>
        public void Befriend(ulong id)
        {
            friends.Add(id);
            if (State == DogState.Bark && Target == id)
            {
                Enter(DogState.Follow);
            }
        }

        /// <summary>A toy squeaks there.</summary>
        public void HearToy(Vector3 place)
        {
            if (State is DogState.Follow or DogState.Bark or DogState.Wait)
            {
                Fetch(place, false);
            }
        }

        /// <summary>A treat is there. Better than anything else.</summary>
        public void SmellTreat(Vector3 place)
        {
            if (IsHungry)
            {
                Fetch(place, true);
            }
        }

        /// <summary>The treat it was after is gone.</summary>
        public void LoseTreat()
        {
            if (State == DogState.Eat || (State == DogState.Fetch && wantsTreat))
            {
                Enter(DogState.Follow);
            }
        }

        /// <param name="position">Where it is.</param>
        /// <param name="master">Where Bigfoot is.</param>
        /// <param name="facing">Where he looks.</param>
        /// <param name="isCalled">He comes to pet it.</param>
        /// <param name="isBusy">He is already after someone, so there is nothing to tell him.</param>
        /// <param name="strangers">Everyone it notices now.</param>
        public void Think(float seconds, Vector3 position, Vector3 master, Quaternion facing, bool isCalled, bool isBusy,
            IReadOnlyList<Stranger> strangers)
        {
            now += seconds;
            Since += seconds;
            switch (State)
            {
                case DogState.Follow:
                    if (isCalled)
                    {
                        Enter(DogState.Wait);
                        Goal = master;
                    }
                    else if (!isBusy && TryFindStranger(position, strangers, out Stranger one))
                    {
                        Target = one.Id;
                        Goal = one.Position;
                        barks = 0;
                        Enter(DogState.Bark);
                    }
                    else
                    {
                        Follow(position, master, facing);
                    }

                    break;
                case DogState.Bark:
                    BarkAt(strangers);
                    break;
                case DogState.Fetch:
                    Run(position);
                    break;
                case DogState.Play:
                    if (Since >= PlayTime)
                    {
                        Enter(DogState.Follow);
                    }

                    break;
                case DogState.Eat:
                    if (Since >= EatTime)
                    {
                        Enter(DogState.Follow);
                        Ate?.Invoke();
                    }

                    break;
                case DogState.Wait:
                    Goal = master;
                    if (!isCalled)
                    {
                        Enter(DogState.Follow);
                    }

                    break;
            }
        }

        void Follow(Vector3 position, Vector3 master, Quaternion facing)
        {
            Goal = master + facing * new Vector3(SideOfMaster, 0f, -BehindMaster);
            Vector3 way = Goal - position;
            way.y = 0f;
            float distance = way.magnitude;
            // It doesn't take a step each time he turns a little.
            if (distance < (Speed > 0f ? AtTheHeel * 0.5f : AtTheHeel * 1.6f))
            {
                Speed = 0f;
            }
            else
            {
                Speed = distance > RunsFrom ? Speeds.DogRun : distance > RunsFrom / 2f ? Speeds.DogTrot : Speeds.DogWalk;
            }
        }

        bool TryFindStranger(Vector3 position, IReadOnlyList<Stranger> strangers, out Stranger nearest)
        {
            nearest = default;
            float best = float.PositiveInfinity;
            foreach (Stranger one in strangers)
            {
                float distance = Vector3.Distance(position, one.Position);
                if (distance < best && !friends.Contains(one.Id) && !(pauses.TryGetValue(one.Id, out float until) && now < until))
                {
                    (nearest, best) = (one, distance);
                }
            }

            return best < float.PositiveInfinity;
        }

        void BarkAt(IReadOnlyList<Stranger> strangers)
        {
            foreach (Stranger one in strangers)
            {
                if (one.Id == Target)
                {
                    Goal = one.Position;
                }
            }

            if (Since >= FirstBark + barks * BarkEvery)
            {
                barks++;
                Barked?.Invoke(Goal);
            }

            if (Since >= BarkTime)
            {
                pauses[Target] = now + BarkPause;
                Enter(DogState.Follow);
            }
        }

        void Fetch(Vector3 place, bool treat)
        {
            wantsTreat = treat;
            Goal = place;
            Enter(DogState.Fetch);
            Speed = Speeds.DogRun;
        }

        void Run(Vector3 position)
        {
            Vector3 way = Goal - position;
            way.y = 0f;
            if (way.magnitude < Touches)
            {
                Enter(wantsTreat ? DogState.Eat : DogState.Play);
            }
            else if (Since > LongestFetch)
            {
                Enter(DogState.Follow);
            }
        }

        void Enter(DogState state)
        {
            State = state;
            Since = 0f;
            Speed = 0f;
        }
    }
}
