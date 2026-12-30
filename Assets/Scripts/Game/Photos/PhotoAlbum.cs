using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace DontMess
{
    /// <summary>The images of the photos of this match, on this computer. They arrive a little after the photos.</summary>
    [AutoStaticsCleanup]
    public static partial class PhotoAlbum
    {
        const float TidyEvery = 10f;

        static readonly Dictionary<ulong, PhotoPrint> Prints = new();
        static readonly Dictionary<ulong, byte[]> Files = new();
        static readonly List<ulong> Unused = new();
        static float tidyAt;

        /// <summary>The JPG files that this computer has, by the photo's number. The host sends them to whoever joins late.</summary>
        public static IReadOnlyDictionary<ulong, byte[]> Images => Files;

        public static bool HasPicture(ulong id) => Prints.TryGetValue(id, out PhotoPrint print) && print.Picture != null;

        /// <summary>The print of a photo. Until its image arrives, its film is dark.</summary>
        public static PhotoPrint PrintOf(CameraArt art, PhotoInfo photo)
        {
            if (!Prints.TryGetValue(photo.Id, out PhotoPrint print))
            {
                Prints[photo.Id] = print = new PhotoPrint(art, photo);
            }

            if (print.Picture == null && Files.TryGetValue(photo.Id, out byte[] file))
            {
                var picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Photo", wrapMode = TextureWrapMode.Clamp };
                picture.LoadImage(file, true);
                print.SetPicture(picture);
            }

            return print;
        }

        public static void AddFile(ulong id, byte[] file) => Files[id] = file;

        /// <summary>Once per frame: the pictures develop, and the prints that nobody has any more are thrown away.</summary>
        public static void Update()
        {
            foreach (PhotoPrint print in Prints.Values)
            {
                print.Develop(Time.deltaTime);
            }

            if (Time.time < tidyAt)
            {
                return;
            }

            tidyAt = Time.time + TidyEvery;
            Unused.Clear();
            foreach (ulong id in Prints.Keys)
            {
                if (!PhotoHand.IsInUse(id))
                {
                    Unused.Add(id);
                }
            }

            foreach (ulong id in Unused)
            {
                Prints[id].Release();
                Prints.Remove(id);
            }
        }

        public static void Clear()
        {
            foreach (PhotoPrint print in Prints.Values)
            {
                print.Release();
            }

            Prints.Clear();
            Files.Clear();
            tidyAt = 0f;
        }
    }
}
