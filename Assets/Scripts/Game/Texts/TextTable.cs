using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>Each one has its table in Assets/Resources/Texts, in a file with this name.</summary>
    public enum Language
    {
        English,
        Spanish,
    }

    /// <summary>
    /// Every text of a language. A plain file with a "key = text" in each line, so anyone can change the words without code.
    /// Empty lines and the ones that start with # are only for whoever reads it.
    /// </summary>
    public static class TextTable
    {
        public static Dictionary<string, string> Load(Language language) => Parse(Resources.Load<TextAsset>("Texts/" + language).text);

        public static Dictionary<string, string> Parse(string text)
        {
            var table = new Dictionary<string, string>();
            foreach (string line in text.Split('\n'))
            {
                string words = line.Trim();
                if (words.Length == 0 || words[0] == '#')
                {
                    continue;
                }

                int middle = words.IndexOf('=');
                if (middle < 0)
                {
                    throw new FormatException("There is no = in this line of the texts: " + words);
                }

                // It throws if the key is repeated, because one of the two would never be seen.
                table.Add(words[..middle].TrimEnd(), words[(middle + 1)..].TrimStart());
            }

            return table;
        }
    }
}
