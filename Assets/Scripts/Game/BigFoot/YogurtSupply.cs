namespace DontMess
{
    /// <summary>The yogurts that Bigfoot carries. Plain ones never run out. Only the host has one.</summary>
    public sealed class YogurtSupply
    {
        public const int Batch = 3;
        /// <summary>He doesn't use up the best ones at once.</summary>
        public const float SpecialShare = 0.6f;

        DayPhase phase = DayPhase.Morning;

        public int Sticky { get; private set; }

        public int Explosive { get; private set; }

        /// <summary>It is this part of the day. He has a batch ready of each kind that unlocks.</summary>
        public void Reach(DayPhase now)
        {
            if (phase < DayPhase.Afternoon && now >= DayPhase.Afternoon)
            {
                Sticky += Batch;
            }

            if (phase < DayPhase.Night && now >= DayPhase.Night)
            {
                Explosive += Batch;
            }

            phase = now > phase ? now : phase;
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
