using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace LeanECS
{
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    public readonly struct Entity : IEquatable<Entity>
    {
        [FieldOffset(0)] public readonly int Id;
        [FieldOffset(4)] public readonly ushort Version;
        [FieldOffset(6)] public readonly ushort WorldId;

        public static readonly Entity Null = default;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Entity(int id, ushort version, ushort worldId)
        {
            Id = id;
            Version = version;
            WorldId = worldId;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Entity other) =>
            Id == other.Id && Version == other.Version && WorldId == other.WorldId;

        public override bool Equals(object? obj) =>
            obj is Entity other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(Id, Version, WorldId);

        public static bool operator ==(Entity a, Entity b) => a.Equals(b);
        public static bool operator !=(Entity a, Entity b) => !a.Equals(b);

        public override string ToString() =>
            $"Entity({Id}:{Version}@{WorldId})";
    }
}
