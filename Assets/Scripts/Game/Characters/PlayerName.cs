using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Unity.Collections;
using Unity.Scripting.LifecycleManagement;

namespace DontMess
{
    /// <summary>
    /// What the game calls each player. They can write it in the studio, and until then it is their name on Steam.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class PlayerName
    {
        /// <summary>In letters. It still fits in the network's text if every letter needs three bytes.</summary>
        public const int Longest = 16;

        static string usual;

        /// <summary>The one on Steam, or nothing if this computer doesn't have it. The bots set another one: theirs isn't a person's.</summary>
        public static string Usual
        {
            get => usual ??= ReadSteam();
            set => usual = Clean(value);
        }

        /// <summary>Of the person at this computer. Nothing if nobody knows it, and then they are called by their place.</summary>
        public static string Chosen
        {
            get
            {
                string wanted = Clean(LaunchOptions.Current.Get("name", Progress.Player.Name));
                return wanted.Length > 0 ? wanted : Usual;
            }
        }

        /// <summary>A name that is safe to show to everyone: in one line, short and without the signs that would color the text.</summary>
        public static string Clean(string name)
        {
            var clean = new StringBuilder();
            foreach (char one in name ?? "")
            {
                if (char.IsWhiteSpace(one))
                {
                    if (clean.Length > 0 && clean[clean.Length - 1] != ' ')
                    {
                        clean.Append(' ');
                    }
                }
                else if (!char.IsControl(one) && one != '<' && one != '>' && char.GetUnicodeCategory(one) != System.Globalization.UnicodeCategory.Format)
                {
                    clean.Append(one);
                }
            }

            if (clean.Length > Longest)
            {
                // Half an emoji is not a letter.
                clean.Length = char.IsHighSurrogate(clean[Longest - 1]) ? Longest - 1 : Longest;
            }

            return clean.ToString().Trim();
        }

        public static FixedString64Bytes ForNetwork(string name)
        {
            var text = new FixedString64Bytes();
            text.CopyFromTruncated(Clean(name));
            return text;
        }

        // The game has no Steamworks yet. Steam keeps the names of whoever uses this computer in a small text file, so this asks nobody.
        static string ReadSteam()
        {
            try
            {
                string programs = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
                string path = Path.Combine(programs ?? "", "Steam", "config", "loginusers.vdf");
                return File.Exists(path) ? Clean(FromSteam(File.ReadAllText(path))) : "";
            }
            catch (Exception problem) when (SaveFile.IsFromDisk(problem))
            {
                return "";
            }
        }

        /// <summary>The name of whoever used Steam last, or nothing.</summary>
        /// <param name="users">The text of Steam's file loginusers.vdf.</param>
        public static string FromSteam(string users)
        {
            const string words = "\"(?:\\\\.|[^\"\\\\])*\"";
            foreach (Match user in Regex.Matches(users, "\\{(?:\\s*" + words + ")*\\s*\\}"))
            {
                Match name = Regex.Match(user.Value, "\"PersonaName\"\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase);
                if (name.Success && Regex.IsMatch(user.Value, "\"MostRecent\"\\s*\"1\"", RegexOptions.IgnoreCase))
                {
                    return Regex.Replace(name.Groups[1].Value, "\\\\(.)", "$1");
                }
            }

            return "";
        }
    }
}
