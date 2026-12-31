using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DontMess
{
    /// <summary>What was found on the disk.</summary>
    public enum SaveState : byte
    {
        /// <summary>Nothing. It is the first time.</summary>
        New,
        Loaded,
        /// <summary>The save was missing or damaged, so this is the one before it.</summary>
        Backup,
        /// <summary>There was a save, and neither it nor its backup can be used.</summary>
        Lost,
        /// <summary>It was made by a newer version of the game. It stays as it is.</summary>
        Newer,
        /// <summary>The disk refused. The save may be fine, so it stays as it is.</summary>
        Unreadable,
    }

    /// <summary>
    /// A text on the disk that survives a crash and notices damage. Its first line has the version and a checksum. The save
    /// before the last one stays next to it as a backup, and damaged files are renamed, never deleted.
    /// </summary>
    public sealed class SaveFile
    {
        // The first line is "DontMessSave <version> <checksum>". It must stay like this forever, or an older game could not
        // tell a newer save from a damaged one.
        const string Mark = "DontMessSave";

        static readonly UTF8Encoding Utf8 = new(false);

        readonly string path;
        readonly int version;

        /// <summary>Reads the save, if there is one.</summary>
        /// <param name="upgrades">
        /// The first one turns the text of version 1 into version 2, the next one turns version 2 into version 3, and so on.
        /// The version of today is one more than how many there are, so to make a new one, add its upgrade at the end.
        /// </param>
        public SaveFile(string path, params Func<string, string>[] upgrades)
        {
            this.path = path;
            version = upgrades.Length + 1;
            int found = version;
            try
            {
                State = Load(out string text, out found);
                Text = text;
            }
            catch (Exception problem) when (IsFromDisk(problem))
            {
                State = SaveState.Unreadable;
            }

            for (int i = found; Text != null && i < version; i++)
            {
                Text = upgrades[i - 1](Text);
            }
        }

        public SaveState State { get; }

        /// <summary>What was saved, already in the version of today. Null if there is nothing to use.</summary>
        public string Text { get; }

        /// <summary>False if saving would write over something that this game can't read.</summary>
        public bool CanSave => State != SaveState.Newer && State != SaveState.Unreadable;

        string Backup => path + ".backup";

        /// <summary>Returns false if it could not save. Then the last save is still there.</summary>
        public bool Save(string text)
        {
            if (!CanSave)
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                byte[] body = Utf8.GetBytes(text);
                byte[] first = Utf8.GetBytes(Mark + " " + Write(version) + " " + ChecksumOf(version, body) + "\n");
                string temporary = path + ".new";
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(first, 0, first.Length);
                    stream.Write(body, 0, body.Length);
                    // To the disk itself, or a power cut could leave the new name with nothing inside.
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporary, path, Backup);
                }
                else
                {
                    File.Move(temporary, path);
                }

                return true;
            }
            catch (Exception problem) when (IsFromDisk(problem))
            {
                return false;
            }
        }

        public static string Checksum(byte[] data)
        {
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }

        public static bool IsFromDisk(Exception problem) => problem is IOException || problem is UnauthorizedAccessException;

        enum Health : byte
        {
            Missing,
            Good,
            Damaged,
            Newer,
        }

        SaveState Load(out string text, out int found)
        {
            Health main = Read(path, out text, out found);
            switch (main)
            {
                case Health.Good:
                    return SaveState.Loaded;
                case Health.Newer:
                    return SaveState.Newer;
                case Health.Damaged:
                    // Before anything else, because the next save would turn it into the backup and lose the good one.
                    SetAside(path);
                    break;
            }

            Health backup = Read(Backup, out text, out found);
            switch (backup)
            {
                case Health.Good:
                    return SaveState.Backup;
                case Health.Newer:
                    return SaveState.Newer;
                case Health.Damaged:
                    SetAside(Backup);
                    return SaveState.Lost;
                default:
                    return main == Health.Missing ? SaveState.New : SaveState.Lost;
            }
        }

        Health Read(string file, out string text, out int found)
        {
            text = null;
            found = version;
            if (!File.Exists(file))
            {
                return Health.Missing;
            }

            byte[] all = File.ReadAllBytes(file);
            int end = Array.IndexOf(all, (byte)'\n');
            string[] first = end < 0 ? Array.Empty<string>() : Utf8.GetString(all, 0, end).Split(' ');
            if (first.Length != 3 || first[0] != Mark
                || !int.TryParse(first[1], NumberStyles.None, CultureInfo.InvariantCulture, out int written) || written < 1)
            {
                return Health.Damaged;
            }

            byte[] body = new byte[all.Length - end - 1];
            Array.Copy(all, end + 1, body, 0, body.Length);
            if (first[2] != ChecksumOf(written, body))
            {
                return Health.Damaged;
            }

            if (written > version)
            {
                return Health.Newer;
            }

            text = Utf8.GetString(body);
            found = written;
            return Health.Good;
        }

        // The version counts too, or one wrong digit in it would pass for a newer save.
        static string ChecksumOf(int version, byte[] body)
        {
            byte[] start = Utf8.GetBytes(Write(version) + "\n");
            byte[] all = new byte[start.Length + body.Length];
            start.CopyTo(all, 0);
            body.CopyTo(all, start.Length);
            return Checksum(all);
        }

        static string Write(int version) => version.ToString(CultureInfo.InvariantCulture);

        static void SetAside(string file)
        {
            string name = file + ".damaged-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            string free = name;
            for (int i = 2; File.Exists(free); i++)
            {
                free = name + "_" + i;
            }

            File.Move(file, free);
        }
    }
}
