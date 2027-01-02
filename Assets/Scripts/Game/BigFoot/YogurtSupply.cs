namespace DontMess
{
    /// <summary>The yogurts that Bigfoot carries. Plain ones never run out. Only the host has one.</summary>
    public sealed class YogurtSupply
    {
        /// <summary>What he makes with one of each <see cref="Ingredient"/>.</summary>
        public const int Batch = 3;
        /// <summary>He doesn't use up the best ones at once.</summary>
        public const float SpecialShare = 0.6f;

        /// <summary>The hour of the first sticky ones. Earlier than the afternoon, because many matches end before it.</summary>
        public const float StickyFrom = 9f;
        /// <summary>The hour of the first explosive ones.</summary>
        public const float ExplosiveFrom = 17f;

        float hour;
        bool hasSticky;
        bool hasExplosive;

        public int Sticky { get; private set; }

        public int Explosive { get; private set; }

        /// <summary>What he made before <see cref="StickyFrom"/>. They are sticky then, and not before.</summary>
        public int Waiting { get; private set; }

        /// <summary>It is this hour. The first batch of each kind was made the day before, and the others he has to make.</summary>
        public void Reach(float now)
        {
            hour = now;
            if (now >= StickyFrom && !hasSticky)
            {
                hasSticky = true;
                Sticky += Batch + Waiting;
                Waiting = 0;
            }

            if (now >= ExplosiveFrom && !hasExplosive)
            {
                hasExplosive = true;
                Explosive += Batch;
            }
        }

        /// <summary>He finished a batch at his machine: the best kind that he can make now.</summary>
        public void Make()
        {
            if (hour < StickyFrom)
            {
                Waiting += Batch;
            }
            else if (hour < ExplosiveFrom)
            {
                Sticky += Batch;
            }
            else
            {
                Explosive += Batch;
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
