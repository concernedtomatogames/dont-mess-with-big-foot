using System;
using System.IO;
using UnityEngine;

namespace DontMess
{
    /// <summary>The fields of a class, kept in a <see cref="SaveFile"/>.</summary>
    public sealed class SavedData<T> where T : class, new()
    {
        readonly SaveFile file;

        /// <param name="upgrades">See <see cref="SaveFile"/>.</param>
        public SavedData(string folder, string name, params Func<string, string>[] upgrades)
        {
            string path = Path.Combine(folder, name);
            file = new SaveFile(path, upgrades);
            Data = file.Text == null ? new T() : JsonUtility.FromJson<T>(file.Text);
            if (State != SaveState.New && State != SaveState.Loaded)
            {
                Debug.LogWarning($"Save file {path}: {State}. Damaged files are next to it.");
            }
        }

        public T Data { get; }

        public SaveState State => file.State;

        public bool CanSave => file.CanSave;

        /// <summary>Returns false if it could not save.</summary>
        public bool Save() => file.Save(JsonUtility.ToJson(Data, true));
    }
}
