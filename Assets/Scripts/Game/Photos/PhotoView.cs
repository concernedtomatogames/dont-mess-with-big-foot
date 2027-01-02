using System;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>Where a photo was taken from and how he is in it, to notice when somebody takes the same one again.</summary>
    public struct PhotoView : INetworkSerializable, IEquatable<PhotoView>
    {
        /// <summary>Where the camera was.</summary>
        public Vector3 Camera;
        /// <summary>Where he was.</summary>
        public Vector3 BigFoot;
        /// <summary>The same as in <see cref="PhotoFacts"/>.</summary>
        public Vector2 Middle;
        public float Height;

        /// <summary>
        /// Nobody could tell them apart: he is in the same place, from the same side, as tall and in the same part of the photo.
        /// What he does and the hour are not part of it.
        /// </summary>
        public readonly bool IsLike(in PhotoView other, PhotoRules rules)
        {
            float taller = Mathf.Max(Height, other.Height);
            float smaller = Mathf.Min(Height, other.Height);
            return Vector3.Distance(BigFoot, other.BigFoot) <= rules.samePlace
                && Vector2.Angle(Way, other.Way) <= rules.sameSide
                && taller <= smaller * rules.sameHeight
                && Vector2.Distance(Middle, other.Middle) <= rules.sameMiddle;
        }

        // On the map, from him to the camera.
        readonly Vector2 Way => new(Camera.x - BigFoot.x, Camera.z - BigFoot.z);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Camera);
            serializer.SerializeValue(ref BigFoot);
            serializer.SerializeValue(ref Middle);
            serializer.SerializeValue(ref Height);
        }

        public readonly bool Equals(PhotoView other) => Camera == other.Camera && BigFoot == other.BigFoot && Middle == other.Middle
            && Mathf.Approximately(Height, other.Height);

        public override readonly bool Equals(object other) => other is PhotoView view && Equals(view);

        public override readonly int GetHashCode() => HashCode.Combine(Camera, BigFoot, Middle, Height);
    }
}
