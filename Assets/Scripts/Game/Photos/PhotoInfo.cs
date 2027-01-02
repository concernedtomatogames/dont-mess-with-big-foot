using System;
using Unity.Netcode;

namespace DontMess
{
    /// <summary>A photo as every computer knows it. Its image travels apart, because it is much bigger.</summary>
    public struct PhotoInfo : INetworkSerializable, IEquatable<PhotoInfo>
    {
        /// <summary>Different for every photo of the match. Zero means no photo.</summary>
        public ulong Id;
        public int Points;
        public byte Stars;
        public BigFootActivity Activity;
        /// <summary>False if Bigfoot isn't in it.</summary>
        public bool ShowsBigFoot;
        /// <summary>For the albums.</summary>
        public bool IsBullseye;
        /// <summary>Taken at night. For the albums.</summary>
        public bool IsNight;
        public PhotoView View;

        /// <summary>How many times it has changed hands. The host counts, so each move has its own number everywhere.</summary>
        public ushort Moves;

        /// <summary>Who took it, whoever carries it now.</summary>
        public ulong Author => Id >> 32;

        public static ulong MakeId(ulong author, uint number) => author << 32 | number;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Points);
            serializer.SerializeValue(ref Stars);
            serializer.SerializeValue(ref Activity);
            serializer.SerializeValue(ref ShowsBigFoot);
            serializer.SerializeValue(ref IsBullseye);
            serializer.SerializeValue(ref IsNight);
            serializer.SerializeValue(ref View);
            serializer.SerializeValue(ref Moves);
        }

        public bool Equals(PhotoInfo other) => Id == other.Id && Points == other.Points && Stars == other.Stars
            && Activity == other.Activity && ShowsBigFoot == other.ShowsBigFoot && IsBullseye == other.IsBullseye && IsNight == other.IsNight
            && View.Equals(other.View);

        public override bool Equals(object other) => other is PhotoInfo photo && Equals(photo);

        public override int GetHashCode() => Id.GetHashCode();
    }
}
