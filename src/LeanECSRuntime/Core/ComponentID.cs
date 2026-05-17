using System;
using System.Runtime.CompilerServices;

namespace LeanECS
{
    public readonly struct ComponentID : IEquatable<ComponentID>
    {
        public readonly ushort RawIndex;

        public ComponentID(ushort rawIndex) => RawIndex = rawIndex;

        public bool Equals(ComponentID other) => RawIndex == other.RawIndex;
        public override bool Equals(object? obj) => obj is ComponentID other && Equals(other);
        public override int GetHashCode() => RawIndex;
        public override string ToString() => $"Component({RawIndex})";

        public static bool operator ==(ComponentID a, ComponentID b) => a.RawIndex == b.RawIndex;
        public static bool operator !=(ComponentID a, ComponentID b) => a.RawIndex != b.RawIndex;
    }

    public readonly struct TagID : IEquatable<TagID>
    {
        public readonly ushort RawIndex;

        public TagID(ushort rawIndex) => RawIndex = rawIndex;

        public bool Equals(TagID other) => RawIndex == other.RawIndex;
        public override bool Equals(object? obj) => obj is TagID other && Equals(other);
        public override int GetHashCode() => RawIndex;
        public override string ToString() => $"Tag({RawIndex})";

        public static bool operator ==(TagID a, TagID b) => a.RawIndex == b.RawIndex;
        public static bool operator !=(TagID a, TagID b) => a.RawIndex != b.RawIndex;
    }

    public readonly struct ArchetypeID : IEquatable<ArchetypeID>
    {
        public readonly ushort RawIndex;

        public ArchetypeID(ushort rawIndex) => RawIndex = rawIndex;

        public bool Equals(ArchetypeID other) => RawIndex == other.RawIndex;
        public override bool Equals(object? obj) => obj is ArchetypeID other && Equals(other);
        public override int GetHashCode() => RawIndex;
        public override string ToString() => $"Arch({RawIndex})";

        public static bool operator ==(ArchetypeID a, ArchetypeID b) => a.RawIndex == b.RawIndex;
        public static bool operator !=(ArchetypeID a, ArchetypeID b) => a.RawIndex != b.RawIndex;

        public static readonly ArchetypeID Invalid = new(ushort.MaxValue);
    }

}
