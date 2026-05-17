using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace LeanECS
{
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    public struct EntityNode
    {
        [FieldOffset(0)] internal Archetype? Archetype;
        [FieldOffset(8)] internal int ChunkIndex;
        [FieldOffset(12)] internal int SlotInChunk;
        [FieldOffset(16)] internal ushort Revision;
        [FieldOffset(18)] internal ushort Flags;

        internal const ushort FlagHasSparse  = 1 << 12;
        internal const ushort FlagIsOwner    = 1 << 13;
        internal const ushort FlagIsLinked   = 1 << 14;

        public bool IsAlive(ushort expectedRevision) =>
            Archetype is not null && Revision == expectedRevision;

        internal bool HasAnySparse => (Flags & FlagHasSparse) != 0;
        internal bool IsOwner => (Flags & FlagIsOwner) != 0;
        internal bool IsLinked => (Flags & FlagIsLinked) != 0;

        public override string ToString() =>
            Archetype is null ? "dead" : $"alive chunk={ChunkIndex} slot={SlotInChunk} rev={Revision}";
    }
}
