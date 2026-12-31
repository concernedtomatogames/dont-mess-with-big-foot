using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>What a bug report says, and its folder on the disk. Tools/bugs.ps1 prints them.</summary>
    public static class BugReport
    {
        /// <summary>Next to the player's log. The bots use the folder of their run.</summary>
        public static string Folder => Path.Combine(LaunchOptions.Current.Get("out", Application.persistentDataPath), "bugs");

        /// <summary>Everything that the match shares, one line for each: the player first, and then from near to far.</summary>
        public static List<string> Entities()
        {
            var lines = new List<string>();
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening)
            {
                return lines;
            }

            Photographer me = Photographer.Local;
            Vector3 here = me != null ? me.transform.position : Vector3.zero;
            IEnumerable<NetworkObject> things = manager.SpawnManager.SpawnedObjectsList.Where(one => one != null)
                .OrderBy(one => me != null && one.gameObject == me.gameObject ? -1f : Vector3.Distance(here, one.transform.position));
            foreach (NetworkObject thing in things)
            {
                bool isMe = me != null && thing.gameObject == me.gameObject;
                var line = new StringBuilder(isMe ? "YOU" : thing.name.Replace("(Clone)", "")).Append(": ").Append(Write(thing.transform.position));
                line.Append(", turned ").Append(Number(thing.transform.eulerAngles.y, "0")).Append("°");
                if (me != null && !isMe)
                {
                    line.Append(", ").Append(Number(Vector3.Distance(here, thing.transform.position), "0.0")).Append(" m away");
                }

                var facts = new Dictionary<string, string>();
                foreach (IReportsFacts reporter in thing.GetComponents<IReportsFacts>())
                {
                    reporter.ReportFacts(facts);
                }

                foreach (KeyValuePair<string, string> fact in facts)
                {
                    line.Append(", ").Append(fact.Key).Append(' ').Append(fact.Value);
                }

                lines.Add(line.ToString());
            }

            return lines;
        }

        /// <summary>The rest: the camera, the menu, the match, the build and the computer.</summary>
        public static List<string> Situation()
        {
            var lines = new List<string>();
            if (Camera.main != null)
            {
                Transform eye = Camera.main.transform;
                lines.Add($"Camera: {Write(eye.position)}, looking to {Write(eye.eulerAngles)}, view angle {Number(Camera.main.fieldOfView, "0")}");
            }

            NetworkManager manager = NetworkManager.Singleton;
            lines.Add("Menu page: " + (Menu.Current != null ? Menu.Current.Page.ToString() : "no menu"));
            lines.Add(manager == null || !manager.IsListening
                ? "Match: none"
                : $"Match: {(manager.IsHost ? "host" : "client")}, {Photographer.All.Count} players, tick {manager.ServerTime.Tick}");
            lines.Add($"Screen: {Screen.width}x{Screen.height}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}, "
                + $"last frame {Number(Time.unscaledDeltaTime * 1000f, "0.0")} ms, running for {Number(Time.realtimeSinceStartup, "0")} s");
            lines.Add(Application.isEditor ? "Game: the editor" : $"Game: version {Application.version}, build {Application.buildGUID}");
            lines.Add($"Computer: {SystemInfo.operatingSystem}, {SystemInfo.graphicsDeviceName}, {SystemInfo.systemMemorySize} MB");
            return lines;
        }

        /// <summary>Makes a new folder with report.md and picture.png, and returns it. Throws if the disk refuses.</summary>
        public static string Save(
            string root, DateTime when, string words, IEnumerable<string> entities, IEnumerable<string> situation, IEnumerable<string> log, byte[] picture)
        {
            string name = when.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            string folder = Path.Combine(root, name);
            for (int i = 2; Directory.Exists(folder); i++)
            {
                folder = Path.Combine(root, name + "_" + i);
            }

            Directory.CreateDirectory(folder);
            var text = new StringBuilder("# Bug report ").Append(when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("\n\n");
            text.Append(string.IsNullOrWhiteSpace(words) ? "(The player wrote nothing.)" : words.Trim()).Append('\n');
            Section(text, "Where everything was", entities);
            Section(text, "What the game was doing", situation);
            text.Append("\n## Last messages\n\n```\n").Append(string.Join("\n", log)).Append("\n```\n");
            File.WriteAllText(Path.Combine(folder, "report.md"), text.ToString());
            if (picture != null)
            {
                File.WriteAllBytes(Path.Combine(folder, "picture.png"), picture);
            }

            return folder;
        }

        static void Section(StringBuilder text, string title, IEnumerable<string> lines)
        {
            text.Append("\n## ").Append(title).Append("\n\n");
            foreach (string line in lines.DefaultIfEmpty("Nothing"))
            {
                text.Append("- ").Append(line).Append('\n');
            }
        }

        static string Write(Vector3 place) => $"({Number(place.x, "0.00")}, {Number(place.y, "0.00")}, {Number(place.z, "0.00")})";

        // Always a dot, whatever the language of the computer.
        static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    }
}
