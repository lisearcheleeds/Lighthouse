using System;

namespace LighthouseExtends.ScreenWindow
{
    public readonly struct ScreenWindowSortingBand
    {
        public ScreenWindowSortingBand(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentException(
                    $"{nameof(minInclusive)} must be less than {nameof(maxExclusive)}.",
                    nameof(maxExclusive));
            }

            MinInclusive = minInclusive;
            MaxExclusive = maxExclusive;
        }

        public int MinInclusive { get; }

        public int MaxExclusive { get; }

        public int Clamp(int sortingOrder)
        {
            if (sortingOrder < MinInclusive)
            {
                return MinInclusive;
            }

            if (sortingOrder < MaxExclusive)
            {
                return sortingOrder;
            }

            return MaxExclusive - 1;
        }

        public bool Contains(int sortingOrder)
        {
            return MinInclusive <= sortingOrder && sortingOrder < MaxExclusive;
        }
    }
}
