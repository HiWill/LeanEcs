using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace LeanECS
{
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    public struct EntityNode
    {
        [FieldOffset(0)] internal Archetype? Archetype;
        [FieldOffset(8)] internal int RowIndex;
        [FieldOffset(12)] internal ushort Revision;
        [FieldOffset(14)] internal ushort Flags;

        internal const ushort FlagHasSparse  = 1 << 0;
        internal const ushort FlagHasAddEvt  = 1 << 1;
        internal const ushort FlagHasRemoveEvt = 1 << 2;

        public bool IsAlive(ushort expectedRevision) =>
            Archetype is not null && Revision == expectedRevision;

        internal bool HasAnySparse => (Flags & FlagHasSparse) != 0;

        public override string ToString() =>
            Archetype is null ? "dead" : $"alive row={RowIndex} rev={Revision}";
    }
}
