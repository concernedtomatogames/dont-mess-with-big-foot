namespace DontMess
{
    /// <summary>The yogurts that Bigfoot carries. Plain ones never run out. Only the host has one.</summary>
    public sealed class YogurtSupply
    {
        /// <summary>What he makes with one of each <see cref="Ingredient"/>.</summary>
        public const int Batch = 3;
        /// <summary>He doesn't use up the best ones at once.</summary>
        public const float SpecialShare = 0.6f;

        DayPhase? phase;

        public int Sticky { get; private set; }

        public int Explosive { get; private set; }

        /// <summary>What he made in the morning. They are sticky at noon, and not before.</summary>
        public int Waiting { get; private set; }

        /// <summary>It is this part of the day.</summary>
        public void Reach(DayPhase now)
        {
            if (phase == null)
            {
                // In the levels that start later, he has already worked for a while.
                Sticky += now >= DayPhase.Afternoon ? Batch : 0;
                Explosive += now >= DayPhase.Night ? Batch : 0;
                phase = now;
            }

            if (now >= DayPhase.Afternoon)
            {
                Sticky += Waiting;
                Waiting = 0;
            }

            phase = now > phase ? now : phase;
        }

        /// <summary>He finished a batch at his machine: the best kind that he can make now.</summary>
        public void Make()
        {
            switch (phase ?? DayPhase.Morning)
            {
                case DayPhase.Morning:
                    Waiting += Batch;
                    break;
                case DayPhase.Afternoon:
                    Sticky += Batch;
                    break;
                default:
                    Explosive += Batch;
                    break;
            }
        }

        /// <summary>The next one that he throws.</summary>
        /// <param name="chance">From 0 to 1, at random.</param>
        public YogurtKind Take(float chance)
        {
            if (chance < SpecialShare)
            {
                if (Explosive > 0)
                {
                    Explosive--;
                    return YogurtKind.Explosive;
                }

                if (Sticky > 0)
                {
                    Sticky--;
                    return YogurtKind.Sticky;
                }
            }

            return YogurtKind.Plain;
        }
    }
}
