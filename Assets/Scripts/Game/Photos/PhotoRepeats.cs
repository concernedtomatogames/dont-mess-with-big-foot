using System.Collections.Generic;

namespace DontMess
{
    /// <summary>
    /// What the group already has, when somebody takes another photo: everything in the van, and what the same photographer still
    /// has to take there. The photos in other hands don't count, because nobody knows yet if they will arrive, and two friends who
    /// shoot at once should both be right. Neither does one that is ruined or worth nothing, so they can take it again.
    /// </summary>
    public static class PhotoRepeats
    {
        /// <summary>How many photos of the same activity count against a new one.</summary>
        public static int TimesSeen(BigFootActivity activity, ulong author)
        {
            int times = 0;
            foreach (PhotoInfo photo in Known(author))
            {
                if (photo.Activity == activity)
                {
                    times++;
                }
            }

            return times;
        }

        /// <summary>The points of the best photo that looks the same as a new one. 0 if there is none.</summary>
        public static int PointsOfTheSame(in PhotoView view, BigFootActivity activity, bool isNight, ulong author, PhotoRules rules)
        {
            int points = 0;
            foreach (PhotoInfo photo in Known(author))
            {
                if (photo.Points > points && photo.Activity == activity && photo.IsNight == isNight && photo.View.IsLike(view, rules))
                {
                    points = photo.Points;
                }
            }

            return points;
        }

        /// <summary>The photos that count against a new one of this photographer.</summary>
        public static IEnumerable<PhotoInfo> Known(ulong author)
        {
            for (int i = 0; ProofMeter.Current != null && i < ProofMeter.Current.Count; i++)
            {
                if (IsWorthSomething(ProofMeter.Current[i]))
                {
                    yield return ProofMeter.Current[i];
                }
            }

            // A friend may carry it now.
            foreach (Photographer one in Photographer.All)
            {
                if (one.TryGetComponent(out PhotoHand hand))
                {
                    for (int i = 0; i < hand.Count; i++)
                    {
                        if (hand[i].Author == author && IsWorthSomething(hand[i]))
                        {
                            yield return hand[i];
                        }
                    }
                }
            }

            foreach (DroppedPhoto one in DroppedPhoto.All)
            {
                if (!one.IsRuined && one.Photo.Author == author && IsWorthSomething(one.Photo))
                {
                    yield return one.Photo;
                }
            }
        }

        static bool IsWorthSomething(in PhotoInfo photo) => photo.ShowsBigFoot && photo.Points > 0;
    }
}
