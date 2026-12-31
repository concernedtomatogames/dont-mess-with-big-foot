using Unity.Netcode;

namespace DontMess
{
    public enum DistractionKind : byte
    {
        None,
        /// <summary>Its noise pulls Bigfoot and his dog to where it lands.</summary>
        Toy,
        /// <summary>Whoever steps on it slips, Bigfoot too.</summary>
        Banana,
        /// <summary>A cardboard Bigfoot. He stops to admire it or argue with it.</summary>
        Cutout,
        /// <summary>For the dog, which then stops barking at whoever threw it.</summary>
        Treat,
    }

    /// <summary>What a photographer has in their three slots.</summary>
    public struct DistractionSet : INetworkSerializeByMemcpy
    {
        public const int Slots = 3;

        public DistractionKind First;
        public DistractionKind Second;
        public DistractionKind Third;

        public DistractionKind this[int slot]
        {
            get => slot switch
            {
                0 => First,
                1 => Second,
                2 => Third,
                _ => DistractionKind.None,
            };
            set
            {
                switch (slot)
                {
                    case 0:
                        First = value;
                        break;
                    case 1:
                        Second = value;
                        break;
                    case 2:
                        Third = value;
                        break;
                }
            }
        }

        /// <summary>
        /// What someone starts a match with: one of each, except one kind. There are four kinds and three slots.
        /// </summary>
        public static DistractionSet Without(DistractionKind missing)
        {
            var set = new DistractionSet();
            int slot = 0;
            for (DistractionKind one = DistractionKind.Toy; one <= DistractionKind.Treat; one++)
            {
                if (one != missing)
                {
                    set[slot++] = one;
                }
            }

            return set;
        }

        /// <summary>What the next player goes without, so that a group always has everything.</summary>
        public static DistractionKind After(DistractionKind missing) =>
            missing >= DistractionKind.Treat ? DistractionKind.Toy : missing + 1;

        /// <summary>The next slot with something in it, or -1 for the empty hand, which comes after the last one.</summary>
        /// <param name="chosen">The slot of what is in the hand, or -1.</param>
        /// <param name="step">1 or -1.</param>
        public int Next(int chosen, int step)
        {
            for (int i = 0; i <= Slots; i++)
            {
                chosen += step;
                chosen = chosen >= Slots ? -1 : chosen < -1 ? Slots - 1 : chosen;
                if (chosen < 0 || this[chosen] != DistractionKind.None)
                {
                    return chosen;
                }
            }

            return -1;
        }
    }
}
