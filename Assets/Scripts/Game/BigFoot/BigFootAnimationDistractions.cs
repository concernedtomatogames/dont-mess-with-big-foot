using UnityEngine;

namespace DontMess
{
    // He uses the clips that he already has. Until he has his own, a cardboard Bigfoot gets the dance of a good throw, or the
    // stomps of a bad day. What has no clip is in BigFootTricks.
    public sealed partial class BigFootAnimation
    {
        const float SecondStomp = BigFootMoves.Stomp + BigFootMoves.Notice;

        /// <summary>Plays what he does with a distraction. False if there is none.</summary>
        bool ChooseDistracted()
        {
            switch (self.State)
            {
                case BigFootState.Admire:
                    if (self.Since < BigFootTricks.Admire)
                    {
                        PlayPart(Celebrate, 0.2f, 0f);
                    }
                    else
                    {
                        Play(Idle, 0.3f);
                    }

                    return true;
                case BigFootState.Argue:
                case BigFootState.Rage:
                    if (self.Since < BigFootMoves.Stomp)
                    {
                        PlayPart(Stomp, 0.15f, 0f);
                    }
                    else if (self.Since < SecondStomp)
                    {
                        PlayPart(Notice, 0.12f, BigFootMoves.Stomp);
                    }
                    else if (self.Since < SecondStomp + BigFootMoves.Stomp)
                    {
                        PlayPart(Stomp, 0.12f, SecondStomp);
                    }
                    else
                    {
                        Play(Idle, 0.3f);
                    }

                    return true;
                case BigFootState.PetDog:
                    Play(Idle, 0.3f);
                    return true;
                case BigFootState.Slip:
                    // He still slides, and he shouldn't walk while he does.
                    Play(Idle, 0.1f);
                    return true;
                case BigFootState.InPit:
                    Play(self.Since < BigFootTricks.Slip ? Idle : Search, 0.2f);
                    return true;
                default:
                    return false;
            }
        }

        /// <param name="from">When it starts, in seconds since he began.</param>
        void PlayPart(int state, float blend, float from)
        {
            double start = self.NetworkManager.ServerTime.Time - self.Since + from;
            if (playing != state || System.Math.Abs(start - shownStart) > 0.01)
            {
                playing = state;
                shownStart = start;
                animator.CrossFadeInFixedTime(state, blend, 0, Mathf.Max(0f, self.Since - from));
            }
        }
    }
}
