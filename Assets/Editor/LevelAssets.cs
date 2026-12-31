using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Makes the levels of GDD.md, one asset for each in Assets/Settings. Whoever needs them only makes the ones that are
    /// missing, so changes made in the inspector stay until someone uses the menu.
    /// </summary>
    public static class LevelAssets
    {
        // Half an hour before the sun touches the trees.
        const float Sunset = 18.5f;
        const float Dark = 20.5f;

        static readonly (Weather weather, float startHour, float proof)[] Levels =
        {
            (new Weather(0f, 0f), DayTime.Start, 1f),
            (new Weather(1f, 0f), DayTime.Start, 1.2f),
            (new Weather(0f, 1f), DayTime.Start, 1.4f),
            (new Weather(0f, 0f), Sunset, 1.6f),
            // A bit less fog, because the night already hides a lot.
            (new Weather(1f, 0.85f), Dark, 2f),
        };

        public static string PathOf(int number) => "Assets/Settings/Level" + number + ".asset";

        [MenuItem("Tools/Big Foot/Rebuild Levels")]
        public static void Rebuild() => Make(true);

        /// <summary>From the first to the last.</summary>
        public static Object[] All() => Make(false);

        static Object[] Make(bool startOver)
        {
            var made = new Object[Levels.Length];
            for (int i = 0; i < made.Length; i++)
            {
                string path = PathOf(i + 1);
                var level = AssetDatabase.LoadAssetAtPath<LevelSettings>(path);
                bool isNew = level == null;
                if (isNew)
                {
                    level = ScriptableObject.CreateInstance<LevelSettings>();
                    AssetDatabase.CreateAsset(level, path);
                }

                if (isNew || startOver)
                {
                    (level.weather, level.startHour, level.proof) = Levels[i];
                    level.minutes = DayTime.MatchSeconds / 60f;
                    EditorUtility.SetDirty(level);
                    AssetDatabase.SaveAssetIfDirty(level);
                }

                made[i] = level;
            }

            return made;
        }
    }
}
