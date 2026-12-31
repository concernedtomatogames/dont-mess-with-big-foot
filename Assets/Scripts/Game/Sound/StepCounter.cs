using UnityEngine;

namespace DontMess
{
    /// <summary>Knows when a foot lands, from how many steps someone has done.</summary>
    public sealed class StepCounter
    {
        int last;
        bool isCounting;

        /// <summary>How many times a foot has landed.</summary>
        public int Landed { get; private set; }

        /// <summary>Whatever comes next is a new walk.</summary>
        public void Restart() => isCounting = false;

        /// <summary>Call it every frame. A foot lands at each whole number.</summary>
        /// <returns>True in the frame when one lands. Two in the same frame count as one.</returns>
        public bool Lands(float steps)
        {
            int now = Mathf.FloorToInt(steps);
            // The animation can start again from zero, and that isn't a step.
            bool lands = isCounting && now > last;
            last = now;
            isCounting = true;
            Landed += lands ? 1 : 0;
            return lands;
        }
    }
}
