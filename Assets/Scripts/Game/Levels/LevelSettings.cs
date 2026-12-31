using UnityEngine;

namespace DontMess
{
    /// <summary>What makes a level different. The forest is always the same. LevelAssets.cs makes the first version of each.</summary>
    public sealed class LevelSettings : ScriptableObject
    {
        public Weather weather;

        [Tooltip("When they arrive. Hours go on after midnight, so 3 a.m. is 27.")]
        [Range(DayTime.Start, DayTime.End - 1f)] public float startHour = DayTime.Start;

        [Tooltip("How long it takes until 3 a.m. A level that starts later has a slower clock.")]
        [Min(1f)] public float minutes = DayTime.MatchSeconds / 60f;

        [Tooltip("The points they need, compared with the first level.")]
        [Min(0.1f)] public float proof = 1f;

        public float HoursPerSecond => (DayTime.End - startHour) / (minutes * 60f);
    }
}
