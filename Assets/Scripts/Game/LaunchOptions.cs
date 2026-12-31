using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Scripting.LifecycleManagement;

namespace DontMess
{
    /// <summary>
    /// Options given to the game on the command line, as "-name value" or "-name" alone.
    /// Names ignore upper and lower case. If a name is repeated, the last one wins.
    /// </summary>
    [NoAutoStaticsCleanup] // The command line can't change while the process runs.
    public sealed class LaunchOptions
    {
        static LaunchOptions current;

        readonly Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>The options this process was started with. The game that people get has none: they are only for tests.</summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PLAYTEST
        public static LaunchOptions Current => current ??= new LaunchOptions(Environment.GetCommandLineArgs());
#else
        public static LaunchOptions Current => current ??= new LaunchOptions(Array.Empty<string>());
#endif

        public LaunchOptions(IReadOnlyList<string> arguments)
        {
            for (int i = 0; i < arguments.Count; i++)
            {
                if (!IsName(arguments[i]))
                {
                    continue;
                }

                bool hasValue = i + 1 < arguments.Count && !IsName(arguments[i + 1]);
                values[arguments[i].Substring(1)] = hasValue ? arguments[i + 1] : "";
            }
        }

        public bool Has(string name) => values.ContainsKey(name);

        public string Get(string name, string fallback = "") =>
            values.TryGetValue(name, out string value) && value.Length > 0 ? value : fallback;

        public int GetInt(string name, int fallback) =>
            int.TryParse(Get(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;

        // Always a dot for decimals: a Spanish Windows would otherwise read "1.5" as 15.
        public float GetFloat(string name, float fallback) =>
            float.TryParse(Get(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;

        // "-5" is a value, "-port" is a name.
        static bool IsName(string argument) =>
            argument.Length > 1 && argument[0] == '-' && !char.IsDigit(argument[1]) && argument[1] != '.';
    }
}
